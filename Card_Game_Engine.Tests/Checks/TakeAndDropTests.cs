using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Tests.Simulation;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>
/// v0.51 (layer 3): the Checks page says when a player may pick cards up but put them nowhere, may put cards down
/// but pick none up, or may do nothing while others move cards; never on a game that plays right.
/// </summary>
public class TakeAndDropTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Two players, three cells; `entries` are the move permission lines (deny every move by default).</summary>
    private static global::CreateGame Game(string entries, bool denyByDefault = true) =>
        JsonSerializer.Deserialize<global::CreateGame>($$"""
            {
              "width": 3, "height": 1,
              "players": [{"id": 1, "role": "North"}, {"id": 2, "role": "South"}],
              "variables": [{"id": 1, "name": "Phase", "type": 0, "scope": 0}],
              "permissions": {"denyByDefault": {{(denyByDefault ? "true" : "false")}}, "entries": [{{entries}}]},
              "rules": []
            }
            """, Json)!;

    private static List<GameCheck> Said(global::CreateGame game) =>
        GameChecker.Check(game).Where(c => c.Message.Contains("but can't put them anywhere") || c.Message.Contains("but can't pick any up")
                                           || c.Message.Contains("can't move any card by hand")).ToList();

    [Fact]
    public void Taking_with_nowhere_to_drop_is_said_and_points_at_the_line()
    {
        var said = Assert.Single(Said(Game("""{"effect": 0, "direction": 0, "cells": [0]}""")),
            c => c.Message.StartsWith("North"));
        Assert.Equal(CheckSeverityEnum.Warning, said.Severity);
        Assert.Contains("can pick up cards from cell 0 (Move permission 1) but can't put them anywhere", said.Message);
        Assert.Equal("/permissions/entries/0", said.At);
    }

    // v0.54: in four of twelve AI games a player could lay a card face down on a pile everyone should see
    [Fact]
    public void A_drop_line_that_lets_players_choose_who_sees_the_card_is_said()
    {
        static List<GameCheck> Tips(global::CreateGame game) => GameChecker.Check(game).Where(c => c.Message.Contains("may choose who sees each card")).ToList();
        const string take = """{"effect": 0, "direction": 0, "cells": [0]}, """;
        var said = Assert.Single(Tips(Game(take + """{"effect": 0, "direction": 1, "cells": [1]}""")));
        Assert.Equal((CheckSeverityEnum.Tip, "/permissions/entries/1"), (said.Severity, said.At));
        Assert.Empty(Tips(Game(take + """{"effect": 0, "direction": 1, "cells": [1], "visibilities": [1]}""")));
        Assert.Empty(Tips(Game(take + """{"effect": 0, "direction": 1, "cells": [1]}""", denyByDefault: false))); // a free table
    }

    [Fact]
    public void Taking_and_dropping_is_fine()
    {
        Assert.Empty(Said(Game("""
            {"effect": 0, "direction": 0, "cells": [0]}, {"effect": 0, "direction": 1, "cells": [1]}
            """)));
        Assert.Empty(Said(Game("""{"effect": 0, "direction": 2, "cells": [0, 1]}""")));
    }

    [Fact]
    public void A_line_that_may_hold_counts_as_may()
    {
        // Only when, and cells worked out while playing: they can be true, so nothing is said
        Assert.Empty(Said(Game("""
            {"effect": 0, "direction": 0, "cells": [0]}, {"effect": 0, "direction": 1, "cells": [1], "when": "game.Phase > 0"}
            """)));
        Assert.Empty(Said(Game("""
            {"effect": 0, "direction": 0, "cells": [0]}, {"effect": 0, "direction": 1, "cells": ["cell(2)"]}
            """)));
        // ...and a deny with Only when may not hold: dropping stays possible
        Assert.Empty(Said(Game("""
            {"effect": 0, "direction": 2}, {"effect": 1, "direction": 1, "when": "game.Phase > 0"}
            """)));
    }

    [Fact]
    public void A_deny_that_always_holds_takes_dropping_away()
    {
        var said = Said(Game("""{"effect": 0, "direction": 2}, {"effect": 1, "direction": 1}"""));
        Assert.Equal(2, said.Count(c => c.Message.Contains("can't put them anywhere")));
    }

    [Fact]
    public void Dropping_with_nothing_to_take_is_a_tip()
    {
        var said = Said(Game("""{"effect": 0, "direction": 1, "cells": [1]}"""));
        Assert.All(said, c => Assert.Equal(CheckSeverityEnum.Tip, c.Severity));
        Assert.Contains(said, c => c.Message.StartsWith("North may put cards on cell 1 (Move permission 1) but can't pick any up"));
    }

    [Fact]
    public void A_player_left_out_while_others_move_is_said()
    {
        var said = Assert.Single(Said(Game("""{"effect": 0, "direction": 2, "playerIds": [1]}""")));
        Assert.StartsWith("South can't move any card by hand", said.Message);
        // Nobody moves by hand: the older warning says it, not this one
        Assert.Empty(Said(Game("""{"effect": 1, "direction": 2}""")));
    }

    [Theory]
    [MemberData(nameof(LibraryGamesTests.Games), MemberType = typeof(LibraryGamesTests))]
    public void No_library_game_is_told_so(string name)
    {
        var json = File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), name + ".json"));
        var game = JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;
        Assert.Empty(Said(game).Select(c => c.Message));
    }
}
