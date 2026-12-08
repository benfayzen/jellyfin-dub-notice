using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DubNotice.Web;

/// <summary>
/// Integrates with the optional Jellyfin File Transformation plugin via reflection when installed,
/// falling back gracefully to <see cref="IndexHtmlInjectionMiddleware"/> otherwise.
/// </summary>
public class FileTransformationRegistration : IHostedService
{
    private static readonly Guid TransformationId = new("5b84b17e-4b3e-46f0-9c1a-77a9e044d311");
    private readonly ILogger<FileTransformationRegistration> _logger;

    /// <summary>
    /// Gets a value indicating whether File Transformation registration succeeded.
    /// </summary>
    public static bool IsRegistered { get; private set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="FileTransformationRegistration"/> class.
    /// </summary>
    public FileTransformationRegistration(ILogger<FileTransformationRegistration> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        IsRegistered = false;

        try
        {
            var fileTransformationAssembly = AssemblyLoadContext.All
                .SelectMany(ctx => ctx.Assemblies)
                .FirstOrDefault(a => a.FullName?.Contains("FileTransformation", StringComparison.OrdinalIgnoreCase) ?? false);

            if (fileTransformationAssembly is null)
            {
                _logger.LogInformation("File Transformation plugin not detected; using built-in ASP.NET middleware for web injection.");
                return Task.CompletedTask;
            }

            var pluginInterfaceType = fileTransformationAssembly.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface");
            var registerMethod = pluginInterfaceType?.GetMethod("RegisterTransformation", BindingFlags.Public | BindingFlags.Static);
            if (registerMethod is null)
            {
                _logger.LogInformation("File Transformation PluginInterface.RegisterTransformation not found; using built-in ASP.NET middleware.");
                return Task.CompletedTask;
            }

            var parameters = registerMethod.GetParameters();
            if (parameters.Length != 1)
            {
                _logger.LogInformation("Unsupported File Transformation RegisterTransformation signature; using built-in ASP.NET middleware.");
                return Task.CompletedTask;
            }

            var paramType = parameters[0].ParameterType;
            object? payload = BuildPayload(paramType);
            if (payload is null)
            {
                _logger.LogInformation("Could not construct File Transformation payload for {ParamType}; using built-in ASP.NET middleware.", paramType.FullName);
                return Task.CompletedTask;
            }

            registerMethod.Invoke(null, new[] { payload });
            IsRegistered = true;
            _logger.LogInformation("Registered Dub Notice web injection with File Transformation plugin.");
        }
        catch (Exception ex)
        {
            IsRegistered = false;
            _logger.LogWarning(ex, "File Transformation registration failed; falling back to built-in ASP.NET middleware.");
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (!IsRegistered)
        {
            return Task.CompletedTask;
        }

        try
        {
            var fileTransformationAssembly = AssemblyLoadContext.All
                .SelectMany(ctx => ctx.Assemblies)
                .FirstOrDefault(a => a.FullName?.Contains("FileTransformation", StringComparison.OrdinalIgnoreCase) ?? false);

            var pluginInterfaceType = fileTransformationAssembly?.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface");
            var removeMethod = pluginInterfaceType?.GetMethod("RemoveTransformation", BindingFlags.Public | BindingFlags.Static);
            removeMethod?.Invoke(null, new object[] { TransformationId });
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error while unregistering File Transformation.");
        }
        finally
        {
            IsRegistered = false;
        }

        return Task.CompletedTask;
    }

    private static object? BuildPayload(Type paramType)
    {
        var values = new Dictionary<string, object?>
        {
            ["id"] = TransformationId.ToString(),
            ["fileNamePattern"] = @"index\.html$",
            ["callbackAssembly"] = typeof(FileTransformationCallback).Assembly.FullName,
            ["callbackClass"] = typeof(FileTransformationCallback).FullName,
            ["callbackMethod"] = nameof(FileTransformationCallback.Transform)
        };

        // Support Newtonsoft.Json.Linq.JObject without taking a compile-time dependency.
        if (string.Equals(paramType.FullName, "Newtonsoft.Json.Linq.JObject", StringComparison.Ordinal))
        {
            var fromObject = paramType.GetMethod("FromObject", new[] { typeof(object) });
            return fromObject?.Invoke(null, new object[] { values });
        }

        return null;
    }
}

/// <summary>
/// Callback invoked by the File Transformation plugin when transforming <c>index.html</c>.
/// </summary>
public static class FileTransformationCallback
{
    /// <summary>
    /// Transforms <c>index.html</c> content to include Dub Notice assets.
    /// </summary>
    public static string Transform(object? payload)
    {
        var contents = ExtractContents(payload);
        if (string.IsNullOrEmpty(contents))
        {
            return contents ?? string.Empty;
        }

        var config = Plugin.Instance?.Configuration;
        if (config is null || !config.Enabled || !config.EnableIndexHtmlInjection)
        {
            return contents;
        }

        var version = Plugin.Instance?.Version.ToString() ?? "1.0.0.0";
        return IndexHtmlInjector.Inject(contents, "/web/index.html", version);
    }

    private static string? ExtractContents(object? payload)
    {
        if (payload is null)
        {
            return null;
        }

        var type = payload.GetType();
        var prop = type.GetProperty("contents") ?? type.GetProperty("Contents");
        return prop?.GetValue(payload)?.ToString();
    }
}
