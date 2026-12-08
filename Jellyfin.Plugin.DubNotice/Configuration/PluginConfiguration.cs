using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.DubNotice.Configuration;

/// <summary>
/// Configuration options for the Dub Notice plugin.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Gets or sets a value indicating whether the dub notice feature is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the plugin automatically injects its web script into index.html.
    /// </summary>
    public bool EnableIndexHtmlInjection { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether Jellyfin's native Up Next dialog should be intercepted when a dub notice is required.
    /// </summary>
    public bool InterceptUpNextDialog { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the notice should only trigger if the next episode has at least one other recognized audio language.
    /// </summary>
    public bool OnlyTriggerWhenOtherLanguagesExist { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether available audio language badges should be shown in the overlay.
    /// </summary>
    public bool ShowAvailableLanguages { get; set; } = true;

    /// <summary>
    /// Gets or sets how many seconds before the end of an episode the notice should appear.
    /// </summary>
    public int TriggerSecondsBeforeEnd { get; set; } = 15;

    /// <summary>
    /// Gets or sets the label of the button that continues playback to the next episode.
    /// </summary>
    public string ContinueButtonText { get; set; } = "Ja ich möchte weiter, schauen";

    /// <summary>
    /// Gets or sets the label of the button that stops playback and navigates to the series page.
    /// </summary>
    public string DeclineButtonText { get; set; } = "Nein, danke";

    /// <summary>
    /// Gets or sets the heading displayed in the dub notice overlay.
    /// </summary>
    public string NoticeTitle { get; set; } = "Dub Language Unavailable";

    /// <summary>
    /// Gets or sets the message template displayed in the dub notice overlay.
    /// Supported placeholders: {seriesName}, {nextEpisode}, {currentLanguage}, {availableLanguages}.
    /// </summary>
    public string NoticeMessageTemplate { get; set; } =
        "The next episode ({nextEpisode}) is not available in {currentLanguage}. Available audio languages: {availableLanguages}. Do you want to continue watching anyway?";

    /// <summary>
    /// Gets or sets a comma-separated list of language codes to ignore (for example: und, zxx, mul, qaa).
    /// </summary>
    public string IgnoredLanguages { get; set; } = "und,zxx,mul,qaa";

    /// <summary>
    /// Gets or sets a value indicating whether verbose debug logging is enabled in Jellyfin Server Logs and Browser DevTools Console.
    /// </summary>
    public bool EnableDebugLogging { get; set; } = false;
}
