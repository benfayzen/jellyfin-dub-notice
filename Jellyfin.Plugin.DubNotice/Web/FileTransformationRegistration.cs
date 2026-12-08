using System;
using System.Collections;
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
        FileTransformationCallback.Logger = logger;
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
                _logger.LogInformation("[DubNotice] File Transformation plugin not detected; using built-in ASP.NET middleware for web injection.");
                return Task.CompletedTask;
            }

            var pluginInterfaceType = fileTransformationAssembly.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface");
            var registerMethod = pluginInterfaceType?.GetMethod("RegisterTransformation", BindingFlags.Public | BindingFlags.Static);
            if (registerMethod is null)
            {
                _logger.LogInformation("[DubNotice] File Transformation PluginInterface.RegisterTransformation not found; using built-in ASP.NET middleware.");
                return Task.CompletedTask;
            }

            var parameters = registerMethod.GetParameters();
            if (parameters.Length != 1)
            {
                _logger.LogInformation("[DubNotice] Unsupported File Transformation RegisterTransformation signature; using built-in ASP.NET middleware.");
                return Task.CompletedTask;
            }

            var paramType = parameters[0].ParameterType;
            object? payload = BuildPayload(paramType);
            if (payload is null)
            {
                _logger.LogInformation("[DubNotice] Could not construct File Transformation payload for {ParamType}; using built-in ASP.NET middleware.", paramType.FullName);
                return Task.CompletedTask;
            }

            registerMethod.Invoke(null, new[] { payload });
            IsRegistered = true;
            _logger.LogInformation("[DubNotice] Registered Dub Notice web injection with File Transformation plugin.");
        }
        catch (Exception ex)
        {
            IsRegistered = false;
            _logger.LogWarning(ex, "[DubNotice] File Transformation registration failed; falling back to built-in ASP.NET middleware.");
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
            _logger.LogDebug(ex, "[DubNotice] Error while unregistering File Transformation.");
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
    internal static ILogger? Logger { get; set; }

    /// <summary>
    /// Transforms <c>index.html</c> content to include Dub Notice assets.
    /// </summary>
    public static string Transform(object? payload)
    {
        var config = Plugin.Instance?.Configuration;
        var debugLogging = config?.EnableDebugLogging == true;
        var payloadType = payload?.GetType().FullName ?? "(null)";

        var contents = ExtractContents(payload);
        if (string.IsNullOrEmpty(contents))
        {
            if (debugLogging)
            {
                Logger?.LogInformation(
                    "[DubNotice] FileTransformationCallback.Transform: payloadType={PayloadType}, result=skipped (empty contents)",
                    payloadType);
            }

            return contents ?? string.Empty;
        }

        if (config is null || !config.Enabled || !config.EnableIndexHtmlInjection)
        {
            if (debugLogging)
            {
                Logger?.LogInformation(
                    "[DubNotice] FileTransformationCallback.Transform: payloadType={PayloadType}, result=skipped (Enabled={Enabled}, EnableIndexHtmlInjection={EnableInjection})",
                    payloadType,
                    config?.Enabled,
                    config?.EnableIndexHtmlInjection);
            }

            return contents;
        }

        var version = Plugin.Instance?.Version.ToString()
            ?? typeof(Plugin).Assembly.GetName().Version?.ToString()
            ?? "1.0.2.0";
        var injected = IndexHtmlInjector.Inject(contents, "/web/index.html", version);
        var didInject = !string.Equals(injected, contents, StringComparison.Ordinal);

        if (debugLogging)
        {
            Logger?.LogInformation(
                "[DubNotice] FileTransformationCallback.Transform: payloadType={PayloadType}, result={Result}",
                payloadType,
                didInject ? "injected" : "skipped (already injected)");
        }

        return injected;
    }

    private static string? ExtractContents(object? payload)
    {
        if (payload is null)
        {
            return null;
        }

        var type = payload.GetType();
        var prop = type.GetProperty("contents") ?? type.GetProperty("Contents");
        if (prop is not null)
        {
            return prop.GetValue(payload)?.ToString();
        }

        if (payload is IDictionary dictionary)
        {
            if (dictionary.Contains("contents"))
            {
                return dictionary["contents"]?.ToString();
            }

            if (dictionary.Contains("Contents"))
            {
                return dictionary["Contents"]?.ToString();
            }
        }

        var indexer = type.GetProperty("Item", new[] { typeof(string) });
        if (indexer is not null)
        {
            return (indexer.GetValue(payload, new object[] { "contents" })
                ?? indexer.GetValue(payload, new object[] { "Contents" }))?.ToString();
        }

        return null;
    }
}
