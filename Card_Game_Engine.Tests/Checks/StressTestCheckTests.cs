using System.Text.Json;
using Card_Game_Engine.Engine.Checks;

namespace Card_Game_Engine.Tests.Checks;

/// <summary>The checks for the mistakes in Opus's Crown &amp; Sabotage (v0.30).</summary>
public class StressTestCheckTests
{
    private static List<GameCheck> Check(string json) => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    private const string Board = """
        "width": 3, "height": 3,
        "players": [{"id": -1, "role": "Seat 1", "perspective": 1}, {"id": -2, "role": "Seat 2", "perspective": 2}],
        "grid": {
          "1": {"id": 1, "visibility": 4, "visibleTo": [-2], "label": "Seat 2 hand"},
          "4": {"id": 4, "visibility": 2, "label": "Table"},
          "7": {"id": 7, "visibility": 4, "visibleTo": [-1], "label": "Seat 1 hand"}
        },
        """;

    [Fact]
    public void Taking_from_another_players_hand_is_flagged()
    {
        var checks = Check("{" + Board + """
            "modules": ["permissions"],
            "permissions": {"denyByDefault": true, "entries": [
              {"effect": 0, "playerIds": [-1], "cells": [7, 1], "direction": 0}]},
            "rules": []}
            """);
        Assert.Contains(checks, c => c.Message.Contains("lets Seat 1 take cards from cell 1"));
    }

    [Fact]
    public void A_permission_open_to_everyone_on_hands_is_flagged()
    {
        var checks = Check("{" + Board + """
            "modules": ["permissions"],
            "permissions": {"denyByDefault": true, "entries": [{"effect": 0, "cells": [1, 7], "direction": 0}]},
            "rules": []}
            """);
        Assert.Contains(checks, c => c.Message.Contains("lets every player take cards"));
    }

    [Fact]
    public void A_question_a_player_answers_sets_its_flag()
    {
        var checks = Check("{" + Board + """
            "modules": ["variables"],
            "variables": [{"id": 1, "name": "Swapped", "type": 1, "scope": 1, "initialValue": "false"}],
            "rules": [{"triggers": [{"id": 0, "parameters": []}], "rules": [],
                       "actions": [{"id": 15, "parameters": [{"id": 12, "value": "1"}, {"id": 16, "value": "every"}, {"id": 27, "value": "Swap?"}]}]}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("is never set"));
    }

    [Fact]
    public void A_flag_nothing_sets_gets_a_tip_and_a_stacked_hand_a_warning()
    {
        var checks = Check("{" + Board + """
            "modules": ["permissions", "variables"],
            "variables": [{"id": 1, "name": "Swapped", "type": 1, "scope": 1, "initialValue": "false"}],
            "permissions": {"denyByDefault": true, "entries": [{"effect": 0, "playerIds": [-1], "cells": [7], "direction": 0}]},
            "rules": [{"triggers": [{"id": 0, "parameters": []}],
                       "actions": [{"id": 2, "parameters": [{"id": 1, "value": "4"}, {"id": 2, "value": "7"}, {"id": 0, "value": "9"}]},
                                   {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "false"}]}],
                       "rules": []}]}
            """);
        Assert.Contains(checks, c => c.Message.Contains("\"Swapped\" is never set"));
        Assert.Contains(checks, c => c.Message.Contains("Several cards are dealt into cell 7") &&
                                     c.Severity == CheckSeverityEnum.Warning);
    }

    [Fact]
    public void Own_cells_on_the_wrong_side_get_a_tip()
    {
        var checks = Check("""
            {"width": 3, "height": 3,
             "players": [{"id": -1, "role": "Seat 1", "perspective": 1}],
             "grid": {"1": {"id": 1, "visibility": 4, "visibleTo": [-1], "label": "Seat 1 hand"}},
             "rules": []}
            """);
        Assert.Contains(checks, c => c.Message.Contains("Seat 1 sits at the bottom"));
    }

    [Fact]
    public void Putting_cards_on_another_players_hand_gets_a_tip()
    {
        var checks = Check("{" + Board + """
            "modules": ["permissions"],
            "permissions": {"denyByDefault": true, "entries": [
              {"effect": 0, "playerIds": [-2], "cells": [7], "direction": 1}]},
            "rules": []}
            """);
        Assert.Contains(checks, c => c.Message.Contains("lets Seat 2 put cards on cell 7"));
    }

    [Fact]
    public void A_message_showing_a_variable_name_is_flagged()
    {
        var checks = Check("{" + Board + """
            "modules": ["variables"],
            "variables": [{"id": 1, "name": "Round", "type": 0, "scope": 0, "initialValue": "1"}],
            "rules": [{"description": "Start", "triggers": [{"id": 0, "parameters": []}],
                       "actions": [{"id": 10, "parameters": [{"id": 9, "value": "Round game.Round of {game.Round}"}]}],
                       "rules": []}]}
            """);
        Assert.Contains(checks, c => c.Message.Contains("\"game.Round\" in rule \"Start\""));
    }

    [Fact]
    public void A_message_with_braces_is_fine()
    {
        var checks = Check("{" + Board + """
            "modules": ["variables"],
            "variables": [{"id": 1, "name": "Round", "type": 0, "scope": 0, "initialValue": "1"}],
            "rules": [{"description": "Start", "triggers": [{"id": 0, "parameters": []}],
                       "actions": [{"id": 10, "parameters": [{"id": 9, "value": "Round {game.Round} [bonus]"}]}],
                       "rules": []}]}
            """);
        Assert.DoesNotContain(checks, c => c.Message.Contains("as plain text"));
    }

    [Fact]
    public void Here_is_only_allowed_in_move_permissions()
    {
        var checks = Check("{" + Board + """
            "modules": ["permissions"],
            "permissions": {"denyByDefault": true, "entries": [
              {"effect": 0, "playerIds": [-1], "cells": [7], "direction": 0, "when": "this.Suit = Hearts"}]},
            "rules": [{"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "cards(here) = 0"}]}],
                       "actions": [{"id": 3, "parameters": [{"id": 5, "value": "4"}]}], "rules": []}]}
            """);
        Assert.Single(checks, c => c.Message.Contains("uses \"here\""));
        Assert.DoesNotContain(checks, c => c.Message.Contains("this.Suit"));
    }
}
