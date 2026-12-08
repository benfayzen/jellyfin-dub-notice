using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DubNotice.Configuration;
using Jellyfin.Plugin.DubNotice.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubNotice.Services;

/// <summary>
/// Resolves Jellyfin episodes, active session audio stream state, and delegates dub evaluation.
/// </summary>
public class DubCheckService
{
    private readonly ILibraryManager _libraryManager;
    private readonly IMediaSourceManager _mediaSourceManager;
    private readonly ISessionManager _sessionManager;
    private readonly IUserManager _userManager;
    private readonly ILogger<DubCheckService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DubCheckService"/> class.
    /// </summary>
    public DubCheckService(
        ILibraryManager libraryManager,
        IMediaSourceManager mediaSourceManager,
        ISessionManager sessionManager,
        IUserManager userManager,
        ILogger<DubCheckService> logger)
    {
        _libraryManager = libraryManager;
        _mediaSourceManager = mediaSourceManager;
        _sessionManager = sessionManager;
        _userManager = userManager;
        _logger = logger;
    }

    /// <summary>
    /// Checks whether the episode following <paramref name="itemId"/> lacks the active dub language.
    /// </summary>
    public DubCheckResult CheckEpisode(
        Guid itemId,
        Guid? userId,
        int? audioStreamIndex,
        string? mediaSourceId,
        string? audioLanguageHint)
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        if (!config.Enabled)
        {
            return DubCheckResult.NoNotice("disabled", itemId);
        }

        if (_libraryManager.GetItemById(itemId) is not Episode currentEpisode || currentEpisode.SeriesId == Guid.Empty)
        {
            return DubCheckResult.NoNotice("not_an_episode", itemId);
        }

        User? user = userId.HasValue ? _userManager.GetUserById(userId.Value) : null;

        // Fall back to active Jellyfin session state if the client did not pass an explicit audioStreamIndex.
        if (!audioStreamIndex.HasValue || string.IsNullOrWhiteSpace(mediaSourceId))
        {
            var matchingSession = _sessionManager.Sessions.FirstOrDefault(s =>
                s.NowPlayingItem?.Id == itemId &&
                (!userId.HasValue || s.UserId == userId.Value));

            if (matchingSession?.PlayState is not null)
            {
                audioStreamIndex ??= matchingSession.PlayState.AudioStreamIndex;
                if (string.IsNullOrWhiteSpace(mediaSourceId))
                {
                    mediaSourceId = matchingSession.PlayState.MediaSourceId;
                }
            }
        }

        // Query series episodes using lightweight metadata first so we only load media streams for current & next.
        var query = new InternalItemsQuery(user)
        {
            AncestorIds = new[] { currentEpisode.SeriesId },
            IncludeItemTypes = new[] { BaseItemKind.Episode },
            IsVirtualItem = false,
            Recursive = true
        };

        var seriesEpisodes = _libraryManager.GetItemList(query)
            .OfType<Episode>()
            .Where(ep => ep.LocationType != LocationType.Virtual)
            .ToList();

        var lightweightSummaries = seriesEpisodes
            .Select(ep => ToSummary(ep, Array.Empty<AudioTrackInfo>()))
            .ToList();

        var currentLightweight = lightweightSummaries.FirstOrDefault(e => e.Id == currentEpisode.Id)
            ?? ToSummary(currentEpisode, Array.Empty<AudioTrackInfo>());

        var nextLightweight = DubCheckEvaluator.FindNextEpisode(currentLightweight, lightweightSummaries);
        if (nextLightweight is null)
        {
            return DubCheckResult.NoNotice("no_next_episode", currentEpisode.Id, currentEpisode.SeriesId);
        }

        var nextEpisodeEntity = seriesEpisodes.FirstOrDefault(ep => ep.Id == nextLightweight.Id);
        if (nextEpisodeEntity is null)
        {
            return DubCheckResult.NoNotice("no_next_episode", currentEpisode.Id, currentEpisode.SeriesId);
        }

        var currentTracks = GetAudioTracks(currentEpisode, mediaSourceId, user);
        var nextTracks = GetAudioTracks(nextEpisodeEntity, null, user);

        var currentSummary = currentLightweight with { AudioTracks = currentTracks };
        var nextSummary = nextLightweight with { AudioTracks = nextTracks };

        var result = DubCheckEvaluator.Evaluate(
            currentSummary,
            nextSummary,
            audioStreamIndex,
            audioLanguageHint,
            config);

        _logger.LogDebug(
            "DubCheck for {EpisodeId} (audioIndex={AudioIndex}): ShouldNotify={ShouldNotify}, Reason={Reason}, CurrentLang={CurrentLang}, NextEpisode={NextEpisodeId}",
            itemId,
            audioStreamIndex,
            result.ShouldNotify,
            result.Reason,
            result.CurrentLanguageCode,
            result.NextEpisodeId);

        return result;
    }

    private IReadOnlyList<AudioTrackInfo> GetAudioTracks(Episode episode, string? preferredMediaSourceId, User? user)
    {
        try
        {
            var mediaSources = _mediaSourceManager.GetStaticMediaSources(episode, false, user);
            if (mediaSources.Count > 0)
            {
                var source = !string.IsNullOrWhiteSpace(preferredMediaSourceId)
                    ? mediaSources.FirstOrDefault(ms => string.Equals(ms.Id, preferredMediaSourceId, StringComparison.OrdinalIgnoreCase)) ?? mediaSources[0]
                    : mediaSources[0];

                if (source.MediaStreams is not null)
                {
                    var fromSource = source.MediaStreams
                        .Where(s => s.Type == MediaStreamType.Audio)
                        .Select(s => new AudioTrackInfo(s.Index, s.Language, s.DisplayTitle, s.Title, s.IsDefault))
                        .ToList();

                    if (fromSource.Count > 0)
                    {
                        return fromSource;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to read MediaSources for episode {EpisodeId}; falling back to GetMediaStreams.", episode.Id);
        }

        IReadOnlyList<AudioTrackInfo> fallback = episode.GetMediaStreams()
            .Where(s => s.Type == MediaStreamType.Audio)
            .Select(s => new AudioTrackInfo(s.Index, s.Language, s.DisplayTitle, s.Title, s.IsDefault))
            .ToList();

        return fallback;
    }

    private static EpisodeSummary ToSummary(Episode episode, IReadOnlyList<AudioTrackInfo> tracks)
    {
        return new EpisodeSummary(
            episode.Id,
            episode.SeriesId,
            episode.SeriesName ?? string.Empty,
            episode.Name ?? string.Empty,
            episode.ParentIndexNumber,
            episode.IndexNumber,
            episode.IndexNumberEnd,
            episode.PremiereDate,
            tracks);
    }
}
