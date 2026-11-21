using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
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

    public required string PostscriptName { get; init; }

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
        PostscriptName = face.GetPostscriptName() ?? face.FamilyName ?? string.Empty;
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

        for (uint i = 0; i < len; i++)
        {
            var name = face.GetSfntName(i);

            switch (name.PlatformId)
            {
                case PlatformId.Microsoft when (MicrosoftEncodingId)name.EncodingId is MicrosoftEncodingId.Symbol
                    or MicrosoftEncodingId.Unicode
                    or MicrosoftEncodingId.Ucs4:
                    break;

                // TODO: UTF-16 Big Endian, but different language_id and name_id format.
                case PlatformId.AppleUnicode:

                // Not supported/ignored (not UTF-16 Big Endian)
                case PlatformId.Macintosh:
                case PlatformId.Iso:
                case PlatformId.Custom:
                case PlatformId.Adobe:
                default:
                    continue;
            }

            try
            {
                var lang = CultureInfo.GetCultureInfo(name.LanguageId).Name;
                var value = name.String;

                switch (name.NameId)
                {
                    case NameFontFullName:
                        fullNames.TryAdd(lang, value);
                        break;
                    case NameFontFamily:
                        familyNames.TryAdd(lang, value);
                        break;
                    case NameFontSubfamily:
                        faceNames.TryAdd(lang, value);
                        break;
                }
            }
            catch (Exception)
            {
                // Currently only supporting Microsoft LCID locales
            }
        }

        FullNames = LocalizedStringSet.FromDictOrDefault(fullNames, PostscriptName);
        FamilyNames = LocalizedStringSet.FromDictOrDefault(familyNames, face.FamilyName ?? string.Empty);
        FaceNames = LocalizedStringSet.FromDictOrDefault(faceNames, face.StyleName ?? string.Empty);
    }

    public FontMetadata()
    {
    }
}
