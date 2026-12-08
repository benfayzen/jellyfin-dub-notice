using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Jellyfin.Plugin.DubNotice.Web;

/// <summary>
/// Registers <see cref="IndexHtmlInjectionMiddleware"/> into Jellyfin's ASP.NET Core request pipeline.
/// </summary>
public class IndexHtmlStartupFilter : IStartupFilter
{
    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.UseMiddleware<IndexHtmlInjectionMiddleware>();
            next(app);
        };
    }
}
