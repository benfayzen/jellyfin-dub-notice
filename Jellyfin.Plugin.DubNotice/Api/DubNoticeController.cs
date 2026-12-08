using System;
using System.IO;
using System.Reflection;
using System.Security.Claims;
using Jellyfin.Plugin.DubNotice.Configuration;
using Jellyfin.Plugin.DubNotice.Models;
using Jellyfin.Plugin.DubNotice.Services;
using Jellyfin.Plugin.DubNotice.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubNotice.Api;

/// <summary>
/// HTTP API controller serving the Dub Notice client assets, configuration, and dub check endpoint.
/// </summary>
[ApiController]
[Route("DubNotice")]
public class DubNoticeController : ControllerBase
{
    private readonly DubCheckService _dubCheckService;
    private readonly ILogger<DubNoticeController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DubNoticeController"/> class.
    /// </summary>
    public DubNoticeController(DubCheckService dubCheckService, ILogger<DubNoticeController> logger)
    {
        _dubCheckService = dubCheckService;
        _logger = logger;
    }

    /// <summary>
    /// Serves the embedded Jellyfin Web client script.
    /// </summary>
    [HttpGet("client.js")]
    [AllowAnonymous]
    [Produces("application/javascript")]
    public ActionResult GetClientScript()
    {
        return ServeEmbeddedResource("Jellyfin.Plugin.DubNotice.Web.dub-notice.js", "application/javascript; charset=utf-8");
    }

    /// <summary>
    /// Serves the embedded Jellyfin Web client stylesheet.
    /// </summary>
    [HttpGet("client.css")]
    [AllowAnonymous]
    [Produces("text/css")]
    public ActionResult GetClientStylesheet()
    {
        return ServeEmbeddedResource("Jellyfin.Plugin.DubNotice.Web.dub-notice.css", "text/css; charset=utf-8");
    }

    /// <summary>
    /// Returns diagnostic status information for verifying the plugin is loaded and active.
    /// </summary>
    [HttpGet("Status")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PluginStatusDto), StatusCodes.Status200OK)]
    public ActionResult<PluginStatusDto> GetStatus()
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var version = Plugin.Instance?.Version.ToString()
            ?? typeof(Plugin).Assembly.GetName().Version?.ToString()
            ?? "unknown";

        return Ok(new PluginStatusDto
        {
            Version = version,
            Enabled = config.Enabled,
            EnableIndexHtmlInjection = config.EnableIndexHtmlInjection,
            EnableDebugLogging = config.EnableDebugLogging,
            FileTransformationRegistered = FileTransformationRegistration.IsRegistered,
            StartupFilterConfigured = IndexHtmlStartupFilter.IsConfigured
        });
    }

    /// <summary>
    /// Returns client-facing plugin configuration.
    /// </summary>
    [HttpGet("Config")]
    [Authorize]
    [ProducesResponseType(typeof(ClientConfigDto), StatusCodes.Status200OK)]
    public ActionResult<ClientConfigDto> GetConfig()
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        return Ok(new ClientConfigDto
        {
            Enabled = config.Enabled,
            InterceptUpNextDialog = config.InterceptUpNextDialog,
            ShowAvailableLanguages = config.ShowAvailableLanguages,
            TriggerSecondsBeforeEnd = Math.Clamp(config.TriggerSecondsBeforeEnd, 3, 300),
            OverlayLanguage = DubCheckEvaluator.NormalizeOverlayLanguage(config.OverlayLanguage),
            ContinueButtonText = config.ContinueButtonText,
            DeclineButtonText = config.DeclineButtonText,
            NoticeTitle = config.NoticeTitle,
            NoticeMessageTemplate = config.NoticeMessageTemplate,
            EnableDebugLogging = config.EnableDebugLogging
        });
    }

    /// <summary>
    /// Checks whether the episode following <paramref name="itemId"/> lacks the currently active audio dub language.
    /// </summary>
    [HttpGet("Check")]
    [Authorize]
    [ProducesResponseType(typeof(DubCheckResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<DubCheckResult> CheckEpisode(
        [FromQuery] Guid itemId,
        [FromQuery] int? audioStreamIndex,
        [FromQuery] string? mediaSourceId,
        [FromQuery] string? audioLanguage)
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var logLevel = config.EnableDebugLogging ? LogLevel.Information : LogLevel.Debug;
        var userId = ResolveUserId();

        _logger.Log(
            logLevel,
            "[DubNotice] GET /DubNotice/Check itemId={ItemId}, userId={UserId}, audioStreamIndex={AudioStreamIndex}, mediaSourceId={MediaSourceId}, audioLanguage={AudioLanguage}",
            itemId,
            userId,
            audioStreamIndex,
            mediaSourceId,
            audioLanguage);

        if (itemId == Guid.Empty)
        {
            _logger.Log(logLevel, "[DubNotice] GET /DubNotice/Check rejected: itemId is empty.");
            return BadRequest("itemId is required.");
        }

        var result = _dubCheckService.CheckEpisode(itemId, userId, audioStreamIndex, mediaSourceId, audioLanguage);
        return Ok(result);
    }

    private ActionResult ServeEmbeddedResource(string resourceName, string contentType)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return NotFound();
        }

        using var reader = new StreamReader(stream);
        var content = reader.ReadToEnd();
        Response.Headers.CacheControl = "no-cache";
        return Content(content, contentType);
    }

    private Guid? ResolveUserId()
    {
        var claim = User.FindFirst("Jellyfin-UserId") ?? User.FindFirst(ClaimTypes.NameIdentifier);
        return claim is not null && Guid.TryParse(claim.Value, out var parsed) ? parsed : null;
    }
}
