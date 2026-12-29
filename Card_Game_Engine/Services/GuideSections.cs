using System.Text;
using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Ai;

namespace Card_Game_Engine.Services;

/// <summary>
/// v0.50 (n-ai-guide-on-demand): the AI guide as a core every request gets and sections sent only when needed. The
/// core ends with a short table of contents; the AI asks for sections in a ```guide block (the chat sends them in a
/// hidden round), and a section the game or the request plainly uses comes without asking (a game with tables gets
/// "tables", a Checks error about a variant "variants"). Split by the guide's own "## " headings, so the guide stays
/// one file people and "Use your own AI" read whole.
/// </summary>
public static class GuideSections
{
    /// <param name="Key">What the AI writes to ask for it (tables).</param>
    /// <param name="Heading">The guide's heading it starts at, up to the first space after its number (## 2.10).</param>
    /// <param name="Line">What it is about, in the table of contents.</param>
    public sealed record Section(string Key, string Heading, string Line);

    /// <summary>The sections sent only when needed, in the guide's order. Everything else is the core.</summary>
    public static readonly IReadOnlyList<Section> OnDemand = new Section[]
    {
        new("own-cards", "## 2.8 ", "cards of the game's own (not Ace to King): cardColumns, rank and suit names, card variables"),
        new("variants", "## 2.9 ", "other ways to play the same game (variants, chosen at the start)"),
        new("tables", "## 2.10 ", "tables: write a rule once for every seat (row., tables., each row)"),
        new("functions", "## 2.11 ", "the game's own functions (a formula used in many places)"),
        new("card-values", "## 2.12 ", "values drawn on the cards, all of them or picked ones (health, attack, a cost, a counter), and cards that look frozen, poisoned or used: cardShows"),
        new("look-and-sound", "## 2.13 ", "a table color, sounds, music, how fast or how the cards are shown (instant, all at once, gliding evenly from step to step), and a color, icon or sound on a message"),
        new("effects", "## 2.14 ", "what a change looks like: an attack, a fireball, a heal, an arrow, a card in front; a game's own effects"),
        new("time", "## 2.15 ", "timers (a turn clock, a chess clock, a time limit for a question) and votes"),
        new("trick-taking", "## Recipe A", "recipe: trick-taking games (bidding, trump, teams)"),
        new("capture", "## Recipe B", "recipe: capture games (Chkobba, Casino)"),
        new("shedding", "## Recipe C", "recipe: shedding and collecting games (Crazy Eights, Go Fish)"),
    };

    private static string? _from;
    private static (string Core, Dictionary<string, string> Texts)? _split;

    /// <summary>The guide without the on-demand sections, the table of contents at its end; and each section's text.</summary>
    public static (string Core, Dictionary<string, string> Texts) Split(string guide)
    {
        if (_split is { } kept && ReferenceEquals(_from, guide)) return kept;
        var lines = guide.Replace("\r\n", "\n").Split('\n');
        var texts = new Dictionary<string, string>();
        var core = new StringBuilder();
        Section? open = null;
        var body = new StringBuilder();
        void Close()
        {
            if (open != null) texts[open.Key] = body.ToString().TrimEnd();
            open = null;
            body.Clear();
        }
        foreach (var line in lines)
        {
            if (line.StartsWith("# ") || line.StartsWith("## "))
            {
                Close();
                open = OnDemand.FirstOrDefault(s => line.StartsWith(s.Heading, StringComparison.Ordinal));
            }
            if (open != null) body.AppendLine(line);
            else core.AppendLine(line);
        }
        Close();

        var contents = new StringBuilder("\n# Guide sections sent when asked\n\n")
            .AppendLine("These parts of the guide are not above. Before you write a game that needs one you don't have yet (those " +
                        "you have are at the end of your instructions, under \"# Guide sections you asked for\"), reply with only a guide block naming them, one per " +
                        "line, and nothing else. A game that uses tables (row., tables.), ways to play, functions or cards of its " +
                        "own without its section is sent back, so ask first:")
            .AppendLine().AppendLine("```guide").AppendLine("tables").AppendLine("```").AppendLine()
            .AppendLine("The app sends them and you go on with the same request. Ask once, for what this game needs only.").AppendLine();
        foreach (var section in OnDemand.Where(s => texts.ContainsKey(s.Key)))
            contents.AppendLine($"- {section.Key}: {section.Line}");
        _from = guide;
        _split = (core.ToString().TrimEnd() + "\n" + contents, texts);
        return _split.Value;
    }

    /// <summary>
    /// The sections to send: those asked for, and those the conversation plainly uses (the game it is about, the request,
    /// a Checks error): a game with tables or functions, a way to play, cards of its own, row. or tables. in a formula.
    /// </summary>
    public static List<string> Needed(IEnumerable<string>? asked, IEnumerable<AiChatMessage> messages)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in asked ?? Array.Empty<string>())
            if (OnDemand.Any(s => string.Equals(s.Key, key.Trim(), StringComparison.OrdinalIgnoreCase))) keys.Add(key.Trim().ToLowerInvariant());
        var text = string.Join("\n", messages.Select(m => m.Content ?? ""));
        if (Regex.IsMatch(text, @"""tables""\s*:\s*\[\s*\{|\btables\s*\.\s*\w|\brow\s*\.\s*\w|Table """)) keys.Add("tables");
        if (Regex.IsMatch(text, @"""variants""\s*:\s*\[\s*\{|""variant""\s*:|\bway to play\b|\bVariant """, RegexOptions.IgnoreCase)) keys.Add("variants");
        if (Regex.IsMatch(text, @"""functions""\s*:\s*\[\s*\{|\bFunction \w+\(")) keys.Add("functions");
        if (Regex.IsMatch(text, @"""cardColumns""\s*:|""cards""\s*:\s*\[\s*\{")) keys.Add("own-cards");
        if (Regex.IsMatch(text, @"""cardShows""\s*:\s*\[\s*\{|\bOn the card, value ")) keys.Add("card-values");
        if (Regex.IsMatch(text, @"\b(sounds?|music|background|table colou?r|colou?r of the table|instant(ly)?|glid(e|es|ing)|(no|without|faster|slower|quicker|quick|smooth|smoother|card) animations?|smooth(er|ly)? (moves?|movements?|steps?|motion)|zoom(s|ed|ing)?|big cards?)\b|Look & sound|""appearance""\s*:", RegexOptions.IgnoreCase)) keys.Add("look-and-sound");
        if (Regex.IsMatch(text, @"""effects""\s*:\s*\{|\banimat(e|ed|ions?)\b|\bShow Animation\b|\b(fireball|projectile)s?\b", RegexOptions.IgnoreCase)) keys.Add("effects");
        if (Regex.IsMatch(text, @"""timers""\s*:\s*\[\s*\{|\b(timers?|time limits?|countdown|(turn|chess|game) clocks?|hourglass|\d+ seconds|votes?|voting)\b", RegexOptions.IgnoreCase)) keys.Add("time");
        return OnDemand.Select(s => s.Key).Where(keys.Contains).ToList();
    }

    /// <summary>The sections' texts as the system prompt carries them after the core.</summary>
    public static string Sent(string guide, IReadOnlyList<string> keys)
    {
        if (keys.Count == 0) return "";
        var (_, texts) = Split(guide);
        var sent = new StringBuilder("# Guide sections you asked for\n\n");
        foreach (var key in keys)
            if (texts.TryGetValue(key, out var section))
                sent.AppendLine(section).AppendLine();
        return sent.ToString().TrimEnd();
    }

    /// <summary>The sections a reply asks for in a ```guide block (none: not such a reply).</summary>
    public static List<string> AskedIn(string reply)
    {
        var m = Regex.Match(reply ?? "", @"```guide\s*\n(.*?)```", RegexOptions.Singleline);
        if (!m.Success) return new();
        return m.Groups[1].Value.Split('\n', ',').Select(k => k.Trim().TrimStart('-', ' ').ToLowerInvariant())
            .Where(k => OnDemand.Any(s => s.Key == k)).Distinct().ToList();
    }
}
