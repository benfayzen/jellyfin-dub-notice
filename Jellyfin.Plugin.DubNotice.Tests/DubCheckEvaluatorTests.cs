using System;
using System.Collections.Generic;
using Jellyfin.Plugin.DubNotice.Configuration;
using Jellyfin.Plugin.DubNotice.Models;
using Jellyfin.Plugin.DubNotice.Services;
using Xunit;

namespace Jellyfin.Plugin.DubNotice.Tests;

public class DubCheckEvaluatorTests
{
    private static readonly Guid SeriesId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static EpisodeSummary MakeEpisode(
        int season,
        int episode,
        string name,
        params AudioTrackInfo[] tracks) =>
        new(
            Guid.NewGuid(),
            SeriesId,
            "Sample Anime",
            name,
            season,
            episode,
            null,
            new DateTime(2024, 1, 1).AddDays(episode),
            tracks);

    [Fact]
    public void FindNextEpisode_SkipsSpecialsForRegularEpisode()
    {
        var ep1 = MakeEpisode(1, 1, "Episode 1");
        var special = MakeEpisode(0, 1, "OVA 1");
        var ep2 = MakeEpisode(1, 2, "Episode 2");

        var next = DubCheckEvaluator.FindNextEpisode(ep1, new[] { ep2, special, ep1 });

        Assert.NotNull(next);
        Assert.Equal(ep2.Id, next.Id);
    }

    [Fact]
    public void FindNextEpisode_CrossesSeasonBoundary()
    {
        var s1e12 = MakeEpisode(1, 12, "Season 1 Finale");
        var s2e1 = MakeEpisode(2, 1, "Season 2 Premiere");

        var next = DubCheckEvaluator.FindNextEpisode(s1e12, new[] { s1e12, s2e1 });

        Assert.NotNull(next);
        Assert.Equal(s2e1.Id, next.Id);
    }

    [Fact]
    public void Evaluate_TriggersNoticeWhenNextEpisodeLacksCurrentDub()
    {
        var current = MakeEpisode(
            1,
            14,
            "Previous Episode",
            new AudioTrackInfo(1, "ger", "German", null, true),
            new AudioTrackInfo(2, "jpn", "Japanese", null, false));

        var next = MakeEpisode(
            1,
            15,
            "Sub Only Episode",
            new AudioTrackInfo(1, "jpn", "Japanese", null, true),
            new AudioTrackInfo(2, "eng", "English", null, false));

        var config = new PluginConfiguration();
        var result = DubCheckEvaluator.Evaluate(current, next, activeAudioStreamIndex: 1, null, config);

        Assert.True(result.ShouldNotify);
        Assert.Equal("dub_missing", result.Reason);
        Assert.Equal("deu", result.CurrentLanguageCode);
        Assert.Equal("German", result.CurrentLanguageName);
        Assert.Equal("S01E15", result.NextEpisodeCode);
        Assert.Equal("Auto", result.OverlayLanguage);
        Assert.Equal("Dub Language Unavailable", result.NoticeTitle);
        Assert.Equal("Yes, continue watching", result.ContinueButtonText);
        Assert.Equal("No, thanks", result.DeclineButtonText);
        Assert.Contains("The next episode (S01E15 - Sub Only Episode) is not available in German. Available audio languages: Japanese, English.", result.NoticeMessage);
        Assert.Equal(2, result.AvailableLanguages.Count);
        Assert.Contains(result.AvailableLanguages, l => l.Code == "jpn");
        Assert.Contains(result.AvailableLanguages, l => l.Code == "eng");
    }

    [Fact]
    public void Evaluate_DoesNotTriggerWhenNextEpisodeHasEquivalentIsoCode()
    {
        var current = MakeEpisode(
            1,
            1,
            "Ep 1",
            new AudioTrackInfo(1, "ger", "German", null, true));

        var next = MakeEpisode(
            1,
            2,
            "Ep 2",
            new AudioTrackInfo(1, "de", "Deutsch", null, true),
            new AudioTrackInfo(2, "jpn", "Japanese", null, false));

        var result = DubCheckEvaluator.Evaluate(current, next, activeAudioStreamIndex: 1, null, new PluginConfiguration());

        Assert.False(result.ShouldNotify);
        Assert.Equal("dub_available", result.Reason);
    }

    [Fact]
    public void Evaluate_DoesNotTriggerWhenNextEpisodeHasNoRecognizedLanguagesAndSettingEnabled()
    {
        var current = MakeEpisode(
            1,
            1,
            "Ep 1",
            new AudioTrackInfo(1, "deu", "German", null, true));

        var next = MakeEpisode(
            1,
            2,
            "Ep 2",
            new AudioTrackInfo(1, "und", "Track 1", null, true));

        var config = new PluginConfiguration { OnlyTriggerWhenOtherLanguagesExist = true };
        var result = DubCheckEvaluator.Evaluate(current, next, activeAudioStreamIndex: 1, null, config);

        Assert.False(result.ShouldNotify);
        Assert.Equal("no_other_languages", result.Reason);
    }

    [Fact]
    public void Evaluate_DoesNotTriggerWhenPluginDisabled()
    {
        var current = MakeEpisode(1, 1, "Ep 1", new AudioTrackInfo(1, "deu", "German", null, true));
        var next = MakeEpisode(1, 2, "Ep 2", new AudioTrackInfo(1, "jpn", "Japanese", null, true));

        var config = new PluginConfiguration { Enabled = false };
        var result = DubCheckEvaluator.Evaluate(current, next, 1, null, config);

        Assert.False(result.ShouldNotify);
        Assert.Equal("disabled", result.Reason);
    }

    [Fact]
    public void Evaluate_UsesGermanStringsAndLocalizedLanguageNamesWhenOverlayLanguageIsGerman()
    {
        var current = MakeEpisode(
            1,
            14,
            "Previous Episode",
            new AudioTrackInfo(1, "ger", "German", null, true));

        var next = MakeEpisode(
            1,
            15,
            "Sub Only Episode",
            new AudioTrackInfo(1, "jpn", "Japanese", null, true),
            new AudioTrackInfo(2, "eng", "English", null, false));

        var config = new PluginConfiguration { OverlayLanguage = "German" };
        var result = DubCheckEvaluator.Evaluate(current, next, activeAudioStreamIndex: 1, null, config);

        Assert.True(result.ShouldNotify);
        Assert.Equal("German", result.OverlayLanguage);
        Assert.Equal("Synchronisation nicht verfügbar", result.NoticeTitle);
        Assert.Equal("Ja, ich möchte weiterschauen", result.ContinueButtonText);
        Assert.Equal("Nein, danke", result.DeclineButtonText);
        Assert.Equal(
            "Die nächste Folge (S01E15 - Sub Only Episode) ist nicht auf Deutsch verfügbar. Verfügbare Audiosprachen: Japanisch, Englisch. Möchtest du trotzdem weiterschauen?",
            result.NoticeMessage);
    }

    [Fact]
    public void Evaluate_UsesEnglishStringsWhenOverlayLanguageIsEnglish()
    {
        var current = MakeEpisode(
            1,
            14,
            "Previous Episode",
            new AudioTrackInfo(1, "ger", "German", null, true));

        var next = MakeEpisode(
            1,
            15,
            "Sub Only Episode",
            new AudioTrackInfo(1, "jpn", "Japanese", null, true));

        var config = new PluginConfiguration { OverlayLanguage = "English" };
        var result = DubCheckEvaluator.Evaluate(current, next, activeAudioStreamIndex: 1, null, config);

        Assert.True(result.ShouldNotify);
        Assert.Equal("English", result.OverlayLanguage);
        Assert.Equal("Dub Language Unavailable", result.NoticeTitle);
        Assert.Equal("Yes, continue watching", result.ContinueButtonText);
        Assert.Equal("No, thanks", result.DeclineButtonText);
    }

    [Fact]
    public void Evaluate_PreservesCustomOverridesWhileTreatingAutoAsDefault()
    {
        var current = MakeEpisode(1, 1, "Ep 1", new AudioTrackInfo(1, "deu", "German", null, true));
        var next = MakeEpisode(1, 2, "Ep 2", new AudioTrackInfo(1, "jpn", "Japanese", null, true));

        var config = new PluginConfiguration
        {
            OverlayLanguage = "German",
            NoticeTitle = "Custom Title",
            NoticeMessageTemplate = "Auto",
            ContinueButtonText = "Continue!",
            DeclineButtonText = string.Empty
        };

        var result = DubCheckEvaluator.Evaluate(current, next, activeAudioStreamIndex: 1, null, config);

        Assert.Equal("Custom Title", result.NoticeTitle);
        Assert.Equal(string.Empty, result.NoticeMessageTemplate);
        Assert.Contains("Die nächste Folge", result.NoticeMessage);
        Assert.Equal("Continue!", result.ContinueButtonText);
        Assert.Equal("Nein, danke", result.DeclineButtonText);
    }

    [Theory]
    [InlineData(null, "Auto")]
    [InlineData("", "Auto")]
    [InlineData("auto", "Auto")]
    [InlineData("German", "German")]
    [InlineData("de", "German")]
    [InlineData("deu", "German")]
    [InlineData("Deutsch", "German")]
    [InlineData("English", "English")]
    [InlineData("en", "English")]
    [InlineData("unknown", "Auto")]
    public void NormalizeOverlayLanguage_ReturnsExpectedMode(string? input, string expected)
    {
        Assert.Equal(expected, DubCheckEvaluator.NormalizeOverlayLanguage(input));
    }
}
