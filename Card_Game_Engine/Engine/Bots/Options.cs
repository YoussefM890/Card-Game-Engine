using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Card_Game_Engine.Services;
using Card = Card_Game_Engine.Models.Global.Classes.Card;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>One thing a seat may do now: a move, a button (with its picks) or an answer to a question.</summary>
/// <param name="Answer">The value given to the question the rules wait on (null: a move or a button).</param>
public sealed record SeatOption(BotIntention? Intention, string? Answer = null);

/// <summary>
/// v0.58: every different thing a seat may do now, for a bot that compares them. Things a person couldn't tell apart
/// are one option: any card of a hidden hand, one of two equal cards.
/// </summary>
public static class SeatOptions
{
    /// <summary>Most options compared (a random part of them when there are more).</summary>
    public const int Most = 60;

    /// <summary>Different selections looked for with one button that asks for cards.</summary>
    private const int MostSelections = 24;

    /// <param name="stop">Ends the search for more selections (what was found by then is compared).</param>
    public static List<SeatOption> Of(Room room, int seat, Random random, CancellationToken stop = default)
    {
        if (room.RuleService.Asking is { } question)
            return question.Waiting.Contains(seat) ? Answers(room, question, seat, random) : new();

        var options = new List<SeatOption>();
        if (room.IsPaused || !room.Started || room.Ended) return options;
        using var look = Expression.Look();
        var sources = room.Grid.Count > 0 ? MovePermissionEngine.LegalMoves(room, seat) : new();
        var buttons = new List<SeatOption>();
        var lastResort = new List<SeatOption>();
        foreach (var button in room.ManualTriggers)
        {
            if (!room.IsManualTriggerAvailable(button, seat)) continue;
            var list = button.BotsPress == ButtonBotsPressEnum.LastResort ? lastResort : buttons;
            if (button.Picks.Count == 0)
                list.Add(new(new BotIntention(BotIntentionKindEnum.Button, $"Press \"{button.Name}\"", ButtonId: button.Id)));
            else
                list.AddRange(Selections(room, seat, button, random, stop).Select(picks => new SeatOption(new BotIntention(
                    BotIntentionKindEnum.Button, $"\"{button.Name}\" with {PickEngine.Describe(room, picks)}",
                    ButtonId: button.Id, Picks: picks))));
        }

        options.AddRange(buttons);
        foreach (var source in sources) options.AddRange(Moves(room, seat, source, random));
        if (options.Count == 0) options = lastResort;
        while (options.Count > Most) options.RemoveAt(random.Next(options.Count));
        return options;
    }

    private static IEnumerable<SeatOption> Moves(Room room, int seat, MoveSource source, Random random)
    {
        var cell = room.Grid[source.From];
        var cards = new List<int?>();
        if (source.CardIds is { } ids)
        {
            // Cards that look the same to the seat are one option: which of them is left to chance
            var allowed = ids.ToHashSet();
            var shown = Room.ShownPlaces(cell);
            cards.AddRange(cell.Cards.Select((card, place) => (card, place)).Where(x => allowed.Contains(x.card.Id))
                .GroupBy(x => x.place < shown && room.CanSee(x.card, cell, seat) ? Look(x.card) : "?")
                .Select(g => (int?)g.ElementAt(random.Next(g.Count())).card.Id));
        }
        else
        {
            cards.Add(null);
        }

        foreach (var cardId in cards)
        foreach (var target in source.Targets)
        foreach (var visibility in target.Visibilities is { Count: > 0 } allowed ? allowed : new List<int> { (int)VisibilityOptionEnum.Cell })
        {
            var intention = new BotIntention(BotIntentionKindEnum.Move, "", source.From, target.To, visibility, CardId: cardId);
            yield return new(intention with { Text = BotService.MoveText(room, intention) });
        }
    }

    private static string Look(Card card) =>
        card.PinnedValues.Count > 0 ? "#" + card.Id : $"{card.FaceValue}|{card.Suit}|{card.Name}|{card.Info}";

    private static List<PickSet> Selections(Room room, int seat, ManualTrigger button, Random random,
        CancellationToken stop)
    {
        var found = new Dictionary<string, PickSet>();
        var known = new Dictionary<int, string>();
        foreach (var cell in room.Grid)
        {
            var shown = Room.ShownPlaces(cell);
            for (var i = 0; i < cell.Cards.Count; i++)
                known[cell.Cards[i].Id] = i < shown && room.CanSee(cell.Cards[i], cell, seat) ? Look(cell.Cards[i]) : "?" + cell.Id;
        }

        for (int tries = 0, nothingNew = 0; tries < 3 * MostSelections && nothingNew < 12 && found.Count < MostSelections; tries++)
        {
            if (tries > 0 && stop.IsCancellationRequested) break;
            // A hard one (a meld) may be missed in one try: a few before the button counts as not usable
            if (PickEngine.QuickSelection(room, seat, button, random, 40) is not { } picks)
            {
                if (found.Count == 0 && tries < 4) continue;
                break;
            }

            var key = string.Join(";", picks.Groups.Select(g => g.IsCell
                ? "cell " + g.Cell
                : string.Join(",", g.Cards.Select(c => c.From + ":" + known.GetValueOrDefault(c.CardId, "?")).Order())));
            if (found.TryAdd(key, picks)) nothingNew = 0;
            else nothingNew++;
        }

        return found.Values.ToList();
    }

    private static List<SeatOption> Answers(Room room, Question question, int seat, Random random)
    {
        if (room.GetVariable(question.VariableId) is not { } def) return new();
        if (question.Cards != null) // v0.59: one of the cards
        {
            var cards = CardChoice.Values(question);
            while (cards.Count > Most) cards.RemoveAt(random.Next(cards.Count));
            return cards.Select(v => new SeatOption(null, v)).ToList();
        }

        var field = Asking.Field(def, question.Defaults.GetValueOrDefault(seat, ""), room.Players);
        var values = field.Choices.Select(c => c.Value).ToList();
        while (values.Count > Most) values.RemoveAt(random.Next(values.Count));
        if (field.Choices.Count == 0)
        {
            // A free number: every one inside its limits (or around what is proposed). Too many: some, spread evenly over
            // all of them, with the first, the last and the proposed one
            long start = int.TryParse(field.Value, out var n) ? n : 0;
            var (low, high) = (field.Min ?? Math.Min(start, field.Max ?? start) - 5, field.Max ?? Math.Max(start, field.Min ?? start) + 5);
            var count = high - low + 1;
            var spread = count <= Most
                ? Enumerable.Range(0, (int)Math.Max(0, count)).Select(i => low + i)
                : Enumerable.Range(0, Most - 1).Select(i => low + i * (count - 1) / (Most - 2)).Append(Math.Clamp(start, low, high));
            values = spread.Distinct().Order().Select(v => v.ToString()).ToList();
        }

        return values.Where(v => Asking.Allowed(def, v, room.Players)).Select(v => new SeatOption(null, v)).ToList();
    }

    /// <summary>
    /// Whether a seat can do anything now. <see cref="Quick"/> looks only shortly for the cards an action asks for (a meld
    /// among many cards), so where it finds nothing the search is done as well as Easy bots do it: a bot that wrongly
    /// has nothing to do would leave the whole table waiting.
    /// </summary>
    public static bool Any(Room room, int seat) => Quick(room, seat) != null ||
        room is { IsPaused: false, Started: true, Ended: false } &&
        room.ManualTriggers.Any(b => b.Picks.Count > 0 && room.IsManualTriggerAvailable(b, seat)) && BotService.Pick(room, seat) != null;

    /// <summary>
    /// A random thing for a pretend game to go on with, chosen as Easy bots choose (<see cref="BotService.Pick"/>: a button
    /// or a move at even odds) but asking the rules only about what it needs: a pretend game is all about speed.
    /// </summary>
    public static BotIntention? Quick(Room room, int seat)
    {
        if (room.IsPaused || !room.Started || room.Ended) return null;
        using var look = Expression.Look();
        var random = room.Random;
        List<ManualTrigger>? buttons = null, lastResort = null;
        foreach (var button in room.ManualTriggers)
            if (room.IsManualTriggerAvailable(button, seat))
                (button.BotsPress == ButtonBotsPressEnum.LastResort ? lastResort ??= new() : buttons ??= new()).Add(button);

        var buttonFirst = buttons != null && random.Next(2) == 0;
        if (buttonFirst && Press(buttons!) is { } pressed) return pressed;
        if (room.Grid.Count > 0 && MovePermissionEngine.RandomMove(room, seat, random) is var (from, to, visibilities, card))
        {
            var visibility = visibilities is { Count: > 0 } allowed ? allowed[random.Next(allowed.Count)] : (int)VisibilityOptionEnum.Cell;
            return new BotIntention(BotIntentionKindEnum.Move, "", from, to, visibility, CardId: card);
        }

        if (!buttonFirst && buttons != null && Press(buttons) is { } other) return other;
        return lastResort != null ? Press(lastResort) : null;

        BotIntention? Press(List<ManualTrigger> list)
        {
            var left = list.ToList();
            while (left.Count > 0)
            {
                var button = left[random.Next(left.Count)];
                left.Remove(button);
                if (button.Picks.Count == 0) return new BotIntention(BotIntentionKindEnum.Button, "", ButtonId: button.Id);
                if (PickEngine.QuickSelection(room, seat, button, random, 10) is { } picks)
                    return new BotIntention(BotIntentionKindEnum.Button, "", ButtonId: button.Id, Picks: picks);
            }

            return null;
        }
    }
}
