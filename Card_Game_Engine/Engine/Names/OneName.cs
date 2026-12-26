using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Names;

/// <summary>A thing whose name is one of the game's names (<see cref="OneName"/>).</summary>
/// <param name="Kind">One of <see cref="NameKinds"/> (a card's own Rank, Suit, Color and Name are variables).</param>
/// <param name="Of">A column's table, a choice's variable (null for the rest).</param>
/// <param name="At">Where it is in the game file, as a JSON pointer ("/variables/3", "/tables/0/columns/2", "/cardColumns/suit").</param>
/// <param name="Called">
/// The thing in plain words, for messages: "the player variable Score", "the card's own Rank", "the table Seats",
/// "the column Side of Seats", "the function best". The builder shows these as they are (its own rule,
/// shared/functions/names-rule.ts, uses the same words), so keep the two in step.
/// </param>
/// <param name="Scoped">
/// A card's (this.Side), a player's (me.Side) or a side's (Red.Side) variable. Such a variable may share its name
/// with a table column (row.Side, tables.Seats.Side): what comes before the dot says which.
/// </param>
/// <param name="ByOwner">
/// v0.49: read after a player or side, me.Side: a player or side variable, or a column of a table found by its key.
/// A variable and a column that are both read so would both be me.Side, which says neither: they may not share a name.
/// </param>
public sealed record NameHolder(string Kind, string Name, string? Of, string At, string Called, bool Scoped = false, bool ByOwner = false);

/// <summary>What <see cref="OneName.Free"/> answers: is the name free, and if not what has it.</summary>
/// <param name="TakenBy">What already has the name, in plain words (null: nothing).</param>
/// <param name="At">Where that thing is (a JSON pointer), for a "Go to".</param>
/// <param name="Note">Free, but worth saying: the name is also a choice's, a player's or a side's word (or the other way round).</param>
public sealed record NameFree(bool Free, string? TakenBy, string? At, string? Note);

/// <summary>
/// One name, one thing (v0.49, agreed with the PO): every name written after a dot is the name of exactly one thing
/// in the game, ignoring case, spaces and _ (v0.50: Lead_Suit and LeadSuit are one name). Those are the variables of every scope (the game's,
/// each player's, each side's, each card's), the cards' own Rank, Suit, Color and Name, tables, table columns and
/// functions. The PO chose this over a "which one did you mean" feature, because a name that means two things
/// confuses people and the AI alike.
///
/// Three allowances, because each is read against something that already says which one:
/// - a column may share its name with a column of another table (tables.Seats.Hand and tables.Sides.Hand say which);
/// - a column may share its name with a variable (PO, 2026-12-17: "a same name in different scope shouldn't be an
///   issue"): game.Phase, this.Side, me.Side and row.Side say which (v0.50: every name has what it belongs to
///   before its dot, so no name is ever written alone; a game variable may share one too since v0.50), except a
///   player or side variable and a column of a table found by a player or side: both are me.Side;
/// - a choice may repeat across Choice variables (None in two of them), and a choice, player or side word may be a
///   variable's name too: that is only worth a warning, since a word and a name after a dot are written differently.
///
/// The rule lives here once, for the checker, a rename or duplicate (<see cref="NameChanges"/>), the names a
/// missing name is offered as (<see cref="NameGuess"/>) and the builder's "is this name free" (api/names/free).
/// </summary>
public static class OneName
{
    private static readonly JsonSerializerOptions FileJson = new(JsonSerializerDefaults.Web);

    /// <summary>The kinds that share the one set of names.</summary>
    public static readonly IReadOnlySet<string> SharedKinds = new HashSet<string>
        { NameKinds.Variable, NameKinds.Function, NameKinds.Table, NameKinds.Column, NameKinds.Timer };

    /// <summary>A name as names are compared: lower case, without spaces and _ ("Point_Value" is "pointvalue").</summary>
    public static string Key(string? name) => Regex.Replace(name ?? "", @"[\s_]+", "").ToLowerInvariant();

    /// <summary>Whether two names are one name (ignoring case and spaces). Empty names are never the same.</summary>
    public static bool Same(string? a, string? b) => Key(a) is { Length: > 0 } key && key == Key(b);

    /// <summary>
    /// v0.50 (PO finding 30): a player's or a side's name as a formula may write it: _ for each space, any capitals
    /// (Player_1 is the player "Player 1"). Unlike <see cref="Same"/>, the words must be the same words.
    /// </summary>
    public static bool SameWords(string? a, string? b)
    {
        // Read for every player value while a game runs: the plain case without building any text
        if (a == null || b == null) return false;
        var x = a.AsSpan().Trim();
        var y = b.AsSpan().Trim();
        if (x.Length == 0) return false;
        if (x.Equals(y, StringComparison.OrdinalIgnoreCase)) return true;
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            var (c, d) = (x[i], y[j]);
            var (gapC, gapD) = (c == '_' || char.IsWhiteSpace(c), d == '_' || char.IsWhiteSpace(d));
            if (gapC && gapD)
            {
                while (i < x.Length && (x[i] == '_' || char.IsWhiteSpace(x[i]))) i++;
                while (j < y.Length && (y[j] == '_' || char.IsWhiteSpace(y[j]))) j++;
                continue;
            }
            if (gapC || gapD || char.ToLowerInvariant(c) != char.ToLowerInvariant(d)) return false;
            i++;
            j++;
        }
        return i == x.Length && j == y.Length;
    }

    /// <summary>A player's or a side's name as it is written in a formula: _ for its spaces (Player_1).</summary>
    public static string AsWritten(string? name) => Regex.Replace((name ?? "").Trim(), @"\s+", "_");

    // ------------------------------------------------------------------ what has a name

    /// <summary>Every thing whose name is one of the game's names, in the order a reader meets them.</summary>
    public static List<NameHolder> Holders(IReadOnlyList<VariableDefinition>? variables, IReadOnlyList<GameFunction>? functions,
        IReadOnlyList<GameTable>? tables, CardColumns cards, IReadOnlyList<Card_Game_Engine.Engine.Timers.TimerDefinition>? timers = null)
    {
        var holders = new List<NameHolder>();
        // The cards' own first: every game has them, so the game's thing is the one to rename. Only those switched on,
        // under the game's name for them; a card's Name is left to the older check that already names it
        foreach (var card in cards.All.Where(c => c.Id != CardBuiltIns.NameId))
            holders.Add(new(NameKinds.Variable, card.Name.Trim(), null, CardColumnAt(card), $"the card's own {card.Name.Trim()}", Scoped: true));
        foreach (var (variable, v) in (variables ?? Array.Empty<VariableDefinition>()).Select((x, i) => (x, i)))
            if (variable.Name.Trim().Length > 0)
                holders.Add(new(NameKinds.Variable, variable.Name.Trim(), null, $"/variables/{v}",
                    $"the {NameKinds.ScopeOf(variable.Scope)} variable {variable.Name.Trim()}", variable.Scope != VariableScopeEnum.Game,
                    variable.Scope is VariableScopeEnum.Player or VariableScopeEnum.Team));
        foreach (var (table, t) in (tables ?? Array.Empty<GameTable>()).Select((x, i) => (x, i)))
        {
            if (table.Name.Trim().Length > 0)
                holders.Add(new(NameKinds.Table, table.Name.Trim(), null, $"/tables/{t}", $"the table {table.Name.Trim()}"));
            foreach (var (column, c) in table.Columns.Select((x, i) => (x, i)).Where(x => x.x.Name.Trim().Length > 0))
                holders.Add(new(NameKinds.Column, column.Name.Trim(), table.Name.Trim(), $"/tables/{t}/columns/{c}",
                    $"the column {column.Name.Trim()} of {table.Name.Trim()}", ByOwner: table.KeyColumn != null));
        }

        foreach (var (function, f) in (functions ?? Array.Empty<GameFunction>()).Select((x, i) => (x, i)))
            if ((function.Name ?? "").Trim().Length > 0)
                holders.Add(new(NameKinds.Function, function.Name!.Trim(), null, $"/functions/{f}", $"the function {function.Name.Trim()}"));
        foreach (var (timer, t) in (timers ?? Array.Empty<Card_Game_Engine.Engine.Timers.TimerDefinition>()).Select((x, i) => (x, i))) // v0.60
            if ((timer.Name ?? "").Trim().Length > 0)
                holders.Add(new(NameKinds.Timer, timer.Name!.Trim(), null, $"/timers/{t}", $"the timer {timer.Name.Trim()}"));
        return holders;
    }

    /// <summary>The words a formula reads as themselves: every choice (the cards' own too), player and side.</summary>
    public static List<NameHolder> Words(IReadOnlyList<VariableDefinition>? variables, CardColumns cards, IReadOnlyList<Player>? players,
        IReadOnlyList<Team>? teams)
    {
        var words = new List<NameHolder>();
        foreach (var card in cards.All)
        foreach (var option in card.Options.Where(o => o.Name.Trim().Length > 0))
            words.Add(new(NameKinds.Choice, option.Name.Trim(), card.Name.Trim(), CardColumnAt(card), $"the choice {option.Name.Trim()} of {card.Name.Trim()}"));
        foreach (var (variable, v) in (variables ?? Array.Empty<VariableDefinition>()).Select((x, i) => (x, i)))
        {
            if (variable.Type != VariableTypeEnum.Enum) continue;
            foreach (var (option, o) in variable.Options.Select((x, i) => (x, i)).Where(x => x.x.Name.Trim().Length > 0))
                words.Add(new(NameKinds.Choice, option.Name.Trim(), variable.Name.Trim(), $"/variables/{v}/options/{o}",
                    $"the choice {option.Name.Trim()} of {variable.Name.Trim()}"));
        }

        foreach (var (player, p) in (players ?? Array.Empty<Player>()).Select((x, i) => (x, i)))
            if ((player.Role ?? "").Trim().Length > 0)
                words.Add(new(NameKinds.Player, player.Role!.Trim(), null, $"/players/{p}", $"the player {player.Role.Trim()}"));
        foreach (var (team, t) in (teams ?? Array.Empty<Team>()).Select((x, i) => (x, i)))
            if (!team.Solo && (team.Name ?? "").Trim().Length > 0)
                words.Add(new(NameKinds.Team, team.Name!.Trim(), null, $"/teams/{t}", $"the side {team.Name.Trim()}"));
        return words;
    }

    /// <summary>
    /// v0.49: the other names the engine reads a card's own value by (CardColumns.Find): its Name, and the standard
    /// Rank, Suit and Color when the game calls them something else. Not names a maker gives, so no name clashes with
    /// them.
    /// </summary>
    public static List<NameHolder> CardReadNames(CardColumns cards)
    {
        var names = new List<NameHolder>();
        foreach (var card in cards.All)
        {
            var standard = CardBuiltIns.All.First(b => b.Id == card.Id).Name;
            if (card.Id == CardBuiltIns.NameId)
                names.Add(new(NameKinds.Variable, card.Name.Trim(), null, CardColumnAt(card), $"the card's own {card.Name.Trim()}", Scoped: true));
            else if (!Same(standard, card.Name))
                names.Add(new(NameKinds.Variable, standard, null, CardColumnAt(card), $"the card's own {card.Name.Trim()} (also read as {standard})", Scoped: true));
        }
        return names;
    }

    public static List<NameHolder> CardReadNames(JsonObject game) => CardReadNames(new CardColumns(Read<CardColumnSettings>(game, "cardColumns")));
    public static List<NameHolder> CardReadNames(CreateGame game) => CardReadNames(new CardColumns(game.CardColumns));

    /// <summary>The game file's named things, read as leniently as the builder sends a half-written page.</summary>
    public static (List<NameHolder> Holders, List<NameHolder> Words) Of(JsonObject game)
    {
        var variables = Read<List<VariableDefinition>>(game, "variables");
        var cards = new CardColumns(Read<CardColumnSettings>(game, "cardColumns"));
        return (Holders(variables, Read<List<GameFunction>>(game, "functions"), Read<List<GameTable>>(game, "tables"), cards, Read<List<Card_Game_Engine.Engine.Timers.TimerDefinition>>(game, "timers")),
            Words(variables, cards, Read<List<Player>>(game, "players"), Read<List<Team>>(game, "teams")));
    }

    /// <summary>The game's things (the checker's objects).</summary>
    public static (List<NameHolder> Holders, List<NameHolder> Words) Of(CreateGame game)
    {
        var cards = new CardColumns(game.CardColumns);
        return (Holders(game.Variables, game.Functions, game.Tables, cards, game.Timers), Words(game.Variables, cards, game.Players, game.Teams));
    }

    // ------------------------------------------------------------------ the rule

    /// <summary>
    /// Whether two things may not share a name: any two of the shared kinds, except two columns of different
    /// tables (the table's name says which), and a column and a variable (what comes before the dot says which),
    /// unless both are read after a player or side.
    /// </summary>
    public static bool Clash(NameHolder a, NameHolder b) =>
        SharedKinds.Contains(a.Kind) && SharedKinds.Contains(b.Kind) && Same(a.Name, b.Name) &&
        !(a.Kind == NameKinds.Column && b.Kind == NameKinds.Column && !Same(a.Of, b.Of)) &&
        !(a.Kind == NameKinds.Column && b.Kind == NameKinds.Variable && !(a.ByOwner && b.ByOwner)) &&
        !(b.Kind == NameKinds.Column && a.Kind == NameKinds.Variable && !(a.ByOwner && b.ByOwner));

    /// <summary>Every pair of things that may not share their name: the one met first, and the one to rename.</summary>
    public static IEnumerable<(NameHolder First, NameHolder Second)> Clashes(IReadOnlyList<NameHolder> holders)
    {
        for (var i = 0; i < holders.Count; i++)
        {
            // Said once per thing: against the first thing that already had the name
            var first = holders.Take(i).FirstOrDefault(h => Clash(h, holders[i]));
            if (first != null) yield return (first, holders[i]);
        }
    }

    /// <summary>
    /// Whether a thing of this kind may have this name in the game, and if not what has it. A choice is free
    /// unless its own variable has it; a player or side unless another player or side has it.
    /// </summary>
    /// <param name="kind">One of <see cref="NameKinds"/> (null: told by <paramref name="exceptAt"/>).</param>
    /// <param name="of">A column's table, a choice's variable (null: told by <paramref name="exceptAt"/>).</param>
    /// <param name="exceptAt">
    /// Where the thing being named is or goes ("/variables/3"; a new one ends in "-": "/tables/2/columns/-"): that
    /// thing doesn't clash with itself, and a new column knows its table from it.
    /// </param>
    /// <param name="scope">A new variable's scope (an existing one's is read at <paramref name="exceptAt"/>): a card, player or side variable may have a column's name.</param>
    public static NameFree Free(JsonObject game, string name, string? kind, string? of = null, string? exceptAt = null,
        VariableScopeEnum? scope = null)
    {
        var (holders, words) = Of(game);
        // The place says what is named and whose it is when the caller doesn't: "/tables/2/columns/-" is a new
        // column of the third table (as the builder's nameTakenBy reads a place)
        var place = exceptAt ?? "";
        var column = Regex.Match(place, @"^/tables/(\d+)/columns/");
        kind ??= column.Success ? NameKinds.Column
            : Regex.IsMatch(place, @"^/variables/\d+/options/") ? NameKinds.Choice
            : place.StartsWith("/tables/", StringComparison.Ordinal) ? NameKinds.Table
            : place.StartsWith("/functions/", StringComparison.Ordinal) ? NameKinds.Function
            : place.StartsWith("/timers/", StringComparison.Ordinal) ? NameKinds.Timer
            : place.StartsWith("/players/", StringComparison.Ordinal) ? NameKinds.Player
            : place.StartsWith("/teams/", StringComparison.Ordinal) ? NameKinds.Team
            : NameKinds.Variable;
        if (column.Success && of == null)
            of = holders.FirstOrDefault(h => h.At == $"/tables/{column.Groups[1].Value}")?.Name;
        var choice = Regex.Match(place, @"^/variables/(\d+)/options/");
        if (choice.Success && of == null)
            of = holders.FirstOrDefault(h => h.At == $"/variables/{choice.Groups[1].Value}")?.Name;
        if (Key(name).Length == 0) return new(false, null, null, "A name can't be empty.");
        bool Other(NameHolder h) => string.IsNullOrEmpty(exceptAt) || h.At != exceptAt;

        if (SharedKinds.Contains(kind))
        {
            var itself = holders.FirstOrDefault(h => h.At == exceptAt);
            var scoped = scope is { } given ? given != VariableScopeEnum.Game : itself is { Kind: NameKinds.Variable, Scoped: true };
            // Read with an owner: a player or side variable, or a column of a table found by its key (its key
            // column is one of its columns, so any column of that table says it)
            var byOwner = kind == NameKinds.Variable
                ? scope is { } s ? s is VariableScopeEnum.Player or VariableScopeEnum.Team : itself?.ByOwner == true
                : kind == NameKinds.Column && column.Success &&
                  holders.Any(h => h.Kind == NameKinds.Column && h.ByOwner && h.At.StartsWith($"/tables/{column.Groups[1].Value}/columns/"));
            var me = new NameHolder(kind, name, of, exceptAt ?? "", "", kind == NameKinds.Variable && scoped, byOwner);
            if (holders.Where(Other).FirstOrDefault(h => Clash(h, me)) is { } taken) return new(false, taken.Called, taken.At, null);
            if (kind == NameKinds.Function && Expression.BuiltInFunctions.Contains(Key(name)))
                return new(false, $"the function {name.Trim().ToLowerInvariant()} every game has", null, null);
            // v0.50: one word of letters, digits and _, not a word formulas use
            if (Expression.NameProblem(name, kind == NameKinds.Column || (kind == NameKinds.Variable && scoped)) is { } problem)
                return new(false, null, null, problem);
            var word = words.FirstOrDefault(w => Same(w.Name, name));
            return new(true, null, null, word == null ? null : $"{name.Trim()} is also {word.Called}: written on its own the word means that, after a dot ({Example(kind, name)}) this.");
        }

        var same = words.Where(Other).FirstOrDefault(w => Same(w.Name, name) && kind switch
        {
            NameKinds.Choice => w.Kind == NameKinds.Choice && Same(w.Of, of),
            NameKinds.Player or NameKinds.Team => w.Kind is NameKinds.Player or NameKinds.Team,
            _ => false,
        });
        if (same != null) return new(false, same.Called, same.At, null);
        var holder = holders.FirstOrDefault(h => Same(h.Name, name));
        return new(true, null, null, holder == null ? null : $"{name.Trim()} is also {holder.Called}: written on its own the word means this, after a dot ({Example(holder.Kind, holder.Name)}) that.");
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>How a name is written after a dot, for messages: game.Phase, tables.Seats, a function as best().</summary>
    private static string Example(string kind, string name) => kind switch
    {
        NameKinds.Table => $"tables.{name.Trim()}",
        NameKinds.Function => $"{name.Trim()}()",
        NameKinds.Column => $"row.{name.Trim()}",
        _ => $"game.{name.Trim()}",
    };

    /// <summary>Where a card's own variable is set in the file (cardColumns.rank...; Name has no settings of its own).</summary>
    private static string CardColumnAt(VariableDefinition card) => card.Id switch
    {
        CardBuiltIns.RankId => "/cardColumns/rank",
        CardBuiltIns.SuitId => "/cardColumns/suit",
        CardBuiltIns.ColorId => "/cardColumns/color",
        _ => "/cardColumns",
    };

    private static T? Read<T>(JsonObject game, string key) where T : class
    {
        try
        {
            return game[key]?.Deserialize<T>(FileJson);
        }
        catch (JsonException)
        {
            return null; // a part half written: the checker says what is wrong with it
        }
    }
}
