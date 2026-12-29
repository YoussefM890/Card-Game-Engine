using System.Text.Json;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// A game's own functions (v0.47), checked without playing: names, input and answer types, the formula and its
/// types, and whether each function answers for a few sample values (a function that calls itself without ever
/// stopping is found here, not in the middle of a game).
/// </summary>
public static partial class GameChecker
{
    private static readonly Regex OneWord = new(@"^[A-Za-z_][A-Za-z0-9_]*$");
    private static readonly string[] ReservedWords = { "me", "here", "this", "and", "or", "not", "true", "false", "yes", "no", "all" };
    private static readonly JsonSerializerOptions FunctionJson = new() { PropertyNameCaseInsensitive = true };

    private static void CheckFunctions(Context c, List<GameCheck> checks)
    {
        var functions = c.Game.Functions ?? new();
        if (functions.Count == 0) return;
        void Error(string text) => checks.Add(new(CheckSeverityEnum.Error, text));

        var taken = TakenNames(c.Game, c.Columns);

        var sound = new List<GameFunction>();
        foreach (var function in functions)
        {
            var name = (function.Name ?? "").Trim();
            var title = $"Function {function.Signature()}";
            var before = checks.Count;
            if (!OneWord.IsMatch(name))
            {
                Error($"A function is named \"{name}\": a function's name is one word of letters and digits, e.g. isSet.");
                continue;
            }

            if (name.Equals("random", StringComparison.OrdinalIgnoreCase)) // v0.61: a game from before may have one, and it goes on as it did
                checks.Add(new(CheckSeverityEnum.Warning, $"{title}: every game has a function random(from, to) now, a number by chance. This game's own is the one " +
                                                          "that counts here. Give it another name to have both."));
            else if (Expression.BuiltInFunctions.Contains(name.ToLowerInvariant()))
                Error($"{title}: every game already has a function named {name.ToLowerInvariant()}(). Give this one another name.");
            if (functions.Count(f => string.Equals((f.Name ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase)) > 1)
                Error($"Two functions are named {name}. Give each function a name of its own.");
            if (string.IsNullOrWhiteSpace(function.Formula))
            {
                Error($"{title} has no formula, so it has no answer.");
                continue;
            }

            // Inputs and names: one word each, every one different, none that already means something
            var locals = function.Inputs.Select(i => (Name: (i.Name ?? "").Trim(), What: "input"))
                .Concat((function.With ?? new()).Select(w => (Name: (w.Name ?? "").Trim(), What: "name"))).ToList();
            foreach (var (local, what) in locals)
                if (LocalNameProblem(local, what, taken) is { } problem)
                    checks.Add(new(problem.Warning ? CheckSeverityEnum.Warning : CheckSeverityEnum.Error, $"{title}: {problem.Text}"));

            foreach (var twice in locals.GroupBy(l => l.Name.ToLowerInvariant()).Where(g => g.Key.Length > 0 && g.Count() > 1))
                Error($"{title}: \"{twice.First().Name}\" names more than one of its inputs and parts. Give each its own name.");
            if (checks.Skip(before).Any(x => !(x.Severity == CheckSeverityEnum.Warning && name.Equals("random", StringComparison.OrdinalIgnoreCase)))) continue;
            before = checks.Count;

            // Types, and the formulas as any formula is checked (unknown variables, tables read without a row)
            // Each with the formula it is in (v0.50: the missing-name error keeps its "Go to")
            var fnAt = $"/functions/{functions.IndexOf(function)}";
            foreach (var (problem, piece) in Expression.FunctionProblemsAt(function, c.Schema, c.FormulaNames))
                checks.Add(new(CheckSeverityEnum.Error, problem,
                    piece is { } p ? p < 0 ? $"{fnAt}/formula" : $"{fnAt}/with/{p}/formula" : null));
            if (checks.Count == before)
            {
                // Each formula with where it is in the file (v0.49: the missing-name error gets "Go to")
                var at = $"/functions/{functions.IndexOf(function)}";
                var formulas = (function.With ?? new()).Select((w, i) => (w.Formula, At: $"{at}/with/{i}/formula"))
                    .Append((function.Formula, At: $"{at}/formula"));
                foreach (var (formula, place) in formulas)
                foreach (var variable in Expression.Check(formula, c.FormulaNames, c.Schema.FunctionNames, locals.Select(l => l.Name)))
                    if (!c.VariableNames.Contains(variable.ToLowerInvariant()) && !c.ColumnNames.Contains(variable.ToLowerInvariant()) && !IsTimer(c.Game, variable))
                        checks.Add(new(CheckSeverityEnum.Error, $"{title}: formula \"{formula}\" uses game.{variable}, which is not a variable of the game." +
                                                                Names.CloseNames.DidYouMean(variable, (c.Game.Variables ?? new())
                                                                    .Where(v => v.Scope == VariableScopeEnum.Game).Select(v => v.Name.Trim())), place));
            }
            if (checks.Count == before) sound.Add(function);
        }

        if (sound.Count == functions.Count) TrySamples(c, sound, checks);
    }

    /// <summary>Names that mean something else in a formula: a choice, a player, a team (lower case).</summary>
    public static HashSet<string> TakenNames(CreateGame game, CardColumns columns) =>
        (game.Variables ?? new()).Concat(columns.All).SelectMany(v => v.Options.Select(o => o.Name))
        .Concat((game.Players ?? new()).Select(p => p.Role))
        .Concat((game.Teams ?? new()).Select(t => t.Name))
        .Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim().ToLowerInvariant()).ToHashSet();

    /// <summary>
    /// What is wrong with the name of a function's input or part worked out first, on its own ("what": input or
    /// name): not one word, a word every formula already has, or (a warning) a choice, player or team of the game.
    /// Two of them with one name is said by the caller, which sees them all.
    /// </summary>
    public static (string Text, bool Warning)? LocalNameProblem(string local, string what, ISet<string> taken)
    {
        local = local.Trim();
        if (!OneWord.IsMatch(local))
            return ($"the {what} \"{local}\" must be one word of letters and digits, e.g. cards.", false);
        if (ReservedWords.Contains(local.ToLowerInvariant()))
            return ($"the {what} \"{local}\" already means something in every formula. Give it another name.", false);
        if (taken.Contains(local.ToLowerInvariant()))
            return ($"the {what} \"{local}\" is also a choice, a player or a team of this game; inside the function the word means the {what}. Another name is safer.", true);
        return null;
    }

    /// <summary>
    /// Asks every function with a few sample values, on the game as it is before it starts. A function that
    /// calls itself without stopping, or that can't answer at all, is said here.
    /// </summary>
    private static void TrySamples(Context c, List<GameFunction> functions, List<GameCheck> checks)
    {
        Room room;
        try
        {
            room = new Room("check");
            room.LoadGame(JsonSerializer.Deserialize<CreateGame>(JsonSerializer.Serialize(c.Game), FunctionJson)!);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or JsonException or NullReferenceException)
        {
            return; // a game that can't be set up says so elsewhere
        }

        var context = new ExpressionContext(room, GameSnapshot.LiveOf(room), room.Players.FirstOrDefault()?.Id).Drawing();
        foreach (var function in functions)
        {
            var loaded = room.Functions.Find(function.Name);
            if (loaded == null) continue;
            var types = loaded.Inputs.Select(i => FormulaType.Parse(i.Type) ?? FormulaType.Unknown).ToList();
            var said = new HashSet<string>();
            for (var round = 0; round < 3; round++)
            {
                var inputs = types.Select(t => Samples(t, room)).Select(s => s[Math.Min(round, s.Count - 1)]).ToList();
                try
                {
                    Expression.Ask(loaded, inputs, context);
                }
                catch (NothingYetException)
                {
                    // reads something no rule has set yet: fine before the game starts
                }
                catch (ChanceException)
                {
                    // chance between two sample values (random(1, n) with n = 0): the game gives it others
                }
                catch (ExpressionException e)
                {
                    var with = string.Join(", ", loaded.Inputs.Select((input, i) => $"{input.Name.Trim()} = {Shown(inputs[i])}"));
                    var runaway = e.Message.Contains("called itself") || e.Message.Contains("too much work");
                    if (said.Add(e.Message))
                        checks.Add(new(CheckSeverityEnum.Warning,
                            $"Function {loaded.Signature()} {(runaway ? "does not stop" : "can't answer")} for the sample values tried" +
                            $"{(with.Length > 0 ? $" ({with})" : "")}: {e.Message}"));
                }
            }
        }
    }

    /// <summary>A few values of a type, the emptiest first: nothing, one, several.</summary>
    private static List<ExprValue> Samples(FormulaType type, Room room)
    {
        var cards = room.Grid.SelectMany(g => g.Cards).ToList();
        var filled = room.Grid.FindIndex(g => g.Cards.Count > 0);
        switch (type.Kind)
        {
            case FormulaKind.Number:
                return new() { ExprValue.Of(0), ExprValue.Of(1), ExprValue.Of(7) };
            case FormulaKind.YesNo:
                return new() { ExprValue.Of(false), ExprValue.Of(true) };
            case FormulaKind.Text:
                return new() { ExprValue.OfText(""), ExprValue.OfText("a") };
            case FormulaKind.Choice:
            {
                var def = type.Of == null ? null
                    : room.Variables.FirstOrDefault(v => v.Type == VariableTypeEnum.Enum && string.Equals(v.Name.Trim(), type.Of, StringComparison.OrdinalIgnoreCase))
                      ?? room.Columns.Find(type.Of);
                if (def == null || def.Options.Count == 0) return new() { ExprValue.OfText("") };
                return new[] { def.Options[0], def.Options[def.Options.Count / 2], def.Options[^1] }
                    .Select(o => ExprValue.OfVariable(def, o.Id.ToString())).ToList();
            }
            case FormulaKind.Player:
                return room.Players.Count == 0
                    ? new() { ExprValue.Nothing(type) }
                    : new[] { room.Players[0], room.Players[^1] }.Select(p => ExprValue.OfPlayer(p.Id)).ToList();
            case FormulaKind.Team:
                return room.Teams.Count == 0
                    ? new() { ExprValue.Nothing(type) }
                    : new[] { room.Teams[0], room.Teams[^1] }.Select(t => ExprValue.OfTeam(t.Name)).ToList();
            case FormulaKind.Cell:
                return room.Grid.Count == 0
                    ? new() { ExprValue.Nothing(type) }
                    : new() { ExprValue.OfCell(0), ExprValue.OfCell(Math.Max(0, filled)), ExprValue.OfCell(room.Grid.Count - 1) };
            case FormulaKind.Card:
                return cards.Count == 0
                    ? new() { ExprValue.OfCard(null) }
                    : new() { ExprValue.OfCard(cards[0]), ExprValue.OfCard(cards[cards.Count / 2]), ExprValue.OfCard(cards[^1]) };
            case FormulaKind.List:
            {
                var item = type.Item ?? FormulaType.Unknown;
                var some = item.Kind == FormulaKind.Card
                    ? cards.Take(5).Select(ExprValue.OfCard).ToList()
                    : item.Kind == FormulaKind.Number
                        ? Enumerable.Range(1, 5).Select(n => ExprValue.Of(n)).ToList()
                        : Samples(item, room);
                return new()
                {
                    ExprValue.OfList(Array.Empty<ExprValue>(), item),
                    ExprValue.OfList(some.Take(1).ToList(), item),
                    ExprValue.OfList(some, item),
                };
            }
            default:
                return new() { ExprValue.OfText("") };
        }
    }

    private static string Shown(ExprValue value) =>
        value.Kind == ValueKind.List
            ? value.Items!.Count == 0 ? "an empty list" : $"a list of {value.Items.Count} ({string.Join(", ", value.Items.Take(3).Select(Shown))}{(value.Items.Count > 3 ? ", ..." : "")})"
            : value.Kind == ValueKind.Card ? value.Card?.Name ?? "no card"
            : value.IsPlayer ? "a player"
            : value.Described();
}
