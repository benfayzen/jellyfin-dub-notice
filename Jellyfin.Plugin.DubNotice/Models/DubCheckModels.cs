using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.DubNotice.Models;

/// <summary>
/// Represents a normalized audio language with its canonical code and human-readable display name.
/// </summary>
/// <param name="Code">Canonical ISO 639-2/T lowercase 3-letter language code.</param>
/// <param name="Name">Human-readable English language name.</param>
public sealed record LanguageInfo(string Code, string Name);

/// <summary>
/// Lightweight audio stream metadata used for dub language evaluation.
/// </summary>
/// <param name="Index">Zero-based stream index within the media source.</param>
/// <param name="Language">Raw language tag from container metadata.</param>
/// <param name="DisplayTitle">Display title of the audio stream.</param>
/// <param name="Title">Raw title of the audio stream.</param>
/// <param name="IsDefault">Whether this stream is marked as default.</param>
public sealed record AudioTrackInfo(
    int Index,
    string? Language,
    string? DisplayTitle,
    string? Title,
    bool IsDefault);

/// <summary>
/// Lightweight representation of an episode for ordering and dub evaluation.
/// </summary>
/// <param name="Id">Jellyfin item ID.</param>
/// <param name="SeriesId">Parent series ID.</param>
/// <param name="SeriesName">Parent series name.</param>
/// <param name="Name">Episode title.</param>
/// <param name="SeasonNumber">Season number (ParentIndexNumber).</param>
/// <param name="EpisodeNumber">Episode number (IndexNumber).</param>
/// <param name="EpisodeNumberEnd">Optional ending episode number for multi-episode files.</param>
/// <param name="PremiereDate">Episode premiere date used as tiebreaker.</param>
/// <param name="AudioTracks">Audio streams available on this episode.</param>
public sealed record EpisodeSummary(
    Guid Id,
    Guid SeriesId,
    string SeriesName,
    string Name,
    int? SeasonNumber,
    int? EpisodeNumber,
    int? EpisodeNumberEnd,
    DateTime? PremiereDate,
    IReadOnlyList<AudioTrackInfo> AudioTracks);

/// <summary>
/// Result returned by <c>GET /DubNotice/Check</c>.
/// </summary>
public sealed class DubCheckResult
{
    public bool ShouldNotify { get; init; }

    public string? Reason { get; init; }

    public Guid? CurrentEpisodeId { get; init; }

    public Guid? SeriesId { get; init; }

    public string? SeriesName { get; init; }

    public string? CurrentLanguageCode { get; init; }

    public string? CurrentLanguageName { get; init; }

    public Guid? NextEpisodeId { get; init; }

    public string? NextEpisodeCode { get; init; }

    public string? NextEpisodeTitle { get; init; }

    public string? NextEpisodeDisplayName { get; init; }

    public int? NextSeasonNumber { get; init; }

    public int? NextEpisodeNumber { get; init; }

    public IReadOnlyList<LanguageInfo> AvailableLanguages { get; init; } = Array.Empty<LanguageInfo>();

    public string OverlayLanguage { get; init; } = "Auto";

    public string NoticeTitle { get; init; } = string.Empty;

    public string NoticeMessage { get; init; } = string.Empty;

    public string NoticeMessageTemplate { get; init; } = string.Empty;

    public string ContinueButtonText { get; init; } = string.Empty;

    public string DeclineButtonText { get; init; } = string.Empty;

    public int TriggerSecondsBeforeEnd { get; init; }

    public bool InterceptUpNextDialog { get; init; }

    public bool ShowAvailableLanguages { get; init; }

    /// <summary>
    /// Creates a non-notifying result with a diagnostic reason.
    /// </summary>
    public static DubCheckResult NoNotice(string reason, Guid? currentEpisodeId = null, Guid? seriesId = null) =>
        new()
        {
            ShouldNotify = false,
            Reason = reason,
            CurrentEpisodeId = currentEpisodeId,
            SeriesId = seriesId
        };
}

/// <summary>
/// Client-facing configuration DTO returned by <c>GET /DubNotice/Config</c>.
/// </summary>
public sealed class ClientConfigDto
{
    public bool Enabled { get; init; }

    public bool InterceptUpNextDialog { get; init; }

    public bool ShowAvailableLanguages { get; init; }

    public int TriggerSecondsBeforeEnd { get; init; }

    public string OverlayLanguage { get; init; } = "Auto";

    public string ContinueButtonText { get; init; } = string.Empty;

    public string DeclineButtonText { get; init; } = string.Empty;

    public string NoticeTitle { get; init; } = string.Empty;

    public string NoticeMessageTemplate { get; init; } = string.Empty;

    public bool EnableDebugLogging { get; init; }
}

/// <summary>
/// Diagnostic status DTO returned by <c>GET /DubNotice/Status</c>.
/// </summary>
public sealed class PluginStatusDto
{
    [JsonPropertyName("version")]
    public string Version { get; init; } = string.Empty;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; }

    [JsonPropertyName("enableIndexHtmlInjection")]
    public bool EnableIndexHtmlInjection { get; init; }

    [JsonPropertyName("enableDebugLogging")]
    public bool EnableDebugLogging { get; init; }

    [JsonPropertyName("fileTransformationRegistered")]
    public bool FileTransformationRegistered { get; init; }

    [JsonPropertyName("startupFilterConfigured")]
    public bool StartupFilterConfigured { get; init; }
}
