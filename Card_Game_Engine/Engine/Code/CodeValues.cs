using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Code;

/// <summary>
/// v0.54: every value of a game file that names something (cells, players, sides, variables, buttons, tables) or
/// is a formula or a message, written as code, by where it is in the file (a JSON pointer). The places come from
/// <see cref="GameWalker"/>, the one list of them; the writer prints these and the file's own values elsewhere.
/// A formula is written as Python only when it reads back the same (else it is kept in formula("...")).
/// </summary>
internal sealed class CodeValues : GameWalker
{
    private readonly GameNames _names;

    /// <summary>The code for each place, by its JSON pointer.</summary>
    public Dictionary<string, string> Code { get; } = new(StringComparer.Ordinal);

    /// <summary>v0.63: the same for a list of players or sides with more than one part: each part's code.</summary>
    public Dictionary<string, List<string>> Lists { get; } = new(StringComparer.Ordinal);

    private readonly Lazy<List<Timers.TimerDefinition>> _timers;

    public CodeValues(JsonObject game, GameNames names) : base(game)
    {
        _names = names;
        _timers = new(() => game["timers"]?.Deserialize<List<Timers.TimerDefinition>>(CodeWriter.Web) ?? new());
    }

    private FormulaCode F => _names.Formulas;

    // ---------------------------------------------------------------- the kinds of value

    protected override void Number(JsonObject holder, string key)
    {
        if (CodeWriter.Int(holder[key]) is { } cell) Code[Pointer] = Cell(cell);
    }

    protected override void Numbers(JsonObject holder, string key)
    {
        if (holder[key] is not JsonArray list) return;
        Code[Pointer] = "[" + string.Join(", ", list.Select(item =>
            CodeWriter.Int(item) is { } cell ? Cell(cell)
            : CodeWriter.Text(item) is { } text ? CellPart(text) ?? CodeWriter.Fallback("formula", text)
            : CodeWriter.Literal(item))) + "]";
    }

    protected override void Cells(JsonObject holder, string key) => Places(holder, key, CellPart);

    protected override void Spots(JsonObject holder, string key) => Places(holder, key, part => !IsPerson(part) ? CellPart(part)
        : int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id) ? _names.Players.GetValueOrDefault(id) ?? part : F.Identifier(part));

    private void Places(JsonObject holder, string key, Func<string, string?> written)
    {
        if (CodeWriter.Int(holder[key]) is { } single)
        {
            Code[Pointer] = written(single.ToString(CultureInfo.InvariantCulture)) ?? Cell(single);
            return;
        }

        if (holder[key] is JsonArray)
        {
            Numbers(holder, key);
            return;
        }

        if (CodeWriter.Text(holder[key]) is not { } text) return;
        if (text.Trim().Length == 0)
        {
            Code[Pointer] = CodeWriter.Str(text);
            return;
        }

        var code = Parts(text).Select(p => written(p.Part.Trim())).ToList();
        Code[Pointer] = code.Any(w => w == null) ? CodeWriter.Fallback("formula", text)
            : code.Count == 1 ? code[0]!
            : "[" + string.Join(", ", code) + "]";
    }

    protected override void Formula(JsonObject holder, string key)
    {
        if (CodeWriter.Text(holder[key]) is { } text) Code[Pointer] = FormulaCode(text);
    }

    protected override void Message(JsonObject holder, string key)
    {
        if (CodeWriter.Text(holder[key]) is { } text) Code[Pointer] = MessageCode(text);
    }

    protected override void Picked(JsonObject holder, string key)
    {
        if (CodeWriter.Text(holder[key]) is not { } text) return;
        var value = Appearance.PickedValue.WithoutBraces(text);
        Code[Pointer] = value.Contains('{') ? MessageCode(value)
            // v0.59: a word of CGE's own is written bare, as the reader takes it (effect=attack); a name of the game's is a text
            : Effects.EffectCatalog.IsWord(Takes, value) ? value
            : Appearance.PickedValue.IsName(value) ? CodeWriter.Str(value)
            : FormulaCode(Appearance.PickedValue.Quoted(value));
    }

    protected override void VariableId(JsonObject holder, string key)
    {
        var id = CodeWriter.Int(holder[key]) ?? (int.TryParse(CodeWriter.Text(holder[key]), out var parsed) ? parsed : null);
        if (id is { } found && VariablesById.GetValueOrDefault(found) is { } variable) Code[Pointer] = CodeWriter.Owned(variable);
    }

    protected override void Timer(JsonObject holder, string key)
    {
        var named = CodeWriter.Text(holder[key]) ?? CodeWriter.Int(holder[key])?.ToString(CultureInfo.InvariantCulture);
        if (_timers.Value.FirstOrDefault(t => t.Is(named)) is { } timer) Code[Pointer] = CodeWriter.Owned(timer);
    }

    protected override void Players(JsonObject holder, string key) => People(holder, key, _names.Players);

    protected override void Teams(JsonObject holder, string key) => People(holder, key, _names.Teams);

    protected override void Choices(JsonObject holder, string key)
    {
        if (CodeWriter.Text(holder[key]) is not { } text || text.Trim().Length == 0) return;
        var parts = Parts(text).Select(p => Expression.LooksLikeFormula(p.Part.Trim()) ? FormulaCode(p.Part.Trim()) : CodeWriter.Str(p.Part.Trim())).ToList();
        Code[Pointer] = parts.Count == 1 ? parts[0] : "[" + string.Join(", ", parts) + "]";
    }

    protected override void Button(JsonObject holder, string key)
    {
        if (CodeWriter.Int(holder[key]) is { } id && _names.Buttons.TryGetValue(id, out var name)) Code[Pointer] = name;
    }

    protected override void Each(JsonObject holder, string key)
    {
        if (CodeWriter.Text(holder[key]) is { } table)
            Code[Pointer] = _names.Tables.TryGetValue(table.Trim(), out var name) ? name : CodeWriter.Str(table);
    }

    // ---------------------------------------------------------------- the pieces

    private string Cell(int number) => F.CellName(number) ?? $"cell({number.ToString(CultureInfo.InvariantCulture)})";

    /// <summary>A part of a cells setting written as a formula ("me.Hand"); null when it does not read back.</summary>
    private string? CellPart(string part)
    {
        if (int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) && part == n.ToString(CultureInfo.InvariantCulture))
            return Cell(n);
        return Python(part, isCell: true);
    }

    private void People(JsonObject holder, string key, Dictionary<int, string> ids)
    {
        string Part(string part) =>
            int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id) && ids.TryGetValue(id, out var name) ? name
            : F.Identifier(part) is { } person ? person // a name as it is ("North-South"), before it is read as a formula
            : Python(part) ?? CodeWriter.Fallback("formula", part);

        switch (holder[key])
        {
            case JsonArray list:
                Code[Pointer] = "[" + string.Join(", ", list.Select(item =>
                    CodeWriter.Int(item) is { } id ? ids.TryGetValue(id, out var name) ? name : id.ToString(CultureInfo.InvariantCulture)
                    : CodeWriter.Text(item) is { } text ? Part(text.Trim())
                    : CodeWriter.Literal(item))) + "]";
                break;
            case JsonValue value when CodeWriter.Int(value) is { } single:
                Code[Pointer] = ids.TryGetValue(single, out var one) ? one : single.ToString(CultureInfo.InvariantCulture);
                break;
            case JsonValue value when CodeWriter.Text(value) is { } text:
                if (text.Trim().Length == 0)
                {
                    Code[Pointer] = CodeWriter.Str(text);
                    break;
                }

                var parts = Parts(text).Select(p => Part(p.Part.Trim())).ToList();
                if (parts.Count > 1) Lists[Pointer] = parts;
                Code[Pointer] = parts.Count == 1 ? parts[0] : "[" + string.Join(", ", parts) + "]";
                break;
        }
    }

    /// <summary>v0.63: every part of this list is one of the game's teams, by id or by name (no formula).</summary>
    public bool NamesTeams(string? text) => text != null && Parts(text).All(p => Tables.TableCells.TeamOf(p.Part, TeamList) != null);

    /// <summary>A formula place: Python when it reads back the same, a plain text in quotes, or formula("...").</summary>
    public string FormulaCode(string text)
    {
        if (text.Trim().Length == 0) return CodeWriter.Str(text);
        if (Python(text) is { } python) return python;
        return Expression.LooksLikeFormula(text) ? CodeWriter.Fallback("formula", text) : CodeWriter.Str(text);
    }

    /// <summary>A message: an f-string whose { } hold Python, a plain text, or message("...") when a part does not read back.</summary>
    public string MessageCode(string text)
    {
        if (!text.Contains('{')) return CodeWriter.Str(text);
        var result = new StringBuilder("f\"");
        var last = 0;
        foreach (Match match in Regex.Matches(text, @"\{([^{}]*)\}"))
        {
            result.Append(CodeWriter.Escape(text[last..match.Index], inFString: true));
            var part = match.Groups[1].Value;
            if (Python(part) is not { } python || python.Contains('\\')) return CodeWriter.Fallback("message", text);
            var quoted = CodeWriter.SingleQuoted(python);
            if (quoted.Contains('"')) return CodeWriter.Fallback("message", text); // "it's" keeps its double quotes, which would end the f-string
            result.Append('{').Append(quoted).Append('}');
            last = match.Index + match.Length;
        }

        var rest = text[last..];
        if (rest.Contains('{') || rest.Contains('}') || text[..last].Count(c => c == '{') != text[..last].Count(c => c == '}'))
            return CodeWriter.Fallback("message", text);
        result.Append(CodeWriter.Escape(rest, inFString: true)).Append('"');
        return result.ToString();
    }

    /// <summary>The formula as Python, or null when it is not one or would not read back the same.</summary>
    public string? Python(string text, bool isCell = false)
    {
        try
        {
            var python = Expression.ToPython(text, F, isCell);
            if (python.Contains('\n')) return null; // (a line break inside a text in quotes: no text of Python's goes over two lines)
            var back = Expression.FromPython(python, F, isCell);
            return Same(back) == Same(text) ? python : null;
        }
        catch (ExpressionException)
        {
            return null;
        }
        catch (CodeException)
        {
            return null;
        }
    }

    /// <summary>Two formulas that differ only in spaces, quotes around a name and the spelling of = are the same.</summary>
    public static string Same(string formula) =>
        Regex.Replace(formula, @"[\s""']", "").Replace("==", "=").Replace("!=", "<>");
}
