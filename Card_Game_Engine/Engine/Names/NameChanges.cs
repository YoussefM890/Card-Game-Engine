using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Names;

/// <summary>What a rename or a duplicate gave. With <see cref="Problems"/> the game is not changed (<see cref="Game"/> is null).</summary>
/// <param name="Unsure">Places left as they were that a person should look at (a word that is also another thing's name).</param>
/// <param name="Changed">How many places now say the new name (the thing itself not counted).</param>
public sealed record NameChangeResult(JsonObject? Game, List<string> Problems, List<string> Unsure, int Changed);

/// <summary>
/// Renaming and duplicating a game's named things (v0.48), for the builder's buttons and the AI's commands alike
/// (AI = builder parity). A rename gives the thing its new name and rewrites every formula that names it, by the
/// formula's words (<see cref="Expression.NamesIn"/>); settings that keep a thing by its id need nothing.
/// Works on the JSON itself, so nothing else a game file holds changes.
/// </summary>
public static class NameChanges
{
    private static readonly char[] NotInNames = { '[', ']', ':', '"', '{', '}' };

    /// <param name="kind">One of <see cref="NameKinds"/> (not cell: a cell is moved, not renamed).</param>
    /// <param name="of">A column's table, a choice's variable.</param>
    public static NameChangeResult Rename(JsonObject file, string kind, string from, string to, string? of = null)
    {
        from = from.Trim();
        to = to.Trim();
        if (Refused(file, kind, from, to, of, out var problem)) return new(null, new() { problem }, new(), 0);
        if (string.Equals(from, to, StringComparison.Ordinal)) return new((JsonObject)file.DeepClone(), new(), new(), 0);

        var variants = file["variants"] as JsonArray;
        var game = (JsonObject)file.DeepClone();
        game.Remove("variants");
        if (variants is { Count: > 0 }) Variants.VariantMerge.EnsureIds(game);
        // The ways to play are laid over the game as it was: RenameOne changes `game` itself, and a variant's
        // "was" prints are of the game before the rename (v0.49 review)
        var original = (JsonObject)game.DeepClone();
        var renamed = RenameOne(game, kind, from, to, of);
        if (variants is not { Count: > 0 }) return renamed;

        // Every way to play follows: laid over the game as it was, renamed the same way, and written again as
        // what it changes from the renamed game
        var unsure = renamed.Unsure.ToList();
        var kept = new JsonArray();
        foreach (var variant in variants.OfType<JsonObject>())
        {
            var copy = (JsonObject)variant.DeepClone();
            kept.Add(copy);
            var before = Variants.VariantMerge.Apply(original, variant["changes"] as JsonObject ?? new JsonObject());
            if (before.Game == null) continue; // it could not be laid over the game before either: the checker says so
            var followed = RenameOne(before.Game, kind, from, to, of);
            if (followed.Game == null) continue;
            var name = $"Variant \"{(variant["name"] ?? variant["id"])?.ToString()}\"";
            unsure.AddRange(followed.Unsure.Except(renamed.Unsure).Select(u => $"{name}: {u}"));
            copy["changes"] = Variants.VariantMerge.Diff(renamed.Game!, followed.Game, before.Places).Changes;
        }

        renamed.Game!["variants"] = kept;
        return renamed with { Unsure = unsure.Distinct().ToList() };
    }

    private static NameChangeResult RenameOne(JsonObject game, string kind, string from, string to, string? of)
    {
        var renamer = new Renamer(game, kind, from, to, of);
        renamer.Walk();
        renamer.RenameItself();
        return new(game, new(), renamer.Unsure.Distinct().ToList(), renamer.Changed);
    }

    /// <summary>
    /// A copy of a variable or a function, named <paramref name="to"/>, right after the original and used nowhere
    /// yet. A variable copy gets the next free id.
    /// </summary>
    public static NameChangeResult Duplicate(JsonObject file, string kind, string from, string to)
    {
        from = from.Trim();
        to = to.Trim();
        var list = kind switch
        {
            NameKinds.Variable => "variables",
            NameKinds.Function => "functions",
            NameKinds.Timer => "timers",
            _ => null,
        };
        if (list == null) return new(null, new() { $"Only variables, functions and timers can be duplicated here (rules and buttons have their own Duplicate)." }, new(), 0);
        if (Refused(file, kind, null, to, null, out var problem)) return new(null, new() { problem }, new(), 0);

        var game = (JsonObject)file.DeepClone();
        var items = game[list] as JsonArray ?? new JsonArray();
        var index = items.Select((item, i) => (item, i))
            .FirstOrDefault(x => string.Equals((x.item?["name"] as JsonValue)?.ToString().Trim(), from, StringComparison.OrdinalIgnoreCase)).item is { } found
            ? items.IndexOf(found)
            : -1;
        if (index < 0) return new(null, new() { $"There is no {kind} named \"{from}\"." }, new(), 0);

        var copy = (JsonObject)items[index]!.DeepClone();
        copy["name"] = to;
        // v0.49: a copy is the person's own making, never "made for you" (nor are its choices)
        copy.Remove("madeForYou");
        foreach (var option in (copy["options"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()) option.Remove("madeForYou");
        var ids = items.OfType<JsonObject>().Select(i => i["id"] is JsonValue v && v.TryGetValue<int>(out var n) ? n : (int?)null).OfType<int>().ToList();
        if (copy.ContainsKey("id") || kind is NameKinds.Variable or NameKinds.Timer) copy["id"] = ids.Count == 0 ? 1 : ids.Max() + 1;
        items.Insert(index + 1, copy);
        return new(game, new(), new(), 0);
    }

    /// <summary>Why a thing can't be given that name (none: false).</summary>
    private static bool Refused(JsonObject game, string kind, string? from, string to, string? of, out string problem)
    {
        problem = "";
        if (to.Length == 0) problem = "A name can't be empty.";
        else if (to.IndexOfAny(NotInNames) >= 0) problem = $"A name can't hold [ ] : \" {{ or }}: \"{to}\".";
        // v0.50: what formulas read after a dot is one word of letters, digits and _
        else if (OneName.SharedKinds.Contains(kind) && Expression.NameProblem(to, kind == NameKinds.Column ||
                     (kind == NameKinds.Variable && OneName.Of(game).Holders.Any(h => h.Kind == kind && from != null && OneName.Same(h.Name, from) && h.Scoped))) is { } bad)
            problem = bad;
        else if (kind == NameKinds.Function && Expression.BuiltInFunctions.Contains(to, StringComparer.OrdinalIgnoreCase))
            problem = $"{to}() is one of the functions every game has: pick another name.";
        else if (kind is NameKinds.Cell or NameKinds.Button or not (NameKinds.Variable or NameKinds.Function or NameKinds.Table or
                     NameKinds.Column or NameKinds.Choice or NameKinds.Player or NameKinds.Team or NameKinds.Timer))
            problem = kind == NameKinds.Button ? "A button is named in its own settings; rules keep it by its id." : $"A {kind} can't be renamed here.";
        if (problem.Length > 0) return true;

        var things = NameUses.Of(game);
        bool Same(NamedThing t, string name) => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) &&
                                                (t.Of == null || of == null || string.Equals(t.Of, of, StringComparison.OrdinalIgnoreCase));
        if (from != null && !things.Any(t => t.Kind == kind && Same(t, from)))
            problem = $"There is no {kind} named \"{from}\"{(of != null ? $" in \"{of}\"" : "")}.";
        else if ((from == null || !string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) && things.Any(t => t.Kind == kind && Same(t, to)))
            problem = $"There is already a {kind} named \"{to}\"{(of != null ? $" in \"{of}\"" : "")}.";
        else if (kind == NameKinds.Choice && from != null && !string.Equals(from, to, StringComparison.OrdinalIgnoreCase) && VoteWrites(game, from, of) is { } vote)
            problem = $"A vote puts its result into {vote} as the choice \"{from}\", so this choice must keep its name.";
        else if (OneName.SharedKinds.Contains(kind))
        {
            // v0.49, one name one thing: no other kind may have it either (the thing being renamed itself aside)
            bool Itself(NameHolder h) => from != null && h.Kind == kind && OneName.Same(h.Name, from) &&
                                         (kind != NameKinds.Column || of == null || OneName.Same(h.Of, of));
            var holders = OneName.Of(game).Holders;
            // A variable renamed keeps its scope: a card, player or side variable may share a column's name
            var itself = from != null ? holders.FirstOrDefault(Itself) : null;
            var named = new NameHolder(kind, to, of, "", "", itself is { Kind: NameKinds.Variable, Scoped: true }, itself?.ByOwner == true);
            if (holders.Where(h => !Itself(h)).FirstOrDefault(h => OneName.Clash(h, named)) is { } taken)
                problem = $"\"{to}\" is already the name of {taken.Called}: a name means one thing in the whole game. Pick another name.";
        }

        return problem.Length > 0;
    }

    /// <summary>
    /// v0.60: the variable a vote writes its result into with this choice (Passed, Declined, Tie: found by their names), or null.
    /// A vote on own choices keeps what won by its id: there only Tie is found by its name.
    /// </summary>
    private static string? VoteWrites(JsonObject game, string choice, string? of)
    {
        if (!Enum.GetNames<VoteResultEnum>().Contains(choice, StringComparer.OrdinalIgnoreCase)) return null;
        var tie = string.Equals(choice, nameof(VoteResultEnum.Tie), StringComparison.OrdinalIgnoreCase);
        var into = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Look(JsonNode? node)
        {
            if (node is JsonArray list) foreach (var item in list) Look(item);
            if (node is not JsonObject part) return;
            if (part["parameters"] is JsonArray settings && part["id"]?.ToString() == ((int)ActionEnum.CallVote).ToString())
            {
                string? Of(ActionParameterEnum what) =>
                    settings.OfType<JsonObject>().FirstOrDefault(s => s["id"]?.ToString() == ((int)what).ToString())?["value"]?.ToString().Trim();
                if (tie || Actions.VoteAction.OnOf(Of(ActionParameterEnum.VoteOn)) is null or VoteOnEnum.YesOrNo) into.Add(Of(ActionParameterEnum.Variable) ?? "");
            }

            foreach (var (_, inner) in part) Look(inner);
        }

        Look(game["rules"]);
        return (game["variables"] as JsonArray)?.OfType<JsonObject>()
            .Where(v => into.Contains(v["id"]?.ToString() ?? "") || into.Contains(v["name"]?.ToString().Trim() ?? ""))
            .Select(v => v["name"]?.ToString().Trim())
            .FirstOrDefault(name => of == null || string.Equals(name, of.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Rewrites every place that names one thing.</summary>
    private sealed class Renamer : GameWalker
    {
        private readonly string _kind, _from, _to;
        private readonly string? _of;
        private readonly IReadOnlyList<string> _multiWord;

        // Words that are also another thing's name (a choice of another variable, a player): left, and said
        private readonly bool _wordIsShared;

        // A column written without its table: only when no other table has a column of that name
        private readonly bool _columnIsOnlyOne;

        public List<string> Unsure { get; } = new();
        public int Changed { get; private set; }

        public Renamer(JsonObject game, string kind, string from, string to, string? of) : base(game)
        {
            (_kind, _from, _to, _of) = (kind, from, to, of);
            _multiWord = FormulaNames;
            var words = VariableList.Where(v => v.Type == VariableTypeEnum.Enum)
                .SelectMany(v => v.Options.Select(o => (Kind: NameKinds.Choice, Of: v.Name.Trim(), Name: o.Name.Trim())))
                .Concat(PlayerList.Select(p => (Kind: NameKinds.Player, Of: "", Name: (p.Role ?? "").Trim())))
                .Concat(TeamList.Select(t => (Kind: NameKinds.Team, Of: "", Name: (t.Name ?? "").Trim())))
                .Concat(CardWords().Select(w => (Kind: "card", Of: "", Name: w)))
                .Where(w => string.Equals(w.Name, from, StringComparison.OrdinalIgnoreCase))
                .ToList();
            _wordIsShared = words.Count > 1;
            // A choice or name that is also another thing's: the game may copy one into the other by name
            // (Set Variable Lead to cell(14).top.Suit), and after the rename they no longer match
            var others = words.Where(w => !(w.Kind == kind && (of == null || string.Equals(w.Of, of, StringComparison.OrdinalIgnoreCase))))
                .Select(w => w.Kind switch
                {
                    NameKinds.Choice => $"a choice of {w.Of}",
                    NameKinds.Player => "a player's name",
                    NameKinds.Team => "a side's name",
                    _ => "a card's own value",
                }).Distinct().ToList();
            if (others.Count > 0)
                Unsure.Add($"\"{from}\" is also {string.Join(" and ", others)}: where the game compares or copies one with the " +
                           "other by name, they no longer match; rename that one the same way, or keep the old name");
            // A rule may set the variable to a number a formula gives (a bid of 3 is the choice "3"): no name is written there
            else if (kind == NameKinds.Choice && int.TryParse(from.Trim(), out _))
                Unsure.Add($"\"{from}\" is also a number: where a formula gives that number, the choice is no longer found; keep the old name then");
            _columnIsOnlyOne = TableList.Count(t => t.Column(from) != null) == 1;
        }

        /// <summary>The choices of the cards' own columns (Hearts, King...), the game's own or the usual ones.</summary>
        private IEnumerable<string> CardWords() =>
            CardColumnList.All.SelectMany(d => d.Options.Select(o => o.Name.Trim())).Distinct(StringComparer.OrdinalIgnoreCase);

        private bool Is(string name) => string.Equals(name.Trim(), _from, StringComparison.OrdinalIgnoreCase);

        /// <summary>A card, player or side variable of that name (a game variable is only ever game.X).</summary>
        private bool IsVariable(string name) => VariableList.Any(v => v.Scope != VariableScopeEnum.Game &&
                                                                      string.Equals(v.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// How the new name is written where a word stood on its own: as it is inside quotes the formula has, else
        /// as it is when it can stand alone, else in quotes. A multi-word name written without quotes is read as
        /// Text too (the reader quotes it itself), so only a real quote before it counts (v0.49 review: renaming
        /// "Round over" to "Round-over" gave Round-over, a subtraction).
        /// </summary>
        private string AsWord(string text, NameAt at) =>
            at.Kind == NameKindEnum.Text && at.Start > 0 && text[at.Start - 1] == '"' || Expression.IsPlainName(_to) ? _to : $"\"{_to}\"";

        private string InFormula(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            List<NameAt> names;
            try
            {
                names = Expression.NamesIn(text, _multiWord, Locals);
            }
            catch (ExpressionException)
            {
                if (text.Contains(_from, StringComparison.OrdinalIgnoreCase))
                    Unsure.Add($"{Where}: \"{text}\" is not a formula the engine can read, so it was left as it was");
                return text;
            }

            var edits = new List<(int Start, int End, string Text)>();
            foreach (var name in names)
            {
                switch (_kind)
                {
                    // (row.Side and tables.Seats.Side are a column's, whatever variable shares the name)
                    // A game variable is only ever game.X: .First after a list is the list's own word, not it
                    case NameKinds.Variable when (name.Kind == NameKindEnum.Reference || name is { Kind: NameKindEnum.Member, Column: null } && IsVariable(name.Name))
                                                 && Is(name.Name):
                        edits.Add((name.Start, name.End, _to));
                        break;
                    // v0.60: game.Clock, or me.Clock for one each player has
                    case NameKinds.Timer when (name.Kind == NameKindEnum.Reference || name is { Kind: NameKindEnum.Member, Column: null }) && Is(name.Name):
                        edits.Add((name.Start, name.End, _to));
                        break;
                    case NameKinds.Function when name.Kind == NameKindEnum.Call && Is(name.Name):
                        edits.Add((name.Start, name.End, _to));
                        break;
                    case NameKinds.Table when name.Kind == NameKindEnum.Table && Is(name.Name):
                        edits.Add((name.Start, name.End, _to));
                        break;
                    // tables.Seats.Hand says the table; row.Hand, me.Hand, a player's name: which table's it is
                    // shows only while playing
                    case NameKinds.Column when name is { Kind: NameKindEnum.Member, Column: { } table } && table != "row" && Is(name.Name):
                        if (_of == null || string.Equals(table.Trim(), _of.Trim(), StringComparison.OrdinalIgnoreCase)) edits.Add((name.Start, name.End, _to));
                        break;
                    // row.X in a part for each row of a table: that table's column, if it has one (v0.50)
                    case NameKinds.Column when name is { Kind: NameKindEnum.Member, Column: "row" } && Is(name.Name) && RowTableOf(name.Name) is { } rowTable:
                        if (_of == null || string.Equals(rowTable.Name.Trim(), _of.Trim(), StringComparison.OrdinalIgnoreCase)) edits.Add((name.Start, name.End, _to));
                        break;
                    case NameKinds.Column when name.Kind == NameKindEnum.Member && Is(name.Name) && (name.Column == "row" || !IsVariable(name.Name)):
                        if (_columnIsOnlyOne) edits.Add((name.Start, name.End, _to));
                        else Unsure.Add($"{Where}: .{name.Name} may be another table's column, so it was left as it was");
                        break;
                    case NameKinds.Choice or NameKinds.Player or NameKinds.Team
                        when name.Kind is NameKindEnum.Word or NameKindEnum.Text && Is(name.Name) && !IsOfTheList(name):
                        var ours = Ours(name.About);
                        if (ours == false) break;
                        if (ours == null && _wordIsShared)
                            Unsure.Add($"{Where}: \"{name.Name}\" is also the name of something else, so it was left as it was");
                        else
                            edits.Add((name.Start, name.End, AsWord(text, name)));
                        break;
                }
            }

            Changed += edits.Count;
            return edits.Count == 0 ? text : Expression.ReplaceAt(text, edits);
        }

        /// <summary>
        /// Whether a word compared with a named value is the thing renamed: a choice of that variable, a player a
        /// Player variable holds. False: another thing's word (a card's suit, another variable's choice). Null:
        /// compared with nothing that tells.
        /// </summary>
        private bool? Ours(string? about)
        {
            if (about == null) return null;
            var variable = VariableList.FirstOrDefault(v => string.Equals(v.Name.Trim(), about.Trim(), StringComparison.OrdinalIgnoreCase));
            var card = CardColumnList.All.Any(c => string.Equals(c.Name.Trim(), about.Trim(), StringComparison.OrdinalIgnoreCase));
            if (variable == null) return card ? false : null;
            return _kind switch
            {
                NameKinds.Choice => variable.Type == VariableTypeEnum.Enum && string.Equals(variable.Name.Trim(), _of, StringComparison.OrdinalIgnoreCase),
                NameKinds.Player => variable.Type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList,
                _ => false,
            };
        }

        /// <summary>A value that is not a formula: the whole of it is the name.</summary>
        private string Plain(string text)
        {
            if (!Is(text)) return text;
            var mine = _kind switch
            {
                NameKinds.Choice => ValueOf == null ? !_wordIsShared : ValueOf.Type == VariableTypeEnum.Enum && string.Equals(ValueOf.Name.Trim(), _of, StringComparison.OrdinalIgnoreCase),
                NameKinds.Player => ValueOf == null ? !_wordIsShared : ValueOf.Type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList,
                NameKinds.Team => ValueOf == null && !_wordIsShared,
                _ => false,
            };
            if (!mine) return text;
            Changed++;
            return text.Replace(text.Trim(), _to);
        }

        private void Rewrite(JsonObject holder, string key, Func<string, string> change)
        {
            if (Text(holder[key]) is not { } text) return;
            var changed = change(text);
            if (!string.Equals(changed, text, StringComparison.Ordinal)) holder[key] = changed;
        }

        protected override void Formula(JsonObject holder, string key) =>
            Rewrite(holder, key, text => Expression.LooksLikeFormula(text) && !IsChoice(text) ? InFormula(text) : Plain(text));

        protected override void Cells(JsonObject holder, string key) =>
            Rewrite(holder, key, text => MapParts(text, part => int.TryParse(part, out _) ? part : InFormula(part)));

        protected override void Numbers(JsonObject holder, string key)
        {
            if (holder[key] is not JsonArray list) return;
            for (var i = 0; i < list.Count; i++)
                if (Text(list[i]) is { } text)
                {
                    var changed = MapParts(text, part => int.TryParse(part, out _) ? part : InFormula(part));
                    if (changed != text) list[i] = changed;
                }
        }

        protected override void Message(JsonObject holder, string key) => Rewrite(holder, key, text => MapMessage(text, InFormula));

        /// <summary>v0.53: a Variable column's cell names the variable renamed: it takes the new name.</summary>
        protected override void VariableName(JsonObject holder, string key)
        {
            if (_kind != NameKinds.Variable || Text(holder[key]) is not { } name || !Is(name.Trim().Trim('"'))) return;
            holder[key] = _to;
            Changed++;
        }

        protected override void Players(JsonObject holder, string key) => People(holder, key, NameKinds.Player);

        protected override void Teams(JsonObject holder, string key) => People(holder, key, NameKinds.Team);

        protected override void Choices(JsonObject holder, string key) =>
            Rewrite(holder, key, text => MapParts(text, part => Expression.LooksLikeFormula(part) && !IsChoice(part) ? InFormula(part) : Plain(part)));

        /// <summary>The whole text is a choice of the variable it is a value of, as the engine reads it first: "Half-way" is no
        /// subtraction there, and renaming the choice "Half" leaves it alone.</summary>
        private bool IsChoice(string text) =>
            ValueOf is { Type: VariableTypeEnum.Enum } variable &&
            variable.Options.Any(o => string.Equals(o.Name.Trim(), text.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>The same for a player or a side: the side "North-South" is not North minus South.</summary>
        private bool IsSomebody(string text) =>
            TeamList.Select(t => t.Name).Concat(PlayerList.Select(p => p.Role))
                .Any(name => string.Equals((name ?? "").Trim(), text.Trim(), StringComparison.OrdinalIgnoreCase));

        protected override void Spots(JsonObject holder, string key) => People(holder, key, NameKinds.Player);

        private void People(JsonObject holder, string key, string kind)
        {
            string Part(string part)
            {
                if (int.TryParse(part, out _)) return part;
                if (Is(part))
                {
                    if (_kind != kind && !(TeamsToo && _kind == NameKinds.Team)) return part;
                    Changed++;
                    return _to;
                }

                return Expression.LooksLikeFormula(part) && !IsSomebody(part) ? InFormula(part) : part;
            }

            if (holder[key] is JsonArray list)
            {
                for (var i = 0; i < list.Count; i++)
                    if (Text(list[i]) is { } text)
                    {
                        var changed = MapParts(text, Part);
                        if (changed != text) list[i] = changed;
                    }
            }
            else
            {
                Rewrite(holder, key, text => MapParts(text, Part));
            }
        }

        /// <summary>v0.60: a step written with the timer's name instead of its id.</summary>
        protected override void Timer(JsonObject holder, string key)
        {
            if (_kind != NameKinds.Timer || Text(holder[key]) is not { } name || !Is(name)) return;
            holder[key] = _to;
            Changed++;
        }

        protected override void Each(JsonObject holder, string key)
        {
            if (_kind != NameKinds.Table || Text(holder[key]) is not { } table || !Is(table)) return;
            holder[key] = _to;
            Changed++;
        }

        /// <summary>The thing itself takes its new name (and a column's rows keep their values under it).</summary>
        public void RenameItself()
        {
            static bool Named(JsonNode? item, string name, string key = "name") =>
                string.Equals((item?[key] as JsonValue)?.ToString().Trim(), name, StringComparison.OrdinalIgnoreCase);

            switch (_kind)
            {
                case NameKinds.Variable:
                    foreach (var variable in Objects(Game["variables"]).Where(v => Named(v, _from))) variable["name"] = _to;
                    break;
                case NameKinds.Timer:
                    foreach (var timer in Objects(Game["timers"]).Where(t => Named(t, _from))) timer["name"] = _to;
                    break;
                case NameKinds.Function:
                    foreach (var function in Objects(Game["functions"]).Where(f => Named(f, _from))) function["name"] = _to;
                    break;
                case NameKinds.Table:
                    foreach (var table in Objects(Game["tables"]).Where(t => Named(t, _from))) table["name"] = _to;
                    break;
                case NameKinds.Column:
                    foreach (var table in Objects(Game["tables"]).Where(t => Named(t, _of ?? "")))
                    {
                        foreach (var column in Objects(table["columns"]).Where(c => Named(c, _from))) column["name"] = _to;
                        if (Named(table, _from, "key")) table["key"] = _to;
                        foreach (var row in Objects(table["rows"]))
                        {
                            var old = row.Select(p => p.Key).FirstOrDefault(k => string.Equals(k.Trim(), _from, StringComparison.OrdinalIgnoreCase));
                            if (old == null) continue;
                            // Rebuilt so the column keeps its place among the row's values
                            var values = row.ToList();
                            row.Clear();
                            foreach (var (k, v) in values) row[k == old ? _to : k] = v;
                        }
                    }

                    break;
                case NameKinds.Choice:
                    foreach (var variable in Objects(Game["variables"]).Where(v => Named(v, _of ?? "")))
                    foreach (var option in Objects(variable["options"]).Where(o => Named(o, _from)))
                        option["name"] = _to;
                    break;
                case NameKinds.Player:
                    foreach (var player in Objects(Game["players"]).Where(p => Named(p, _from, "role"))) player["role"] = _to;
                    break;
                case NameKinds.Team:
                    foreach (var team in Objects(Game["teams"]).Where(t => Named(t, _from))) team["name"] = _to;
                    break;
            }
        }
    }
}
