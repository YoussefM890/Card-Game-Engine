using Card_Game_Engine.Models.Ai;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Ai;

/// <summary>v0.50 (n-ai-guide-on-demand): the AI guide as a core and sections sent when needed.</summary>
public class GuideSectionsTests
{
    private static string Guide() => File.ReadAllText(Path.Combine(FindRoot(), "Card_Game_Engine", "ClientApp", "src", "assets", "Ai Guide.md"));

    // From this file's folder (the tests may be built anywhere)
    private static string FindRoot([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "Card_Game_Engine.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Card_Game_Engine not found above the tests");
    }

    private static List<AiChatMessage> Say(string text) => new() { new AiChatMessage { Role = "user", Content = text } };

    [Fact]
    public void Every_section_is_found_and_left_out_of_the_core_which_lists_it()
    {
        var guide = Guide();
        var (core, texts) = GuideSections.Split(guide);
        foreach (var section in GuideSections.OnDemand)
        {
            Assert.True(texts.ContainsKey(section.Key), $"section {section.Key} ({section.Heading}) not found");
            Assert.Contains($"- {section.Key}: ", core);
            Assert.DoesNotContain(texts[section.Key].Split('\n')[0], core);
        }
        Assert.Contains("# Part 1", core);
        Assert.Contains("# Part 4", core);
        Assert.True(core.Length < guide.Length * 0.7, $"core {core.Length} of {guide.Length}");
    }

    [Fact]
    public void Sections_come_when_asked_or_when_the_conversation_uses_them()
    {
        Assert.Equal(new[] { "variants", "tables" }, GuideSections.Needed(new[] { "tables", "Variants", "nonsense" }, Say("Make Hearts")));
        Assert.Empty(GuideSections.Needed(Array.Empty<string>(), Say("Make War, the table is small")));
        Assert.Equal(new[] { "tables" }, GuideSections.Needed(null, Say("""{"tables": [{"name": "Seats"}]}""")));
        Assert.Equal(new[] { "tables" }, GuideSections.Needed(null, Say("""Table "Seats", column Held: formula "cards(row.Hnad)" ...""")));
        Assert.Equal(new[] { "functions" }, GuideSections.Needed(null, Say("""{"functions": [{"name": "isSet"}]}""")));
        Assert.Equal(new[] { "own-cards" }, GuideSections.Needed(null, Say("""{"cardColumns": {"rank": {}}}""")));
    }

    [Fact]
    public void The_chat_passes_on_every_section_the_AI_can_ask_for()
    {
        // (a name missing in the browser's list is never asked of the server: the AI waits for a section that doesn't come)
        var chat = File.ReadAllText(Path.Combine(FindRoot(), "Card_Game_Engine", "ClientApp", "src", "app", "create-game", "ai-chat", "ai-chat.service.ts"));
        var list = System.Text.RegularExpressions.Regex.Match(chat, @"const GUIDE_KEYS = \[(.*?)\]").Groups[1].Value;
        Assert.Equal(GuideSections.OnDemand.Select(s => s.Key), list.Split(',').Select(k => k.Trim(' ', '\'')));
    }

    [Fact]
    public void Effects_come_when_the_words_or_the_game_ask_for_them()
    {
        Assert.Equal(new[] { "effects" }, GuideSections.Needed(null, Say("When a card is hit, show an animation")));
        // v0.61: how the whole game shows what its cards do is said with the look
        Assert.Equal(new[] { "look-and-sound" }, GuideSections.Needed(null, Say("The snake should move instantly")));
        Assert.Contains("look-and-sound", GuideSections.Needed(null, Say("Deal the board without animations")));
        Assert.Equal(new[] { "effects" }, GuideSections.Needed(null, Say("""{"effects": {"fireball": {"looks": "projectile"}}}""")));
        Assert.Empty(GuideSections.Needed(null, Say("The King has a special effect: take another turn")));
    }

    [Fact]
    public void A_reply_asks_in_a_guide_block_and_the_sections_are_sent_after_the_core()
    {
        Assert.Equal(new[] { "tables", "capture" }, GuideSections.AskedIn("```guide\ntables\n- capture\nwhatever\n```"));
        Assert.Empty(GuideSections.AskedIn("Here is the game:\n```json\n{}\n```"));
        var sent = GuideSections.Sent(Guide(), new[] { "tables" });
        Assert.StartsWith("# Guide sections you asked for", sent);
        Assert.Contains("## 2.10 ", sent);
        Assert.Equal("", GuideSections.Sent(Guide(), Array.Empty<string>()));
    }
}
