namespace Card_Game_Engine.Tests.Bots;

/// <summary>
/// v0.61: three in a row on 9 squares (cells 0 to 8), the smallest game where nothing is hidden and luck decides nothing. The
/// marks lie open beside the board, X and O in turn: whoever's turn it is puts the first of them on an empty square.
/// </summary>
public static class ThreeInARowGame
{
    /// <summary>Where the marks wait: a line of empty cells away from the board, so no way over the squares comes to them.</summary>
    private const int Marks = 13;

    /// <summary>The marks like the last one in a line with it, on both of its sides.</summary>
    private static string Line(string there, string back) =>
        $"game.Spot.path({there}, {back}, while c => c.count > 0 and c.top.suit = game.Spot.top.suit).count >= 2";

    public static readonly string Json = $$$"""
        {
          "width": 3, "height": 5, "startingPosition": {{{Marks}}}, "modules": ["variables", "permissions"],
          "permissions": {"denyByDefault": true, "entries": []},
          "grid": {"{{{Marks}}}": {"label": "Marks", "visibility": 2, "layout": "cascade"}},
          "players": [{"id": -1, "role": "First"}, {"id": -2, "role": "Second"}],
          "startingDeck": [{{{string.Join(", ", Enumerable.Range(0, 9).Select(i => i % 2 == 0 ? """{"value": 1, "suit": 1, "name": "X"}""" : """{"value": 1, "suit": 2, "name": "O"}"""))}}}],
          "variables": [{"id": 1, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"}, {"id": 2, "name": "Spot", "type": 6, "scope": 0}],
          "manualTriggers": [{"id": -1, "name": "Mark", "visibleTo": [-1, -2], "availableWhen": "game.Turn = me", "startsWith": 1,
                              "picks": [{"variable": 2, "from": [0, 1, 2, 3, 4, 5, 6, 7, 8], "which": "here.count = 0"}]}],
          "rules": [{"description": "A mark on the square, then the other one's turn", "triggers": [{"id": -1, "parameters": []}], "actions": [
            {"id": 2, "parameters": [{"id": 1, "value": "{{{Marks}}}"}, {"id": 2, "value": "game.Spot"}]},
            {"rule": {"description": "Three in a row", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "{{{Line("left", "right")}}} or {{{Line("up", "down")}}} or {{{Line("up_left", "down_right")}}} or {{{Line("up_right", "down_left")}}}"}]}],
                      "actions": [{"id": 12, "parameters": [{"id": 45, "value": "me"}]}]}},
            {"rule": {"description": "The board is full", "otherwise": true, "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "cards({{{Marks}}}) = 0"}]}],
                      "actions": [{"id": 12, "parameters": [{"id": 47, "value": "draw"}]}]}},
            {"rule": {"description": "The other one goes on", "otherwise": true, "triggers": [],
                      "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "me.next"}]}]}}]}]
        }
        """;
}
