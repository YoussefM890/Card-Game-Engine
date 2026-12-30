using System.Net;
using System.Text.RegularExpressions;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Library;

namespace Card_Game_Engine.Tests.Library;

/// <summary>v0.62: scripts only from the app itself, and still everything the page needs.</summary>
public class PageRulesTests : IDisposable
{
    private readonly LibraryBench _bench = new("war");

    private static string[] Of(string kind) => PageRules.Text.Split(';').Select(r => r.Trim().Split(' ')).Single(r => r[0] == kind)[1..];

    [Fact]
    public async Task Every_answer_says_it()
    {
        using var app = RunningApp.Start(_bench, null);
        foreach (var path in new[] { "/", "/manage", "/health", "/api/library", "/api/owner/me", "/api/owner/library", "/api/nothing", "/assets/library/war.json" })
        {
            using var answer = await app.Web.GetAsync(path);
            Assert.Equal(PageRules.Text, string.Join("", answer.Headers.GetValues("Content-Security-Policy")));
            Assert.Equal("nosniff", string.Join("", answer.Headers.GetValues("X-Content-Type-Options")));
        }
    }

    [Fact]
    public void Scripts_come_only_from_the_app()
    {
        Assert.Equal(new[] { "'self'" }, Of("script-src"));
        Assert.Equal(new[] { "'none'" }, Of("object-src"));
        Assert.Equal(new[] { "'self'" }, Of("base-uri"));
        Assert.DoesNotContain("*", PageRules.Text);
        // Nothing may be sent to another site either
        Assert.DoesNotContain(Of("connect-src").Concat(Of("form-action")).Concat(Of("img-src")), from => from.Contains("//") || from is "https:" or "http:");
    }

    /// <summary>The page's own needs: a new file from another site, or a script written in the page, would be left out without a word.</summary>
    [Fact]
    public void The_page_asks_for_nothing_else()
    {
        var client = Path.GetFullPath(Path.Combine(Simulation.LibraryGamesTests.Folder(), "..", "..", ".."));
        var page = File.ReadAllText(Path.Combine(client, "src", "index.html"));
        Assert.DoesNotMatch(@"<script|\son\w+=", page);
        var styles = Regex.Matches(page, "<link[^>]*rel=\"stylesheet\"[^>]*>").Select(l => Regex.Match(l.Value, "href=\"([^\"]+)\"").Groups[1].Value).ToArray();
        Assert.NotEmpty(styles);
        Assert.All(styles, style => Assert.Contains(Of("style-src"), from => from.StartsWith("https://") && style.StartsWith(from)));
        // Angular would switch the finished page's styles on with a script in the page
        Assert.Matches("\"inlineCritical\":\\s*false", File.ReadAllText(Path.Combine(client, "angular.json")));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData(" Beta ", "Beta")]
    [InlineData("Be\r\nta", "Beta")]
    [InlineData("A very long mark", "A very long")]
    public void The_mark_of_a_server_is_one_short_word(string? set, string? shown) => Assert.Equal(shown, OwnerAccess.MarkOf(set));

    [Fact]
    public async Task A_visitor_sees_the_mark_of_the_server()
    {
        using (var app = RunningApp.Start(_bench, null)) Assert.Contains("\"mark\":null", await app.Web.GetStringAsync("/api/owner/me"));
        Environment.SetEnvironmentVariable("SERVER_MARK", "Beta");
        try
        {
            using var app = RunningApp.Start(_bench, null);
            Assert.Contains("\"mark\":\"Beta\"", await app.Web.GetStringAsync("/api/owner/me"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SERVER_MARK", null);
        }
    }

    public void Dispose() => _bench.Dispose();
}
