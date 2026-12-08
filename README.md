# Jellyfin Dub Notice

A Jellyfin 12.x (.NET 10) plugin that brings a **Crunchyroll-style Dub Notice** to Jellyfin Web.

When watching a TV or Anime episode in a specific audio dub language (e.g. German, English, French), the plugin checks the next episode in the series. If the next episode **does not** include the currently playing audio dub language (and has other audio languages available), playback pauses near the end of the episode and displays an overlay asking whether you want to continue watching.

---

## Features

- **Active Audio Dub Detection**: Inspects the active `AudioStreamIndex` and normalizes ISO 639-1, ISO 639-2/B, ISO 639-2/T, BCP-47 tags, and stream titles (e.g. `de`, `ger`, `deu`, `de-DE`, `"Deutsch"`).
- **Next Episode Check**: Finds the next episode in the series (respecting season/episode ordering and skipping Specials when watching regular episodes) and checks its available audio streams.
- **Pre-Auto-Advance Overlay**: Pauses playback at a configurable number of seconds before the episode ends (default: `15s`) and suppresses Jellyfin's native "Up Next" countdown when a dub is missing.
- **Two Configurable Actions**:
  - **Continue** (default: `"Ja ich möchte weiter, schauen"`): Proceeds to play the next episode.
  - **Decline** (default: `"Nein, danke"`): Stops playback, exits fullscreen if active, and navigates to the Series page.
- **Automatic Web Client Injection**:
  - Uses the [Jellyfin File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) plugin via reflection if installed.
  - Falls back seamlessly to a built-in ASP.NET Core middleware (`IStartupFilter`) when File Transformation is not installed — no manual `index.html` edits required.
- **Theme Support**:
  - Default styling follows standard Jellyfin Web UI variables and conventions.
  - Includes [`branding/elegantfin.css`](branding/elegantfin.css) for seamless integration with the **ElegantFin** theme.

---

## Requirements

- **Jellyfin Server**: `12.4.0` or newer (Jellyfin 12.x)
- **.NET Runtime**: `.NET 10.0` (bundled with Jellyfin 12.x)

---

## Installation

### Option 1: Manual Installation

1. Download the latest `jellyfin-dub-notice_<version>.zip` from the GitHub Releases page (or build from source).
2. Extract `Jellyfin.Plugin.DubNotice.dll` into your Jellyfin `plugins/Dub Notice/` directory (e.g. `/config/plugins/Dub Notice/` in Docker).
3. Restart Jellyfin.
4. Open **Dashboard -> Plugins -> Dub Notice** to review or customize settings.

### Option 2: Build from Source

```bash
dotnet restore Jellyfin.Plugin.DubNotice.sln
dotnet test Jellyfin.Plugin.DubNotice.sln -c Release
dotnet publish Jellyfin.Plugin.DubNotice/Jellyfin.Plugin.DubNotice.csproj -c Release -o ./publish
```

Copy `./publish/Jellyfin.Plugin.DubNotice.dll` into your Jellyfin `plugins/Dub Notice/` directory and restart Jellyfin.

---

## Configuration

Navigate to **Dashboard -> Plugins -> Dub Notice**:

| Setting | Default | Description |
| --- | --- | --- |
| **Enable Dub Notice** | `true` | Master toggle for dub checks and the overlay. |
| **Enable Automatic Web Client Injection** | `true` | Injects the client JS/CSS into Jellyfin Web `index.html`. |
| **Intercept Jellyfin "Up Next" Dialog** | `true` | Suppresses Jellyfin's native Up Next countdown when the dub is missing. |
| **Require Other Audio Languages on Next Episode** | `true` | Only triggers when the next episode has at least one other recognized audio language. |
| **Show Available Language Badges** | `true` | Shows missing and available language pills inside the overlay. |
| **Trigger Seconds Before Episode End** | `15` | Seconds before the end of the episode to pause and show the overlay (`3–300`). |
| **Overlay Title** | `Dub Language Unavailable` | Heading shown in the overlay. |
| **Overlay Message Template** | `The next episode ({nextEpisode}) is not available in {currentLanguage}. Available audio languages: {availableLanguages}. Do you want to continue watching anyway?` | Message template supporting `{seriesName}`, `{nextEpisode}`, `{currentLanguage}`, `{availableLanguages}`. |
| **Continue Button Text** | `Ja ich möchte weiter, schauen` | Label for the button that plays the next episode. |
| **Decline Button Text** | `Nein, danke` | Label for the button that exits playback and opens the series page. |
| **Ignored Language Codes** | `und,zxx,mul,qaa` | Comma-separated language codes ignored during detection. |

---

## ElegantFin Theme Styling

To match the **ElegantFin** theme's frosted glass panels, corner radii, and accent colors:

1. Open [`branding/elegantfin.css`](branding/elegantfin.css).
2. Copy its contents.
3. In Jellyfin, go to **Dashboard -> General -> Branding -> Custom CSS** (or **Dashboard -> Branding** on newer versions).
4. Paste the CSS **below** your ElegantFin `@import` line and click **Save**.
5. Perform a hard refresh (`Ctrl + Shift + R` / `Cmd + Shift + R`) in your browser.

---

## License

This project is licensed under the **GNU General Public License v3.0** — see [LICENSE](LICENSE).
