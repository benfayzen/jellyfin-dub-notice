using Jellyfin.Plugin.DubNotice.Web;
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
}
