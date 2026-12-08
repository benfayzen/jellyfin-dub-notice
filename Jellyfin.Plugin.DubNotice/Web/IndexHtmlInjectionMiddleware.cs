using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.DubNotice.Web;

/// <summary>
/// ASP.NET Core middleware that injects Dub Notice client assets into Jellyfin Web's <c>index.html</c>
/// when File Transformation is not handling it.
/// </summary>
public class IndexHtmlInjectionMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>
    /// Initializes a new instance of the <see cref="IndexHtmlInjectionMiddleware"/> class.
    /// </summary>
    public IndexHtmlInjectionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// Intercepts <c>index.html</c> responses and injects the Dub Notice script and stylesheet.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var config = Plugin.Instance?.Configuration;
        if (config is null ||
            !config.Enabled ||
            !config.EnableIndexHtmlInjection ||
            FileTransformationRegistration.IsRegistered ||
            !HttpMethods.IsGet(context.Request.Method) ||
            !IndexHtmlInjector.IsIndexHtmlPath(context.Request.Path.Value))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // Prevent upstream static file/compression middleware from writing compressed bytes into our buffer.
        context.Request.Headers.Remove("Accept-Encoding");

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;

        try
        {
            await _next(context).ConfigureAwait(false);

            buffer.Seek(0, SeekOrigin.Begin);

            if (context.Response.StatusCode == StatusCodes.Status200OK &&
                context.Response.ContentType is not null &&
                context.Response.ContentType.Contains("text/html", StringComparison.OrdinalIgnoreCase))
            {
                using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
                var html = await reader.ReadToEndAsync().ConfigureAwait(false);
                var version = Plugin.Instance?.Version.ToString() ?? "1.0.0.0";
                var injected = IndexHtmlInjector.Inject(html, context.Request.Path.Value, version);
                var bytes = Encoding.UTF8.GetBytes(injected);

                context.Response.Headers.Remove("ETag");
                context.Response.ContentLength = bytes.Length;
                context.Response.Body = originalBody;
                await originalBody.WriteAsync(bytes).ConfigureAwait(false);
                return;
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
