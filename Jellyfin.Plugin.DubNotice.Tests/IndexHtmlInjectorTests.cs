using System;
using System.Collections.Generic;
using Jellyfin.Plugin.DubNotice.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Jellyfin.Plugin.DubNotice.Tests;

public class IndexHtmlInjectorTests
{
    [Theory]
    [InlineData("/", true)]
    [InlineData("/index.html", true)]
    [InlineData("/web", true)]
    [InlineData("/web/", true)]
    [InlineData("/web/index.html", true)]
    [InlineData("/jellyfin/web/index.html", true)]
    [InlineData("/web/assets/app.js", false)]
    [InlineData("/DubNotice/client.js", false)]
    [InlineData(null, false)]
    public void IsIndexHtmlPath_MatchesExpectedPaths(string? path, bool expected)
    {
        Assert.Equal(expected, IndexHtmlInjector.IsIndexHtmlPath(path));
    }

    [Fact]
    public void Inject_AddsCssAndScriptAndIsIdempotent()
    {
        const string html = "<html><head><title>Jellyfin</title></head><body><div id=\"app\"></div></body></html>";

        var once = IndexHtmlInjector.Inject(html, "/web/index.html", "1.0.0.0");
        Assert.Contains("../DubNotice/client.css?v=1.0.0.0", once);
        Assert.Contains("../DubNotice/client.js?v=1.0.0.0", once);
        Assert.Contains(IndexHtmlInjector.MarkerAttribute, once);

        var twice = IndexHtmlInjector.Inject(once, "/web/index.html", "1.0.0.0");
        Assert.Equal(once, twice);
    }

    [Fact]
    public void Inject_UsesRootRelativePrefixForRootPath()
    {
        const string html = "<html><head></head><body></body></html>";

        var injected = IndexHtmlInjector.Inject(html, "/", "1.0.0.0");
        Assert.Contains("./DubNotice/client.css?v=1.0.0.0", injected);
        Assert.Contains("./DubNotice/client.js?v=1.0.0.0", injected);
    }

    [Fact]
    public void FileTransformationCallback_Transform_HandlesLowercaseAndUppercaseContents()
    {
        const string html = "<html><head></head><body></body></html>";

        Assert.Equal(string.Empty, FileTransformationCallback.Transform(null));
        Assert.Equal(html, FileTransformationCallback.Transform(new { contents = html }));
        Assert.Equal(html, FileTransformationCallback.Transform(new { Contents = html }));
        Assert.Equal(html, FileTransformationCallback.Transform(new Dictionary<string, object?> { ["contents"] = html }));
        Assert.Equal(html, FileTransformationCallback.Transform(new Dictionary<string, object?> { ["Contents"] = html }));
    }

    [Fact]
    public void IndexHtmlStartupFilter_Configure_SetsIsConfiguredAndLogsInformation()
    {
        var logger = new RecordingLogger<IndexHtmlStartupFilter>();
        var filter = new IndexHtmlStartupFilter(logger);
        var nextCalled = false;
        var app = new StubApplicationBuilder();

        var pipeline = filter.Configure(_ => nextCalled = true);
        pipeline(app);

        Assert.True(nextCalled);
        Assert.True(IndexHtmlStartupFilter.IsConfigured);
        Assert.Contains(
            "[DubNotice] IndexHtmlStartupFilter registered IndexHtmlInjectionMiddleware in ASP.NET Core pipeline.",
            logger.Messages);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }

    private sealed class StubApplicationBuilder : IApplicationBuilder
    {
        public IServiceProvider ApplicationServices { get; set; } = new EmptyServiceProvider();
        public IFeatureCollection ServerFeatures { get; } = new FeatureCollection();
        public IDictionary<string, object?> Properties { get; } = new Dictionary<string, object?>();

        public IApplicationBuilder Use(Func<RequestDelegate, RequestDelegate> middleware) => this;
        public IApplicationBuilder New() => new StubApplicationBuilder();
        public RequestDelegate Build() => _ => System.Threading.Tasks.Task.CompletedTask;

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object? GetService(Type serviceType) => null;
        }
    }
}
