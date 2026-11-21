using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Robust.Client.Graphics.Fonts;

internal struct LocalizedStringSet
{
    public static readonly LocalizedStringSet Empty = FromSingle("");

    /// <summary>
    /// The first locale to appear in the list of localized strings.
    /// Used as fallback if the desired locale is not provided.
    /// </summary>
    public required string FallbackCulture;

    public required Dictionary<string, string> Values;

    public static LocalizedStringSet FromSingle(string value, string language = "en")
    {
        return new LocalizedStringSet
        {
            FallbackCulture = language,
            Values = new Dictionary<string, string> { { language, value } }
        };
    }

    public string GetLocalized(CultureInfo culture)
    {
        while (!Equals(culture, CultureInfo.InvariantCulture))
        {
            if (Values.TryGetValue(culture.Name, out var value))
                return value;

            culture = culture.Parent;
        }

        return Values[FallbackCulture];
    }

    public static LocalizedStringSet FromDictOrDefault(OrderedDictionary<string, string> dict, string defaultValue)
    {
        if (dict.Count == 0)
            return FromSingle(defaultValue);

        var fallback = dict.GetAt(0).Key;
        return new LocalizedStringSet
            { FallbackCulture = fallback, Values = dict.ToDictionary(StringComparer.OrdinalIgnoreCase) };
    }
}
