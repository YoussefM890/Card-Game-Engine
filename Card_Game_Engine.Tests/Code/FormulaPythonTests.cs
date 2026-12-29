using System.Text.Json;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Code;

/// <summary>
/// v0.54 (Create with AI writes code): a formula as a Python expression and back. The game file keeps the
/// builder's formula language; code shows the same formula the way Python writes it.
/// </summary>
public class FormulaPythonTests
{
    private static readonly Dictionary<int, string> Cells = new() { [14] = "P1_Deck", [10] = "P1_Won", [11] = "P1_Battle", [0] = "P2_Deck", [5] = "up" };
    private static readonly Dictionary<string, string> People = new() { ["Seat 1"] = "Seat_1", ["South"] = "South" };

    private static readonly FormulaCode Game = new()
    {
        Names = new[] { "Last Joker", "Seat 1" },
        HoldsACell = name => name == "Spot",
        CellName = n => Cells.GetValueOrDefault(n),
        CellNumber = name => Cells.FirstOrDefault(c => c.Value == name) is { Value: not null } c ? c.Key : null,
        Identifier = name => People.GetValueOrDefault(name),
        NameOf = id => People.FirstOrDefault(p => p.Value == id).Key,
        Quoted = name => name is "Draw" or "Dealing",
    };

    [Theory]
    [InlineData("game.Cards_up = Yes", "game.Cards_up == Yes")]
    [InlineData("game.Round <> 3 and not me.Out", "game.Round != 3 and not me.Out")]
    [InlineData("cards(14, 10) > 0", "cards(P1_Deck, P1_Won) > 0")]
    [InlineData("cell(11).top.Strength > cell(1).top.Strength", "P1_Battle.top.Strength > cell(1).top.Strength")]
    [InlineData("list(cell(14), cell(10))", "list(cell(P1_Deck), cell(P1_Won))")]
    [InlineData("here = 14 or game.Spot = 10", "here == P1_Deck or game.Spot == P1_Won")]
    [InlineData("me.Hand = 14", "me.Hand == 14")] // a number variable holding a cell: nothing says it is one
    [InlineData("total(c => c.Points, 14)", "total(lambda c: c.Points, P1_Deck)")]
    [InlineData("cards.where(c => c.rank <> Joker).count", "cards.where(lambda c: c.rank != Joker).count")]
    [InlineData("if(card.rank = Ace, 14, card.rank)", "(14 if card.rank == Ace else card.rank)")]
    [InlineData("from(game.Table_Joker)", "from_(game.Table_Joker)")]
    [InlineData("game.Phase = Last Joker", "game.Phase == \"Last Joker\"")]
    [InlineData("game.Phase = Draw", "game.Phase == \"Draw\"")]
    [InlineData("Seat 1.Score + South.Score", "Seat_1.Score + South.Score")]
    [InlineData("game.Turn = Seat 1", "game.Turn == Seat_1")]
    [InlineData("14 * (not South.Out)", "14 * (not South.Out)")]
    [InlineData("-1 + max(game.Target, -game.Turn_Points)", "-1 + max(game.Target, -game.Turn_Points)")]
    [InlineData("tables.Seats.find(Player = me).Hand", "tables.Seats.find(Player == me).Hand")]
    [InlineData("cell(14).path(up, left, until c => c.count > 0).any(c => c.top.Rank = Ace)", // v0.61
        "P1_Deck.path(up, left, until=lambda c: c.count > 0).any(lambda c: c.top.Rank == Ace)")]
    [InlineData("game.Spot.down(while c => c.count = 0) = 10", "game.Spot.down(while_=lambda c: c.count == 0) == P1_Won")]
    [InlineData("game.Spot.up(2).right = 14", "game.Spot.up(2).right == P1_Deck")]
    [InlineData("game.Spot.path(up, edge).has(cell(5))", "game.Spot.path(up, edge).has(cell(up))")] // a cell called up hides no direction
    [InlineData("game.Spot.up(until c => c = 14)", "game.Spot.up(until=lambda c: c == P1_Deck)")]
    public void A_formula_is_written_as_Python_and_read_back(string formula, string python)
    {
        Assert.Equal(python, Expression.ToPython(formula, Game));
        Assert.Equal(Same(formula), Same(Expression.FromPython(python, Game)));
    }

    [Theory]
    [InlineData("True and not False", "Yes and not No")]
    [InlineData("game.Spot.path(up, until lambda c: c.count > 0)", "game.Spot.path(up, until c => c.count > 0)")] // v0.61
    [InlineData("game.Spot.down(while c => c.count == 0)", "game.Spot.down(while c => c.count = 0)")]
    [InlineData("game.Spot.go(Up)", "game.Spot.go(up)")]
    [InlineData("len(cards) >= 3", "cards.count >= 3")]
    [InlineData("len(me.Hand.cards) == 0", "me.Hand.cards.count = 0")]
    [InlineData("this.Rank in [Jack, Queen, King]", "(this.Rank = Jack or this.Rank = Queen or this.Rank = King)")]
    [InlineData("this.Suit not in [Hearts]", "not (this.Suit = Hearts)")]
    [InlineData("card in game.Meld", "game.Meld.has(card)")]
    [InlineData("1 <= this.Rank <= 10", "(1 <= this.Rank and this.Rank <= 10)")]
    [InlineData("10 if this.Rank > 10 else this.Rank", "if(this.Rank > 10, 10, this.Rank)")]
    [InlineData("any(c.Rank == Ace for c in cards)", "cards.any(c => c.Rank = Ace)")]
    [InlineData("all(c.Suit == Hearts for c in P1_Deck.cards)", "cell(14).cards.all(c => c.Suit = Hearts)")]
    [InlineData("sum(c.Points for c in cards if c.Rank != Joker)", "cards.where(c => c.Rank <> Joker).map(c => c.Points).sum")]
    [InlineData("max(c.Rank for c in cards)", "cards.max(c => c.Rank)")]
    [InlineData("[c for c in cards if c.Rank == Ace]", "cards.where(c => c.Rank = Ace)")]
    [InlineData("len([c for c in cards if c.Rank == Ace])", "cards.where(c => c.Rank = Ace).count")]
    [InlineData("game.Round % 2 == 0", "mod(game.Round, 2) = 0")]
    [InlineData("cards[0].Rank", "cards.at(0).Rank")]
    [InlineData("[P1_Deck, P1_Won]", "list(cell(14), cell(10))")]
    [InlineData("cards(P1_Deck) + cards(cell(10))", "cards(14) + cards(cell(10))")]
    [InlineData("game.Phase = 'Draw'", "game.Phase = Draw")] // a choice in quotes is written bare, as the builder writes it
    [InlineData("game.Note == 'Hello'", "game.Note = \"Hello\"")] // any other text keeps its quotes
    [InlineData("max(1, 2)", "max(1, 2)")]
    [InlineData("cards.where(c => c.Rank == Ace)", "cards.where(c => c.Rank = Ace)")]
    public void Python_habits_become_the_formula_language(string python, string formula) =>
        Assert.Equal(formula, Expression.FromPython(python, Game));

    [Theory]
    [InlineData("x is None", "no \"is\"")]
    [InlineData("None", "no None")]
    [InlineData("a // b", "no //")]
    [InlineData("a ** 2", "no **")]
    [InlineData("cards[1:]", "no slices")]
    [InlineData("f\"{a}\"", "f-string")]
    [InlineData("lambda c: c.Rank", "lambda only goes inside")]
    [InlineData("[c for c in a for d in b]", "one \"for\" at a time")]
    [InlineData("a if b", "needs its else")]
    [InlineData("a + ", "ends too early")]
    [InlineData("{1: 2}", "not something a formula can say")]
    public void What_the_language_has_no_equal_for_is_refused_with_what_to_write(string python, string says)
    {
        var problem = Assert.Throws<CodeException>(() => Expression.FromPython(python, Game));
        Assert.Contains(says, problem.Message);
    }

    [Fact]
    public void A_whole_cell_setting_is_the_cells_number()
    {
        Assert.Equal("P1_Deck", Expression.ToPython("14", Game, isCell: true));
        Assert.Equal("14", Expression.FromPython("P1_Deck", Game, isCell: true));
        Assert.Equal("14", Expression.ToPython("14", Game)); // a count stays a number
    }

    // ---------------------------------------------------------------- every game the repository holds

    public static IEnumerable<object[]> GameFiles() =>
        new[] { "library", "sample-games" }.SelectMany(folder => Directory.GetFiles(Path.Combine(Assets(), folder), "*.json"))
            .Where(file => Path.GetFileName(file) != "index.json")
            .Select(file => new object[] { Path.GetFileName(Path.GetDirectoryName(file))! + "/" + Path.GetFileName(file) });

    [Theory]
    [MemberData(nameof(GameFiles))]
    public void Every_formula_of_a_game_comes_back_the_same(string file)
    {
        using var game = JsonDocument.Parse(File.ReadAllText(Path.Combine(Assets(), file)));
        var code = CodeOf(game.RootElement);
        var texts = new List<string>();
        Collect(game.RootElement, texts);

        var (read, wrong) = (0, new List<string>());
        foreach (var text in texts.Distinct())
        {
            string python;
            try
            {
                python = Expression.ToPython(text, code);
            }
            catch (ExpressionException)
            {
                continue; // not a formula (a description, a message, an old bracket formula): code keeps it as it is
            }

            read++;
            try
            {
                var back = Expression.FromPython(python, code);
                if (Same(back) != Same(text)) wrong.Add($"{Short(text)}\n   python: {Short(python)}\n   back:   {Short(back)}");
            }
            catch (CodeException e)
            {
                wrong.Add($"{Short(text)}\n   python: {Short(python)}\n   refused: {e.Message[..Math.Min(e.Message.Length, 200)]}");
            }
        }

        Assert.True(read > 0, "no formula was read");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {read} formulas changed:\n" + string.Join("\n", wrong.Take(8)));
    }

    [Fact]
    public void The_Library_round_trip_reads_its_formulas()
    {
        var (read, kept) = (0, 0);
        foreach (var file in GameFiles().Select(f => (string)f[0]).Where(f => f.StartsWith("library/")))
        {
            using var game = JsonDocument.Parse(File.ReadAllText(Path.Combine(Assets(), file)));
            var code = CodeOf(game.RootElement);
            var texts = new List<string>();
            Collect(game.RootElement, texts);
            foreach (var text in texts.Distinct().Where(t => Regex.IsMatch(t, @"[=<>(]") && !t.Contains('{') && !t.Contains("assets/")))
            {
                try
                {
                    Expression.ToPython(text, code);
                    read++;
                }
                catch (ExpressionException)
                {
                    kept++;
                }
            }
        }

        Assert.True(read >= MinimumRead, $"read {read} formulas with an operator or a call, kept {kept} as they are");
    }

    private const int MinimumRead = 500; // 533 on 2026-12-20; 96 texts with a bracket or an operator are not formulas or are old bracket formulas

    private static string Short(string text) => text.Length <= 160 ? text : text[..160] + "...";

    /// <summary>Two formulas that differ only in spaces, quotes around a name and the spelling of = are the same.</summary>
    private static string Same(string formula) =>
        Regex.Replace(formula, @"[\s""']", "").Replace("==", "=").Replace("!=", "<>");

    private static void Collect(JsonElement element, List<string> texts)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                // (the game's look holds names of looks: the card back felt-gold is no "felt minus Gold")
                foreach (var property in element.EnumerateObject().Where(p => p.Name != "appearance")) Collect(property.Value, texts);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray()) Collect(item, texts);
                break;
            case JsonValueKind.String when element.GetString() is { Length: > 0 } text:
                texts.Add(text);
                break;
        }
    }

    /// <summary>What the converters need of a game, read from its file: names, cells by label, choices.</summary>
    private static FormulaCode CodeOf(JsonElement game)
    {
        IEnumerable<JsonElement> List(string name) =>
            game.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : Enumerable.Empty<JsonElement>();

        string? Text(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        var people = List("players").Select(p => Text(p, "role")).Concat(List("teams").Select(t => Text(t, "name")))
            .Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).Distinct().ToList();
        var variables = List("variables").ToList();
        var choices = variables.Where(v => v.TryGetProperty("options", out var o) && o.ValueKind == JsonValueKind.Array)
            .SelectMany(v => v.GetProperty("options").EnumerateArray()).Select(o => Text(o, "name")).Where(n => n != null).Select(n => n!.Trim()).ToList();
        var holds = variables.Where(v => v.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.Number && t.GetInt32() == 6)
            .Select(v => Text(v, "name")!).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var cells = new Dictionary<int, string>();
        if (game.TryGetProperty("grid", out var grid) && grid.ValueKind == JsonValueKind.Object)
            foreach (var cell in grid.EnumerateObject())
                if (int.TryParse(cell.Name, out var number))
                    cells[number] = $"cell_{number}";
        var numbers = cells.ToDictionary(c => c.Value, c => c.Key);
        var identifiers = people.ToDictionary(p => p, p => Regex.Replace(p, @"\W+", "_"), StringComparer.OrdinalIgnoreCase);
        var names = identifiers.GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.First().Key);

        return new FormulaCode
        {
            Names = people.Concat(choices).Where(n => n.Contains(' ')).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(n => n.Length).ToList(),
            HoldsACell = holds.Contains,
            CellName = n => cells.GetValueOrDefault(n),
            CellNumber = name => numbers.TryGetValue(name, out var n) ? n : null,
            Identifier = name => identifiers.GetValueOrDefault(name.Trim()),
            NameOf = id => names.GetValueOrDefault(id),
            Quoted = name => choices.Contains(name, StringComparer.OrdinalIgnoreCase) && !identifiers.ContainsKey(name),
        };
    }

    private static string Assets([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets");
    }
}
