using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Jellyfin.Plugin.DubNotice.Services;

/// <summary>
/// Normalizes ISO 639-1, ISO 639-2/B, ISO 639-2/T, BCP-47 tags, and common language names
/// into canonical lowercase ISO 639-2/T 3-letter codes.
/// </summary>
public static class LanguageNormalizer
{
    private static readonly Dictionary<string, string> AliasToIso6392T = new(StringComparer.OrdinalIgnoreCase)
    {
        // German
        ["de"] = "deu",
        ["deu"] = "deu",
        ["ger"] = "deu",
        ["german"] = "deu",
        ["deutsch"] = "deu",
        ["allemand"] = "deu",

        // English
        ["en"] = "eng",
        ["eng"] = "eng",
        ["english"] = "eng",
        ["englisch"] = "eng",

        // Japanese
        ["ja"] = "jpn",
        ["jp"] = "jpn",
        ["jpn"] = "jpn",
        ["japanese"] = "jpn",
        ["japanisch"] = "jpn",
        ["nihongo"] = "jpn",

        // French
        ["fr"] = "fra",
        ["fra"] = "fra",
        ["fre"] = "fra",
        ["french"] = "fra",
        ["français"] = "fra",
        ["francais"] = "fra",
        ["französisch"] = "fra",

        // Spanish
        ["es"] = "spa",
        ["spa"] = "spa",
        ["spanish"] = "spa",
        ["español"] = "spa",
        ["espanol"] = "spa",
        ["spanisch"] = "spa",
        ["castellano"] = "spa",

        // Italian
        ["it"] = "ita",
        ["ita"] = "ita",
        ["italian"] = "ita",
        ["italiano"] = "ita",
        ["italienisch"] = "ita",

        // Portuguese
        ["pt"] = "por",
        ["por"] = "por",
        ["portuguese"] = "por",
        ["português"] = "por",
        ["portugues"] = "por",
        ["portugiesisch"] = "por",

        // Russian
        ["ru"] = "rus",
        ["rus"] = "rus",
        ["russian"] = "rus",
        ["russisch"] = "rus",

        // Korean
        ["ko"] = "kor",
        ["kor"] = "kor",
        ["korean"] = "kor",
        ["koreanisch"] = "kor",

        // Chinese
        ["zh"] = "zho",
        ["zho"] = "zho",
        ["chi"] = "zho",
        ["chinese"] = "zho",
        ["mandarin"] = "zho",
        ["cantonese"] = "zho",
        ["chinesisch"] = "zho",

        // Dutch
        ["nl"] = "nld",
        ["nld"] = "nld",
        ["dut"] = "nld",
        ["dutch"] = "nld",
        ["nederlands"] = "nld",
        ["niederländisch"] = "nld",

        // Polish
        ["pl"] = "pol",
        ["pol"] = "pol",
        ["polish"] = "pol",
        ["polski"] = "pol",
        ["polnisch"] = "pol",

        // Turkish
        ["tr"] = "tur",
        ["tur"] = "tur",
        ["turkish"] = "tur",
        ["türkçe"] = "tur",
        ["türkisch"] = "tur",

        // Arabic
        ["ar"] = "ara",
        ["ara"] = "ara",
        ["arabic"] = "ara",
        ["arabisch"] = "ara",

        // Hindi
        ["hi"] = "hin",
        ["hin"] = "hin",
        ["hindi"] = "hin",

        // Czech
        ["cs"] = "ces",
        ["ces"] = "ces",
        ["cze"] = "ces",
        ["czech"] = "ces",
        ["tschechisch"] = "ces",

        // Greek
        ["el"] = "ell",
        ["ell"] = "ell",
        ["gre"] = "ell",
        ["greek"] = "ell",
        ["griechisch"] = "ell",

        // Romanian
        ["ro"] = "ron",
        ["ron"] = "ron",
        ["rum"] = "ron",
        ["romanian"] = "ron",
        ["rumänisch"] = "ron",

        // Swedish
        ["sv"] = "swe",
        ["swe"] = "swe",
        ["swedish"] = "swe",
        ["schwedisch"] = "swe",

        // Norwegian
        ["no"] = "nor",
        ["nb"] = "nor",
        ["nn"] = "nor",
        ["nor"] = "nor",
        ["nob"] = "nor",
        ["nno"] = "nor",
        ["norwegian"] = "nor",
        ["norwegisch"] = "nor",

        // Danish
        ["da"] = "dan",
        ["dan"] = "dan",
        ["danish"] = "dan",
        ["dänisch"] = "dan",

        // Finnish
        ["fi"] = "fin",
        ["fin"] = "fin",
        ["finnish"] = "fin",
        ["finnisch"] = "fin",

        // Hungarian
        ["hu"] = "hun",
        ["hun"] = "hun",
        ["hungarian"] = "hun",
        ["ungarisch"] = "hun",

        // Ukrainian
        ["uk"] = "ukr",
        ["ukr"] = "ukr",
        ["ukrainian"] = "ukr",
        ["ukrainisch"] = "ukr",

        // Vietnamese
        ["vi"] = "vie",
        ["vie"] = "vie",
        ["vietnamese"] = "vie",

        // Thai
        ["th"] = "tha",
        ["tha"] = "tha",
        ["thai"] = "tha",

        // Indonesian & Malay
        ["id"] = "ind",
        ["ind"] = "ind",
        ["indonesian"] = "ind",
        ["ms"] = "msa",
        ["msa"] = "msa",
        ["may"] = "msa",
        ["malay"] = "msa",

        // Other ISO 639-2/B -> 639-2/T mappings
        ["sq"] = "sqi",
        ["sqi"] = "sqi",
        ["alb"] = "sqi",
        ["hy"] = "hye",
        ["hye"] = "hye",
        ["arm"] = "hye",
        ["eu"] = "eus",
        ["eus"] = "eus",
        ["baq"] = "eus",
        ["my"] = "mya",
        ["mya"] = "mya",
        ["bur"] = "mya",
        ["ka"] = "kat",
        ["kat"] = "kat",
        ["geo"] = "kat",
        ["is"] = "isl",
        ["isl"] = "isl",
        ["ice"] = "isl",
        ["mk"] = "mkd",
        ["mkd"] = "mkd",
        ["mac"] = "mkd",
        ["mi"] = "mri",
        ["mri"] = "mri",
        ["mao"] = "mri",
        ["fa"] = "fas",
        ["fas"] = "fas",
        ["per"] = "fas",
        ["persian"] = "fas",
        ["sk"] = "slk",
        ["slk"] = "slk",
        ["slo"] = "slk",
        ["slovak"] = "slk",
        ["bo"] = "bod",
        ["bod"] = "bod",
        ["tib"] = "bod",
        ["cy"] = "cym",
        ["cym"] = "cym",
        ["wel"] = "cym",
        ["he"] = "heb",
        ["heb"] = "heb",
        ["hebrew"] = "heb",
        ["bg"] = "bul",
        ["bul"] = "bul",
        ["bulgarian"] = "bul",
        ["hr"] = "hrv",
        ["hrv"] = "hrv",
        ["croatian"] = "hrv",
        ["sr"] = "srp",
        ["srp"] = "srp",
        ["serbian"] = "srp",
        ["sl"] = "slv",
        ["slv"] = "slv",
        ["slovenian"] = "slv",
        ["la"] = "lat",
        ["lat"] = "lat",
        ["latin"] = "lat"
    };

    private static readonly Dictionary<string, string> CanonicalDisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ara"] = "Arabic",
        ["bod"] = "Tibetan",
        ["bul"] = "Bulgarian",
        ["ces"] = "Czech",
        ["cym"] = "Welsh",
        ["dan"] = "Danish",
        ["deu"] = "German",
        ["ell"] = "Greek",
        ["eng"] = "English",
        ["eus"] = "Basque",
        ["fas"] = "Persian",
        ["fin"] = "Finnish",
        ["fra"] = "French",
        ["heb"] = "Hebrew",
        ["hin"] = "Hindi",
        ["hrv"] = "Croatian",
        ["hun"] = "Hungarian",
        ["hye"] = "Armenian",
        ["ind"] = "Indonesian",
        ["isl"] = "Icelandic",
        ["ita"] = "Italian",
        ["jpn"] = "Japanese",
        ["kat"] = "Georgian",
        ["kor"] = "Korean",
        ["lat"] = "Latin",
        ["mkd"] = "Macedonian",
        ["mri"] = "Maori",
        ["msa"] = "Malay",
        ["mya"] = "Burmese",
        ["nld"] = "Dutch",
        ["nor"] = "Norwegian",
        ["pol"] = "Polish",
        ["por"] = "Portuguese",
        ["ron"] = "Romanian",
        ["rus"] = "Russian",
        ["slk"] = "Slovak",
        ["slv"] = "Slovenian",
        ["spa"] = "Spanish",
        ["sqi"] = "Albanian",
        ["srp"] = "Serbian",
        ["swe"] = "Swedish",
        ["tha"] = "Thai",
        ["tur"] = "Turkish",
        ["ukr"] = "Ukrainian",
        ["vie"] = "Vietnamese",
        ["zho"] = "Chinese"
    };

    private static readonly Dictionary<string, string> GermanDisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ara"] = "Arabisch",
        ["bod"] = "Tibetisch",
        ["bul"] = "Bulgarisch",
        ["ces"] = "Tschechisch",
        ["cym"] = "Walisisch",
        ["dan"] = "Dänisch",
        ["deu"] = "Deutsch",
        ["ell"] = "Griechisch",
        ["eng"] = "Englisch",
        ["eus"] = "Baskisch",
        ["fas"] = "Persisch",
        ["fin"] = "Finnisch",
        ["fra"] = "Französisch",
        ["heb"] = "Hebräisch",
        ["hin"] = "Hindi",
        ["hrv"] = "Kroatisch",
        ["hun"] = "Ungarisch",
        ["hye"] = "Armenisch",
        ["ind"] = "Indonesisch",
        ["isl"] = "Isländisch",
        ["ita"] = "Italienisch",
        ["jpn"] = "Japanisch",
        ["kat"] = "Georgisch",
        ["kor"] = "Koreanisch",
        ["lat"] = "Latein",
        ["mkd"] = "Mazedonisch",
        ["mri"] = "Maori",
        ["msa"] = "Malaiisch",
        ["mya"] = "Birmanisch",
        ["nld"] = "Niederländisch",
        ["nor"] = "Norwegisch",
        ["pol"] = "Polnisch",
        ["por"] = "Portugiesisch",
        ["ron"] = "Rumänisch",
        ["rus"] = "Russisch",
        ["slk"] = "Slowakisch",
        ["slv"] = "Slowenisch",
        ["spa"] = "Spanisch",
        ["sqi"] = "Albanisch",
        ["srp"] = "Serbisch",
        ["swe"] = "Schwedisch",
        ["tha"] = "Thailändisch",
        ["tur"] = "Türkisch",
        ["ukr"] = "Ukrainisch",
        ["vie"] = "Vietnamesisch",
        ["zho"] = "Chinesisch"
    };

    private static readonly Lazy<Dictionary<string, CultureInfo>> CultureLookup = new(BuildCultureLookup);

    private static Dictionary<string, CultureInfo> BuildCultureLookup()
    {
        var map = new Dictionary<string, CultureInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.NeutralCultures | CultureTypes.SpecificCultures))
        {
            if (string.IsNullOrWhiteSpace(culture.Name))
            {
                continue;
            }

            map.TryAdd(culture.TwoLetterISOLanguageName, culture);
            map.TryAdd(culture.ThreeLetterISOLanguageName, culture);
            map.TryAdd(culture.Name, culture);
        }

        return map;
    }

    /// <summary>
    /// Normalizes a raw language tag or name into a canonical lowercase ISO 639-2/T code.
    /// Returns <c>null</c> if the value cannot be recognized.
    /// </summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (AliasToIso6392T.TryGetValue(trimmed, out var direct))
        {
            return direct;
        }

        // Handle BCP-47 tags such as "de-DE", "pt-BR", "zh_Hans"
        var separatorIndex = trimmed.IndexOfAny(new[] { '-', '_' });
        if (separatorIndex > 0)
        {
            var primary = trimmed[..separatorIndex];
            if (AliasToIso6392T.TryGetValue(primary, out var primaryMapped))
            {
                return primaryMapped;
            }

            if (CultureLookup.Value.TryGetValue(primary, out var primaryCulture) &&
                !string.IsNullOrWhiteSpace(primaryCulture.ThreeLetterISOLanguageName))
            {
                var iso = primaryCulture.ThreeLetterISOLanguageName.ToLowerInvariant();
                return AliasToIso6392T.TryGetValue(iso, out var canonical) ? canonical : iso;
            }
        }

        if (CultureLookup.Value.TryGetValue(trimmed, out var culture) &&
            !string.IsNullOrWhiteSpace(culture.ThreeLetterISOLanguageName))
        {
            var iso = culture.ThreeLetterISOLanguageName.ToLowerInvariant();
            return AliasToIso6392T.TryGetValue(iso, out var canonical) ? canonical : iso;
        }

        // Preserve unknown 2-3 letter ASCII codes verbatim in lowercase if not in any table
        if ((trimmed.Length == 2 || trimmed.Length == 3) && trimmed.All(char.IsLetter))
        {
            return trimmed.ToLowerInvariant();
        }

        return null;
    }

    /// <summary>
    /// Parses a comma-separated list of ignored language codes into a case-insensitive set
    /// containing both raw tokens and their normalized forms.
    /// </summary>
    public static HashSet<string> ParseIgnoredLanguages(string? csv)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(csv))
        {
            return set;
        }

        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            set.Add(part);
            var normalized = Normalize(part);
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                set.Add(normalized);
            }
        }

        return set;
    }

    /// <summary>
    /// Extracts a normalized, non-ignored language code from an audio stream's metadata.
    /// </summary>
    public static string? ExtractLanguageFromStream(
        string? language,
        string? displayTitle,
        string? title,
        IReadOnlySet<string> ignoredLanguages)
    {
        if (!string.IsNullOrWhiteSpace(language))
        {
            var trimmed = language.Trim();
            if (!ignoredLanguages.Contains(trimmed))
            {
                var normalized = Normalize(trimmed);
                if (!string.IsNullOrWhiteSpace(normalized) && !ignoredLanguages.Contains(normalized))
                {
                    return normalized;
                }
            }
        }

        // Fallback: inspect Title / DisplayTitle tokens (e.g., "German (AAC 5.1)" or "Deutsch")
        foreach (var candidate in new[] { title, displayTitle })
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            var tokens = candidate.Split(
                new[] { ' ', '(', ')', '[', ']', '-', '_', '/', ',', ':', ';' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            foreach (var token in tokens)
            {
                if (token.Length < 2 || ignoredLanguages.Contains(token))
                {
                    continue;
                }

                // Only accept strong alias/culture matches from free-form titles to avoid false positives like "5.1" or "HD"
                if (AliasToIso6392T.TryGetValue(token, out var matched) && !ignoredLanguages.Contains(matched))
                {
                    return matched;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Returns a human-readable English display name for a canonical language code.
    /// </summary>
    public static string GetDisplayName(string canonicalCode)
    {
        if (string.IsNullOrWhiteSpace(canonicalCode))
        {
            return "Unknown";
        }

        if (CanonicalDisplayNames.TryGetValue(canonicalCode, out var name))
        {
            return name;
        }

        if (CultureLookup.Value.TryGetValue(canonicalCode, out var culture) &&
            !string.IsNullOrWhiteSpace(culture.EnglishName))
        {
            return culture.EnglishName;
        }

        return canonicalCode.ToUpperInvariant();
    }

    /// <summary>
    /// Returns a human-readable display name for a canonical language code localized for <paramref name="overlayLanguage"/>.
    /// </summary>
    public static string GetDisplayName(string canonicalCode, string? overlayLanguage)
    {
        var isGerman = !string.IsNullOrWhiteSpace(overlayLanguage) &&
            (string.Equals(overlayLanguage.Trim(), "German", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(overlayLanguage.Trim(), "de", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(overlayLanguage.Trim(), "deu", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(overlayLanguage.Trim(), "ger", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(overlayLanguage.Trim(), "deutsch", StringComparison.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(canonicalCode))
        {
            return isGerman ? "Unbekannt" : "Unknown";
        }

        if (isGerman && GermanDisplayNames.TryGetValue(canonicalCode, out var germanName))
        {
            return germanName;
        }

        return GetDisplayName(canonicalCode);
    }
}
