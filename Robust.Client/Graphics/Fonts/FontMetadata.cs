using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Robust.Shared.Utility;
using SharpFont;
using SharpFont.TrueType;

namespace Robust.Client.Graphics.Fonts;

internal sealed class FontMetadata
{
    private const int ItalicFlag = 1 << 0;
    private const int ObliqueFlag = 1 << 9;

    private const ushort NameFontFamily = 1;
    private const ushort NameFontSubfamily = 2;
    private const ushort NameFontFullName = 4;
    private const ushort NamePostscript = 6;

    public required string PostscriptName { get; internal set; } = string.Empty;

    public required LocalizedStringSet FullNames = LocalizedStringSet.Empty;
    public required LocalizedStringSet FamilyNames = LocalizedStringSet.Empty;
    public required LocalizedStringSet FaceNames = LocalizedStringSet.Empty;

    public required FontWeight Weight { get; init; }
    public required FontSlant Slant { get; init; }
    public required FontWidth Width { get; init; }

    public string FullName => GetLocalizedFullName(CultureInfo.CurrentCulture);
    public string FamilyName => GetLocalizedFamilyName(CultureInfo.CurrentCulture);
    public string FaceName => GetLocalizedFaceName(CultureInfo.CurrentCulture);

    public string GetLocalizedFullName(CultureInfo culture)
    {
        return FullNames.GetLocalized(culture);
    }

    public string GetLocalizedFamilyName(CultureInfo culture)
    {
        return FamilyNames.GetLocalized(culture);
    }

    public string GetLocalizedFaceName(CultureInfo culture)
    {
        return FaceNames.GetLocalized(culture);
    }

    [SetsRequiredMembers]
    public FontMetadata(Face face)
    {
        ExtractNames(face);

        if (!face.IsSfnt || face.GetSfntTable(SfntTag.OS2) is not OS2 os2)
        {
            // Defaults
            Weight = FontWeight.Normal;
            Slant = FontSlant.Normal;
            Width = FontWidth.Normal;
            return;
        }

        var flags = os2.SelectionFlags;

        FontSlant slant;
        if (os2.Version >= 4 && (flags & ObliqueFlag) != 0)
            slant = FontSlant.Oblique;
        else
            slant = (flags & ItalicFlag) != 0 ? FontSlant.Italic : FontSlant.Normal;

        Weight = (FontWeight)os2.WeightClass;
        Width = (FontWidth)os2.WidthClass;
        Slant = slant;
    }

    private void ExtractNames(Face face)
    {
        var len = face.IsSfnt ? face.GetSfntNameCount() : 0u;

        var faceNames = new OrderedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var familyNames = new OrderedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var fullNames = new OrderedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var postscriptNames = new OrderedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (uint i = 0; i < len; i++)
        {
            var name = face.GetSfntName(i);
            var names = name.NameId switch
            {
                NameFontFamily => familyNames,
                NameFontSubfamily => faceNames,
                NameFontFullName => fullNames,
                NamePostscript => postscriptNames,
                _ => null
            };

            if (names is null)
                continue;

            if (!TryGetLanguage(face, name, out var tag))
                continue;

            if (!string.IsNullOrEmpty(name.String))
                names.TryAdd(tag, name.String);
        }

        if (postscriptNames.TryGetValue("en-US", out var postscriptName))
            PostscriptName = postscriptName;
        else if (postscriptNames.Count > 0)
            PostscriptName = postscriptNames.GetAt(0).Value;
        else
            PostscriptName = face.GetPostscriptName() ?? face.FamilyName ?? string.Empty;

        FullNames = LocalizedStringSet.FromDictOrDefault(fullNames, PostscriptName);
        FaceNames = LocalizedStringSet.FromDictOrDefault(faceNames, face.StyleName ?? string.Empty);
        FamilyNames = LocalizedStringSet.FromDictOrDefault(familyNames, face.FamilyName ?? string.Empty);
    }

    private static bool TryGetLanguage(Face face, SfntName name, [NotNullWhen(true)] out string? tag)
    {
        tag = null;

        if (name.PlatformId != PlatformId.AppleUnicode && !(name.PlatformId == PlatformId.Microsoft &&
            (MicrosoftEncodingId)name.EncodingId is MicrosoftEncodingId.Symbol
            or MicrosoftEncodingId.Unicode
            or MicrosoftEncodingId.Ucs4))
            return false;

        try
        {
            // 0x8000 is platform independent languages
            if (name.LanguageId >= 0x8000)
                tag = CultureInfo.GetCultureInfo(face.GetLangTag(name.LanguageId)).Name;
            // Microsoft is consistent with their LCIDs across everything
            else if (name.PlatformId == PlatformId.Microsoft)
                tag = CultureInfo.GetCultureInfo(name.LanguageId).Name;
            // Otherwise it's some no-language name
            else
                tag = string.Empty;

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public FontMetadata()
    {
    }
}
