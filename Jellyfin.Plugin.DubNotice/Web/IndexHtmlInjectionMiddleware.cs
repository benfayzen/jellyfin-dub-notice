using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubNotice.Web;

/// <summary>
/// ASP.NET Core middleware that injects Dub Notice client assets into Jellyfin Web's <c>index.html</c>
/// and remains active as an idempotent safety net alongside File Transformation.
/// </summary>
public class IndexHtmlInjectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<IndexHtmlInjectionMiddleware> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="IndexHtmlInjectionMiddleware"/> class.
    /// </summary>
    public IndexHtmlInjectionMiddleware(RequestDelegate next, ILogger<IndexHtmlInjectionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// Intercepts <c>index.html</c> responses and injects the Dub Notice script and stylesheet.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value;
        if (!HttpMethods.IsGet(context.Request.Method) ||
            !IndexHtmlInjector.IsIndexHtmlPath(path))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var config = Plugin.Instance?.Configuration;
        var debugLogging = config?.EnableDebugLogging == true;

        if (config is null ||
            !config.Enabled ||
            !config.EnableIndexHtmlInjection)
        {
            await _next(context).ConfigureAwait(false);

            if (debugLogging)
            {
                _logger.LogInformation(
                    "[DubNotice] IndexHtmlInjectionMiddleware: path={Path}, status={StatusCode}, contentType={ContentType}, fileTransformationRegistered={FileTransformationRegistered}, result=skipped (Enabled={Enabled}, EnableIndexHtmlInjection={EnableInjection})",
                    path,
                    context.Response.StatusCode,
                    context.Response.ContentType ?? "(null)",
                    FileTransformationRegistration.IsRegistered,
                    config?.Enabled,
                    config?.EnableIndexHtmlInjection);
            }

            return;
        }

        // Prevent upstream static file/compression/conditional-cache middleware from returning compressed or 304 Not Modified responses.
        context.Request.Headers.Remove("Accept-Encoding");
        context.Request.Headers.Remove("If-None-Match");
        context.Request.Headers.Remove("If-Modified-Since");

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;

        try
        {
            await _next(context).ConfigureAwait(false);

            buffer.Seek(0, SeekOrigin.Begin);

            var statusCode = context.Response.StatusCode;
            var contentType = context.Response.ContentType;

            if (statusCode == StatusCodes.Status200OK &&
                contentType is not null &&
                contentType.Contains("text/html", StringComparison.OrdinalIgnoreCase))
            {
                using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                var html = await reader.ReadToEndAsync().ConfigureAwait(false);
                var version = Plugin.Instance?.Version.ToString()
                    ?? typeof(Plugin).Assembly.GetName().Version?.ToString()
                    ?? "1.0.2.0";
                var injected = IndexHtmlInjector.Inject(html, path, version);
                var didInject = !string.Equals(injected, html, StringComparison.Ordinal);
                var bytes = Encoding.UTF8.GetBytes(injected);

                context.Response.Headers.Remove("ETag");
                context.Response.Headers.Remove("Last-Modified");
                context.Response.ContentLength = bytes.Length;
                context.Response.Body = originalBody;
                await originalBody.WriteAsync(bytes).ConfigureAwait(false);

                if (debugLogging)
                {
                    _logger.LogInformation(
                        "[DubNotice] IndexHtmlInjectionMiddleware: path={Path}, status={StatusCode}, contentType={ContentType}, fileTransformationRegistered={FileTransformationRegistered}, result={Result}",
                        path,
                        statusCode,
                        contentType,
                        FileTransformationRegistration.IsRegistered,
                        didInject ? "injected" : "skipped (already injected or empty)");
                }

                return;
            }

            if (debugLogging)
            {
                _logger.LogInformation(
                    "[DubNotice] IndexHtmlInjectionMiddleware: path={Path}, status={StatusCode}, contentType={ContentType}, fileTransformationRegistered={FileTransformationRegistered}, result=skipped (status or content-type not eligible)",
                    path,
                    statusCode,
                    contentType ?? "(null)",
                    FileTransformationRegistration.IsRegistered);
            }

            context.Response.Body = originalBody;
            await buffer.CopyToAsync(originalBody).ConfigureAwait(false);
        }
        finally
        {
            context.Response.Body = originalBody;
        }
    }
}
