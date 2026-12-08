using System;

namespace Jellyfin.Plugin.DubNotice.Web;

/// <summary>
/// Pure helper for identifying Jellyfin Web <c>index.html</c> paths and injecting Dub Notice assets idempotently.
/// </summary>
public static class IndexHtmlInjector
{
    /// <summary>
    /// Marker attribute placed on injected tags so injection is idempotent.
    /// </summary>
    public const string MarkerAttribute = "data-dub-notice=\"true\"";

    /// <summary>
    /// Determines whether the given request path targets Jellyfin Web's <c>index.html</c> entry point.
    /// </summary>
    public static bool IsIndexHtmlPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var normalized = path.Trim();
        return normalized.Equals("/", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("/web", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("/web/", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("/web/index.html", StringComparison.OrdinalIgnoreCase)
            || normalized.EndsWith("index.html", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Injects the Dub Notice stylesheet and script tags into <paramref name="html"/> if not already present.
    /// </summary>
    public static string Inject(string html, string? requestPath, string version)
    {
        if (string.IsNullOrEmpty(html) || html.Contains(MarkerAttribute, StringComparison.OrdinalIgnoreCase))
        {
            return html;
        }

        var safeVersion = Uri.EscapeDataString(string.IsNullOrWhiteSpace(version) ? "1.0.0" : version);
        var prefix = !string.IsNullOrWhiteSpace(requestPath) &&
                     requestPath.Contains("/web", StringComparison.OrdinalIgnoreCase)
            ? ".."
            : ".";

        var cssTag = $"<link rel=\"stylesheet\" href=\"{prefix}/DubNotice/client.css?v={safeVersion}\" {MarkerAttribute} />";
        var scriptTag = $"<script defer src=\"{prefix}/DubNotice/client.js?v={safeVersion}\" {MarkerAttribute}></script>";

        var updated = html;

        var headCloseIndex = updated.LastIndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (headCloseIndex >= 0)
        {
            updated = updated.Insert(headCloseIndex, $"{cssTag}\n");
        }

        var bodyCloseIndex = updated.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (bodyCloseIndex >= 0)
        {
            var bodyPayload = headCloseIndex >= 0 ? $"{scriptTag}\n" : $"{cssTag}\n{scriptTag}\n";
            updated = updated.Insert(bodyCloseIndex, bodyPayload);
        }
        else if (headCloseIndex < 0)
        {
            updated = $"{updated}\n{cssTag}\n{scriptTag}";
        }

        return updated;
    }
}
