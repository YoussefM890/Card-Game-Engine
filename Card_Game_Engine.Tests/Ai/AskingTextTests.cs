using Card_Game_Engine.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace Card_Game_Engine.Tests.Ai;

/// <summary>
/// v0.54 (PO's testing round 2): how and when the AI asks is one text (assets/whatif/asking.md) that the build, in
/// JSON and in code, and both "what if" steps carry, so the places cannot drift apart.
/// </summary>
public class AskingTextTests
{
    private static string FindRoot([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "Card_Game_Engine.csproj"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("Card_Game_Engine not found above the tests"), "Card_Game_Engine");
    }

    private sealed class Env(string root) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(root, "wwwroot");
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Card_Game_Engine";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Development";
    }

    [Fact]
    public void The_build_and_both_steps_carry_the_one_asking_text()
    {
        var root = FindRoot();
        var asking = AiProxyService.LoadWhatIf(root, "asking").Trim();
        Assert.Contains("## Ask, tell, or say nothing", asking);
        Assert.Contains("```questions", asking);

        var ai = new AiProxyService([], new Env(root));
        foreach (var (place, text) in new[]
                 {
                     ("JSON build", ai.BuildSystemPrompt()), ("code build", ai.BuildCodePrompt()),
                     ("facts step", AiProxyService.LoadWhatIf(root, "facts")), ("settle step", AiProxyService.LoadWhatIf(root, "settle")),
                 })
        {
            Assert.True(text.Contains(asking), $"{place} does not carry asking.md");
            // Each place says once how to ask: no second, older copy of the two sections
            Assert.Equal(1, CountOf(text, "## Ask, tell, or say nothing"));
            Assert.Equal(1, CountOf(text, "## How to ask: one ```questions block"));
        }
    }

    private static int CountOf(string text, string part)
    {
        var n = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal)) n++;
        return n;
    }
}
