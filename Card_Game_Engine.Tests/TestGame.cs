using System.Text.Json;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests;

/// <summary>
/// A room loaded from game JSON (the same shape Save &amp; play sends), with helpers to place cards, set variables
/// and evaluate formulas the way rules do.
/// </summary>
public class TestGame
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public Room Room { get; } = new("test");

    /// <param name="wall">v0.60: a clock moved by hand, for games with timers.</param>
    public TestGame(string gameJson, Func<DateTime>? wall = null)
    {
        if (wall != null) Room.UseClock(wall);
        var game = JsonSerializer.Deserialize<global::CreateGame>(gameJson, Json)!;
        var problems = Room.LoadGame(game);
        Assert.Empty(problems);
    }

    /// <summary>Moves the starting deck's card with this name onto a cell (cards start in the starting cell).</summary>
    public void Place(string cardName, int cell)
    {
        var from = Room.Grid.First(c => c.Cards.Any(card => card.Name == cardName));
        var card = from.Cards.First(c => c.Name == cardName);
        from.Cards.Remove(card);
        Room.Grid[cell].Cards.Insert(0, card);
    }

    public ExprValue Eval(string formula, int? me = null) =>
        Expression.Evaluate(formula, new ExpressionContext(Room, GameSnapshot.LiveOf(Room), me));

    public VariableDefinition Var(string name) => Room.Variables.First(v => v.Name == name);

    /// <summary>Sets a game variable from a value or formula, like the Set Variable action.</summary>
    public void Set(string variable, string valueOrFormula)
    {
        var def = Var(variable);
        var context = new ExpressionContext(Room, GameSnapshot.LiveOf(Room));
        Room.VariableValues.Set(def.Id, VariableStore.GameOwner, Expression.ValueFor(def, valueOrFormula, context));
    }

    /// <summary>A game variable as players read it ("Spades", "Yes", "Seat 1").</summary>
    public string Shown(string variable)
    {
        var def = Var(variable);
        return VariableValues.Display(def, Room.VariableValues.Get(def.Id, VariableStore.GameOwner) ?? "",
            Room.Players);
    }
}
