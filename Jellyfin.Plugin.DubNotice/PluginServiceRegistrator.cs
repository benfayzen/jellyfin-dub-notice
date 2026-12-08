using Jellyfin.Plugin.DubNotice.Services;
using Jellyfin.Plugin.DubNotice.Web;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.DubNotice;

/// <summary>
/// Registers plugin services, ASP.NET Core startup filter, and File Transformation integration.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddScoped<DubCheckService>();
        serviceCollection.AddTransient<IStartupFilter, IndexHtmlStartupFilter>();
        serviceCollection.AddHostedService<FileTransformationRegistration>();
    }
}
