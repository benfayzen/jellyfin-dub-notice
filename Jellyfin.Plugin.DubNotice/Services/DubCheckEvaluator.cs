using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.DubNotice.Configuration;
using Jellyfin.Plugin.DubNotice.Models;

namespace Jellyfin.Plugin.DubNotice.Services;

/// <summary>
/// Pure evaluation logic for finding the next episode and deciding whether a dub notice should be shown.
/// </summary>
public static class DubCheckEvaluator
{
    public const string DefaultEnglishTitle = "Dub Language Unavailable";
    public const string DefaultEnglishMessageTemplate =
        "The next episode ({nextEpisode}) is not available in {currentLanguage}. Available audio languages: {availableLanguages}. Do you want to continue watching anyway?";
    public const string DefaultEnglishContinueButtonText = "Yes, continue watching";
    public const string DefaultEnglishDeclineButtonText = "No, thanks";

    public const string DefaultGermanTitle = "Synchronisation nicht verfügbar";
    public const string DefaultGermanMessageTemplate =
        "Die nächste Folge ({nextEpisode}) ist nicht auf {currentLanguage} verfügbar. Verfügbare Audiosprachen: {availableLanguages}. Möchtest du trotzdem weiterschauen?";
    public const string DefaultGermanContinueButtonText = "Ja, ich möchte weiterschauen";
    public const string DefaultGermanDeclineButtonText = "Nein, danke";

    /// <summary>
    /// Normalizes the configured overlay language setting to <c>Auto</c>, <c>English</c>, or <c>German</c>.
    /// </summary>
    public static string NormalizeOverlayLanguage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Auto";
        }

        var trimmed = value.Trim();
        if (string.Equals(trimmed, "German", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "de", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "deu", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "ger", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "deutsch", StringComparison.OrdinalIgnoreCase))
        {
            return "German";
        }

        if (string.Equals(trimmed, "English", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "en", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "eng", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "englisch", StringComparison.OrdinalIgnoreCase))
        {
            return "English";
        }

        return "Auto";
    }

    private static bool IsCustomText(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        !string.Equals(value.Trim(), "Auto", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Finds the next episode after <paramref name="current"/> within <paramref name="seriesEpisodes"/>.
    /// </summary>
    public static EpisodeSummary? FindNextEpisode(
        EpisodeSummary current,
        IReadOnlyList<EpisodeSummary> seriesEpisodes)
    {
        if (seriesEpisodes.Count == 0)
        {
            return null;
        }

        var excludeSpecials = current.SeasonNumber is null or > 0;

        var ordered = seriesEpisodes
            .Where(ep => !excludeSpecials || ep.SeasonNumber is null or > 0)
            .OrderBy(ep => ep.SeasonNumber ?? int.MaxValue)
            .ThenBy(ep => ep.EpisodeNumber ?? int.MaxValue)
            .ThenBy(ep => ep.PremiereDate ?? DateTime.MaxValue)
            .ThenBy(ep => ep.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(ep => ep.Id)
            .ToList();

        var currentIndex = ordered.FindIndex(ep => ep.Id == current.Id);
        if (currentIndex < 0 || currentIndex + 1 >= ordered.Count)
        {
            return null;
        }

        return ordered[currentIndex + 1];
    }

    /// <summary>
    /// Evaluates whether the Dub Notice overlay should be displayed before transitioning from
    /// <paramref name="current"/> to <paramref name="next"/>.
    /// </summary>
    public static DubCheckResult Evaluate(
        EpisodeSummary current,
        EpisodeSummary? next,
        int? activeAudioStreamIndex,
        string? activeAudioLanguageHint,
        PluginConfiguration config)
    {
        if (!config.Enabled)
        {
            return DubCheckResult.NoNotice("disabled", current.Id, current.SeriesId);
        }

        if (next is null)
        {
            return DubCheckResult.NoNotice("no_next_episode", current.Id, current.SeriesId);
        }

        var ignored = LanguageNormalizer.ParseIgnoredLanguages(config.IgnoredLanguages);
        var currentLanguageCode = ResolveCurrentLanguage(
            current.AudioTracks,
            activeAudioStreamIndex,
            activeAudioLanguageHint,
            ignored);

        if (string.IsNullOrWhiteSpace(currentLanguageCode))
        {
            return DubCheckResult.NoNotice("language_undetermined", current.Id, current.SeriesId);
        }

        var nextLanguages = CollectDistinctLanguages(next.AudioTracks, ignored);

        if (nextLanguages.Any(l => string.Equals(l.Code, currentLanguageCode, StringComparison.OrdinalIgnoreCase)))
        {
            return DubCheckResult.NoNotice("dub_available", current.Id, current.SeriesId);
        }

        if (nextLanguages.Count == 0 && config.OnlyTriggerWhenOtherLanguagesExist)
        {
            return DubCheckResult.NoNotice("no_other_languages", current.Id, current.SeriesId);
        }

        var overlayLanguage = NormalizeOverlayLanguage(config.OverlayLanguage);
        var useGerman = string.Equals(overlayLanguage, "German", StringComparison.Ordinal);

        var currentLanguageName = LanguageNormalizer.GetDisplayName(currentLanguageCode);
        var localizedCurrentLanguageName = LanguageNormalizer.GetDisplayName(currentLanguageCode, overlayLanguage);
        var nextEpisodeCode = FormatEpisodeCode(next);
        var nextEpisodeDisplayName = FormatEpisodeDisplayName(next, nextEpisodeCode);
        var availableLanguageNames = nextLanguages.Count > 0
            ? string.Join(", ", nextLanguages.Select(l => LanguageNormalizer.GetDisplayName(l.Code, overlayLanguage)))
            : (useGerman ? "Unbekannt" : "Unknown");

        var hasCustomTemplate = IsCustomText(config.NoticeMessageTemplate);
        var template = hasCustomTemplate
            ? config.NoticeMessageTemplate.Trim()
            : (useGerman ? DefaultGermanMessageTemplate : DefaultEnglishMessageTemplate);

        var message = template
            .Replace("{seriesName}", current.SeriesName, StringComparison.Ordinal)
            .Replace("{nextEpisode}", nextEpisodeDisplayName, StringComparison.Ordinal)
            .Replace("{currentLanguage}", localizedCurrentLanguageName, StringComparison.Ordinal)
            .Replace("{availableLanguages}", availableLanguageNames, StringComparison.Ordinal);

        return new DubCheckResult
        {
            ShouldNotify = true,
            Reason = "dub_missing",
            CurrentEpisodeId = current.Id,
            SeriesId = current.SeriesId,
            SeriesName = current.SeriesName,
            CurrentLanguageCode = currentLanguageCode,
            CurrentLanguageName = currentLanguageName,
            NextEpisodeId = next.Id,
            NextEpisodeCode = nextEpisodeCode,
            NextEpisodeTitle = next.Name,
            NextEpisodeDisplayName = nextEpisodeDisplayName,
            NextSeasonNumber = next.SeasonNumber,
            NextEpisodeNumber = next.EpisodeNumber,
            AvailableLanguages = nextLanguages,
            OverlayLanguage = overlayLanguage,
            NoticeTitle = IsCustomText(config.NoticeTitle)
                ? config.NoticeTitle.Trim()
                : (useGerman ? DefaultGermanTitle : DefaultEnglishTitle),
            NoticeMessage = message,
            NoticeMessageTemplate = hasCustomTemplate ? config.NoticeMessageTemplate.Trim() : string.Empty,
            ContinueButtonText = IsCustomText(config.ContinueButtonText)
                ? config.ContinueButtonText.Trim()
                : (useGerman ? DefaultGermanContinueButtonText : DefaultEnglishContinueButtonText),
            DeclineButtonText = IsCustomText(config.DeclineButtonText)
                ? config.DeclineButtonText.Trim()
                : (useGerman ? DefaultGermanDeclineButtonText : DefaultEnglishDeclineButtonText),
            TriggerSecondsBeforeEnd = Math.Clamp(config.TriggerSecondsBeforeEnd, 3, 300),
            InterceptUpNextDialog = config.InterceptUpNextDialog,
            ShowAvailableLanguages = config.ShowAvailableLanguages
        };
    }

    private static string? ResolveCurrentLanguage(
        IReadOnlyList<AudioTrackInfo> tracks,
        int? activeAudioStreamIndex,
        string? activeAudioLanguageHint,
        IReadOnlySet<string> ignored)
    {
        if (activeAudioStreamIndex.HasValue)
        {
            var matchedTrack = tracks.FirstOrDefault(t => t.Index == activeAudioStreamIndex.Value);
            if (matchedTrack is not null)
            {
                var fromTrack = LanguageNormalizer.ExtractLanguageFromStream(
                    matchedTrack.Language,
                    matchedTrack.DisplayTitle,
                    matchedTrack.Title,
                    ignored);
                if (!string.IsNullOrWhiteSpace(fromTrack))
                {
                    return fromTrack;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(activeAudioLanguageHint))
        {
            var fromHint = LanguageNormalizer.Normalize(activeAudioLanguageHint);
            if (!string.IsNullOrWhiteSpace(fromHint) && !ignored.Contains(fromHint))
            {
                return fromHint;
            }
        }

        if (!activeAudioStreamIndex.HasValue && tracks.Count > 0)
        {
            var fallbackTrack = tracks.FirstOrDefault(t => t.IsDefault)
                ?? (tracks.Count == 1 ? tracks[0] : null);

            if (fallbackTrack is not null)
            {
                return LanguageNormalizer.ExtractLanguageFromStream(
                    fallbackTrack.Language,
                    fallbackTrack.DisplayTitle,
                    fallbackTrack.Title,
                    ignored);
            }
        }

        return null;
    }

    private static List<LanguageInfo> CollectDistinctLanguages(
        IReadOnlyList<AudioTrackInfo> tracks,
        IReadOnlySet<string> ignored)
    {
        var result = new List<LanguageInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var track in tracks)
        {
            var code = LanguageNormalizer.ExtractLanguageFromStream(
                track.Language,
                track.DisplayTitle,
                track.Title,
                ignored);

            if (string.IsNullOrWhiteSpace(code) || !seen.Add(code))
            {
                continue;
            }

            result.Add(new LanguageInfo(code, LanguageNormalizer.GetDisplayName(code)));
        }

        return result;
    }

    private static string FormatEpisodeCode(EpisodeSummary episode)
    {
        if (episode.SeasonNumber.HasValue && episode.EpisodeNumber.HasValue)
        {
            if (episode.EpisodeNumberEnd.HasValue && episode.EpisodeNumberEnd.Value > episode.EpisodeNumber.Value)
            {
                return $"S{episode.SeasonNumber.Value:D2}E{episode.EpisodeNumber.Value:D2}-E{episode.EpisodeNumberEnd.Value:D2}";
            }

            return $"S{episode.SeasonNumber.Value:D2}E{episode.EpisodeNumber.Value:D2}";
        }

        if (episode.EpisodeNumber.HasValue)
        {
            return $"E{episode.EpisodeNumber.Value:D2}";
        }

        return episode.Name;
    }

    private static string FormatEpisodeDisplayName(EpisodeSummary episode, string episodeCode)
    {
        if (string.IsNullOrWhiteSpace(episode.Name) ||
            string.Equals(episodeCode, episode.Name, StringComparison.Ordinal))
        {
            return episodeCode;
        }

        return $"{episodeCode} - {episode.Name}";
    }
}
