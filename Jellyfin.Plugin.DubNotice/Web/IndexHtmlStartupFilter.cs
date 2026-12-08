using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubNotice.Web;

/// <summary>
/// Registers <see cref="IndexHtmlInjectionMiddleware"/> into Jellyfin's ASP.NET Core request pipeline.
/// </summary>
public class IndexHtmlStartupFilter : IStartupFilter
{
    private readonly ILogger<IndexHtmlStartupFilter> _logger;

    /// <summary>
    /// Gets a value indicating whether <see cref="Configure"/> has been invoked by ASP.NET Core.
    /// </summary>
    public static bool IsConfigured { get; private set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="IndexHtmlStartupFilter"/> class.
    /// </summary>
    public IndexHtmlStartupFilter(ILogger<IndexHtmlStartupFilter> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            IsConfigured = true;
            _logger.LogInformation("[DubNotice] IndexHtmlStartupFilter registered IndexHtmlInjectionMiddleware in ASP.NET Core pipeline.");
            app.UseMiddleware<IndexHtmlInjectionMiddleware>();
            next(app);
        };
    }
}
