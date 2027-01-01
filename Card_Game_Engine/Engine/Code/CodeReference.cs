using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Code;

/// <summary>
/// v0.54: the code form's reference, written from the engine itself (the catalog's steps and triggers with their
/// settings, the classes' properties, the formula words), so a new action, setting or property is in it the day it
/// is added. Part of what the AI is told when it writes code (GET api/code/reference shows it).
/// </summary>
public static class CodeReference
{
    private static string? _text;

    public static string Text => _text ??= Write();

    private static string Write()
    {
        var text = new StringBuilder();
        text.AppendLine("# CODE REFERENCE (written from the engine: every step, trigger and setting there is)");
        text.AppendLine();
        text.AppendLine("A setting's code name is shown as `name=`. The ones in `step(a, b)` are usually written without their name, in that order; " +
                        "the ones after \"Then:\" may follow them without their name too, in their order, or go anywhere by name. \"Named only\": always with the name.");
        text.AppendLine("A setting left out has its default (shown as `= value`). Choices of a setting are words, written bare: `style=big_in_the_middle`.");

        text.AppendLine();
        text.AppendLine("## Steps (the lines of a rule)");
        foreach (var action in EngineRegistry.Catalog.Actions) Element(text, action);

        text.AppendLine();
        text.AppendLine("## Triggers (in @when(...): a trigger by its name, a button, or a condition)");
        foreach (var trigger in EngineRegistry.Catalog.Triggers.Where(t => t.Id != (int)TriggerEnum.Condition)) Element(text, trigger);

        text.AppendLine();
        text.AppendLine("## Things made at the top (X = Kind(...)), with their settings by name");
        Thing(text, "Player(\"role\", ...)", typeof(Models.Global.Classes.Player), new[] { "sits= bottom | top | left | right", "team=Side" },
            "id", "role", "teamId", "perspective");
        Thing(text, "Team(\"name\", ...)", typeof(Models.Global.Classes.Team), Array.Empty<string>(), "id", "name");
        Thing(text, "Cell(row=, column=, ...)", typeof(Models.CreateGame.Classes.GridItem),
            new[] { "wide=", "tall=", "sees= everyone | nobody | [Player_1, Side_1]" }, "id", "visibility", "visibleTo", "visibleToTeams", "mergeTo", "name");
        Thing(text, "PlayerAction(\"what it does\", ...)", typeof(Models.CreateGame.Classes.ManualTrigger), new[] { "shown_to=[Player_1, ...]", "keys= \"Space\" | [\"Space\", \"Enter\"] | {\"Up\": [cells it taps], ...}" },
            "id", "description", "visibleTo", "keys");
        Thing(text, "Table(columns={...}, rows=[...], ...)", typeof(Tables.GameTable), Array.Empty<string>(), "id", "columns", "rows");
        text.AppendLine($"- Variables: game.X / player.X / team.X / card.X = {string.Join(", ", CodeWriter.TypeNames.Values.Select(v => v == "Choice" ? "Choice(\"a\", \"b\", start=\"a\")" : v + "(start)"))}; " +
                        "settings: " + string.Join(", ", Properties(typeof(VariableDefinition), "id", "name", "type", "scope", "initialValue", "options", "visibility", "exceptions")
                            .Append("seen_by").Append("exceptions")) + ".");
        text.AppendLine($"- Timers: game.X / player.X (one each player has) = {CodeReader.TimerWord}(seconds, ...): " +
                        string.Join(", ", Properties(typeof(Timers.TimerDefinition), "id", "name", "time", "each")) + ". " +
                        $"place= {string.Join(" | ", Timers.TimerPlaces.All.Select(CardShowNames.InCode))}, or cell=Deck; look= {string.Join(", ", Timers.TimerLooks.All.Select(l => CardShowNames.InCode(l.Id)))}; " +
                        "last= how many seconds are the last ones (5), with last_color=, last_pulse=, last_sound=.");
        text.AppendLine("- Checks Simulate runs: " + string.Join(", ", Enum.GetValues<Simulation.GameTestKindEnum>().Select(k => $"{CodeNames.Of(k)}(\"what\", formula)")) + ".");

        text.AppendLine();
        OnTheCards(text);

        text.AppendLine();
        LookAndSound(text);

        text.AppendLine();
        OwnEffects(text);

        text.AppendLine();
        text.AppendLine("## Formula words (the functions every game has)");
        text.AppendLine(string.Join(", ", Expression.BuiltInFunctions.OrderBy(f => f, StringComparer.Ordinal)));
        return text.ToString();
    }

    /// <summary>v0.55: the values drawn on the cards, with every look, place, change and drawing there is.</summary>
    private static void OnTheCards(StringBuilder text)
    {
        static string Names(IEnumerable<string> names) => string.Join(", ", names.Select(CardShowNames.InCode));
        static string Looks(CardLookGroupEnum group) => string.Join(", ", CardShowNames.Looks.Where(l => l.Group == group).Select(l =>
            CardShowNames.InCode(l.Id) + (l.Id == l.Name.ToLowerInvariant() ? "" : $" ({l.Name.ToLowerInvariant()})")));
        static string Effects(CardEffectUseEnum use) => Names(CardShowNames.Effects.Where(e => e.Use == use).Select(e => e.Id));

        text.AppendLine($"## Values on the cards: on_card(this.X, ...), at most {CardShow.Most} on one card (looks only, no rule reads them)");
        text.AppendLine("- Settings: " + string.Join(", ", Properties(typeof(CardShow), "id", "value")) + ". One left out is what the look comes with.");
        text.AppendLine("- cards=[\"Captain\", \"Cannon\"]: only these cards of the deck have it, by name. Left out: every card.");
        text.AppendLine($"- look=, numbers and badges (these write words too, but not digital, fraction and word): {Looks(CardLookGroupEnum.Numbers)}.");
        text.AppendLine($"- look=, bars and gauges (these and the next two need full=, a Max on the variable, or a start above 0): {Looks(CardLookGroupEnum.Bars)}.");
        text.AppendLine($"- look=, one piece per point: {Looks(CardLookGroupEnum.Pieces)}.");
        text.AppendLine($"- look=, the whole card, no at=: {Looks(CardLookGroupEnum.Card)}.");
        text.AppendLine($"- look=, a state (how a card is for as long as something is true; at most {CardShow.MostStates}, besides the values): {Looks(CardLookGroupEnum.State)}. " +
                        "It needs no value, only when=: on_card(look=iced, when=this.Frozen > 0). Its start, its quiet movement and its end come by themselves; change the variable, never the look.");
        text.AppendLine($"- at= {string.Join(" | ", CardShowNames.Places.Select(CardShowNames.InCode))}; higher= {string.Join(" | ", CardShowNames.Higher)}; " +
                        $"number_at= {string.Join(" | ", CardShowNames.Seats)}; color_mode= {string.Join(" | ", CardShowNames.ColorModes)}; travel= {string.Join(" | ", CardShowNames.Travels.Keys)}.");
        text.AppendLine($"- down=[...] and up=[...], at most {CardShowNames.MostEffects} each. For going down: {Effects(CardEffectUseEnum.Down)}. For going up: {Effects(CardEffectUseEnum.Up)}. " +
                        $"Either way: {Effects(CardEffectUseEnum.Both)}.");
        text.AppendLine($"- shape= (badge, liquid) and icon=: {Names(CardShowNames.Figures.Keys)}.");
    }

    /// <summary>v0.59: the game's own effects, each made of one of the app's.</summary>
    private static void OwnEffects(StringBuilder text)
    {
        static string Ids(bool onValue) => string.Join(", ", Effects.EffectCatalog.All.Where(e => e.OnValue == onValue).Select(e => e.Id));
        text.AppendLine("## The game's own effects: effects({\"fireball\": {...}}) (looks only)");
        text.AppendLine($"- Each by its id (small letters, digits and _): \"looks\" is the effect of the app it is made of ({Ids(true)}; for show_animation also {Ids(false)}). " +
                        "Optional: \"name\", \"color\", \"sound\", \"text\" ({amount} and formulas work), \"speed\" (\"slow\", \"fast\"). A step names it by its id: effect=fireball.");
    }

    /// <summary>v0.57: the look with its sounds, and the names a sound may have.</summary>
    private static void LookAndSound(StringBuilder text)
    {
        static string Ids(IEnumerable<Appearance.AppearanceCatalog.Option> options) => string.Join(" | ", options.Select(o => $"\"{o.Id}\""));
        text.AppendLine("## The look and the sounds: look(...) (no rule reads them)");
        text.AppendLine($"- Settings: {string.Join(", ", Properties(typeof(Appearance.GameAppearance)))}.");
        text.AppendLine($"- table= {Ids(Appearance.AppearanceCatalog.Tables)}, any color like \"#2b5d3a\", or a picture of the game's own files; " +
                        $"theme= {Ids(Appearance.AppearanceCatalog.Themes)}; card_back= {Ids(Appearance.AppearanceCatalog.CardBacks)}; " +
                        $"card_face= {Ids(Appearance.AppearanceCatalog.CardFaces)}; animation_speed= {Ids(Appearance.AppearanceCatalog.AnimationSpeeds)}; " +
                        "card_zoom=False: a card the mouse rests on isn't shown big (a board of pieces, a game of speed).");
        text.AppendLine("- sounds={\"card.place\": \"thunder\"}: what the app makes a sound for, and the sound played there. What: " +
                        string.Join(", ", Appearance.SoundCatalog.Heard.Select(e => $"\"{e.Id}\" ({e.Name.ToLowerInvariant()})")) + ".");
        text.AppendLine("- animations={\"card.move\": \"none\"}: how the whole game shows what its cards do; left out: the app's way. \"none\" is instant (nothing waits for it), \"fast\" takes half " +
                        "the time, \"glide\" slides on evenly from step to step of a timer and nothing waits for it. What, and its other choices: " + string.Join("; ", Appearance.AnimationCatalog.Lines.Select(l => $"\"{l.Id}\" ({l.Name.ToLowerInvariant()})" +
                        string.Concat(l.Choices.Where(c => c.Id is not (Appearance.AnimationCatalog.None or Appearance.AnimationCatalog.Fast)).Select(c => $" \"{c.Id}\"")))) +
                        ". A step shows its own cards another way with animation= (normal, fast, glow, glide, none).");
        text.AppendLine($"- Behind the cards: pictures(behind=...) for all of them, behind= of a Card for one: {Appearance.BehindCard.Words}. " +
                        "pictures(back=\"none\"): nobody sees a face-down card. A card with behind=\"none\" on a pile shows the card under it (a name or a rank and suit " +
                        "never lies on another one): a piece needs no picture of its square, one card is enough.");
        text.AppendLine("- A card without a picture or a rank and suit shows its name: pictures(show_name=False) writes it on no card, show_name=False (or True) of a Card " +
                        "says it for one. Rules and messages use the name as ever.");
        text.AppendLine($"- A sound is a file of the game's own by its id, \"none\", or one of the app's: the names above{string.Concat(Appearance.SoundCatalog.Extra.Select(s => $", \"{s.Id}\""))}.");
    }

    private static void Element(StringBuilder text, ElementDefinition element)
    {
        var order = CodeNames.InOrder(element);
        var unnamed = order.Take(CodeNames.Unnamed(element)).ToList();
        text.Append($"- `{CodeNames.Of(element)}({string.Join(", ", unnamed.Select(CodeNames.Of))})` {element.Display}");
        if (!string.IsNullOrWhiteSpace(element.Description)) text.Append($": {OneLine(element.Description!).TrimEnd('.')}");
        // only a step with required settings may give more without their names (two texts could be either way round)
        if (element.Required.All(g => g.Length == 0)) order = unnamed;
        var others = order.Skip(unnamed.Count).ToList();
        if (others.Count > 0) text.Append(". Then: " + string.Join("; ", others.Select(Setting)));
        var named = element.Fields.Where(p => !order.Contains(p)).ToList();
        if (named.Count > 0) text.Append(". Named only: " + string.Join("; ", named.Select(Setting)));
        text.AppendLine();
    }

    private static string Setting(ParameterDefinition parameter)
    {
        var line = CodeNames.Of(parameter) + "=";
        if (parameter.Options.Count > 0) line += " " + string.Join(" | ", parameter.Options.Select(CodeNames.Of));
        if (parameter.Field != null) line += " | [Player_1, Side_1]";
        if (parameter.Picker is { } picker) line += picker switch { ParameterPickers.Color => " \"#c0392b\"", ParameterPickers.Icon => " \"skull\"",
            ParameterPickers.Effect => $" {string.Join(" | ", Effects.EffectCatalog.All.Where(e => e.OnValue).Select(e => e.Id))}",
            ParameterPickers.Animation => $" {string.Join(" | ", Effects.EffectCatalog.All.OrderBy(e => e.OnValue).Select(e => e.Id))}",
            ParameterPickers.Ends => $" {string.Join(" | ", Effects.EffectCatalog.Endings.Select(e => e.Id))}", _ => " \"thunder\"" };
        if (parameter.CodeWords.Count > 0) line += " a number | " + string.Join(" | ", parameter.CodeWords.Values);
        if (parameter.Default != null)
        {
            var option = parameter.Options.FirstOrDefault(o => o.Value.ToString() == parameter.Default);
            line += $" = {(option != null ? CodeNames.Of(option) : parameter.Default)}";
        }

        return line;
    }

    private static void Thing(StringBuilder text, string head, Type type, string[] own, params string[] left) =>
        text.AppendLine($"- {head}: {string.Join(", ", own.Concat(Properties(type, left)))}");

    private static IEnumerable<string> Properties(Type type, params string[] left) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite && p.GetCustomAttribute<JsonIgnoreAttribute>() is not { Condition: JsonIgnoreCondition.Always })
            .Select(p => JsonNamingPolicyName(p.Name))
            .Where(n => !left.Contains(n, StringComparer.OrdinalIgnoreCase) && n != "madeForYou") // the builder's own mark
            .Select(n => CodeNames.Safe(CodeNames.Snake(n)) + "=");

    private static string JsonNamingPolicyName(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    private static string OneLine(string text) => string.Join(" ", text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
}
