using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: why a bot that thinks ahead never cheats. Before every pretend game the cards its seat doesn't know are
/// taken up, shuffled and dealt again over the same places, so the pretend game holds one way the table could be and
/// says nothing about how it is:
/// - a card the seat is shown stays; one it remembers (<see cref="SeatMemory"/>) stays in its cell, at any hidden place;
/// - all others change places at random, the order of a deck too;
/// - what named a hidden card by its place (a Cards variable, the cards a bot means to take) names the card now there;
/// - a value another player may see and this seat may not (a secret bid) becomes one it could be.
/// A value nobody may see is the game's own bookkeeping (whose phase it is) and stays, because its rules need it; not so
/// while every player is asked for one: then it is what that player chose.
/// </summary>
public sealed class Guess
{
    /// <summary>What makes a card that card; the rest of it (who may see it) belongs to the place it lies in.</summary>
    private readonly record struct Face(int Id, int Value, int Suit, string Name, string Picture, string? Behind, bool? ShowName, string? Info,
        Dictionary<int, string> Pinned, bool Playable)
    {
        public static Face Of(Card c) => new(c.Id, c.FaceValue, c.Suit, c.Name, c.Face, c.Behind, c.ShowName, c.Info, c.PinnedValues, c.IsPlayable);

        public void PutOn(Card c) => (c.Id, c.FaceValue, c.Suit, c.Name, c.Face, c.Behind, c.ShowName, c.Info, c.PinnedValues, c.IsPlayable) =
            (Id, Value, Suit, Name, Picture, Behind, ShowName, Info, Pinned, Playable);
    }

    /// <summary>For the place of each hidden card: which card lies there in this guess.</summary>
    private readonly Dictionary<int, Face> _now = new();

    /// <summary>
    /// v0.61: there is nothing to guess: the seat knows every value, and the cards it doesn't see it remembers, or they all look the same
    /// (the marks left in a pile). It is a matter of which cards are unknown, never of how they really lie.
    /// </summary>
    public bool Nothing { get; private set; } = true;

    private static bool Alike(List<Card> cards) => cards.Count < 2 || cards.TrueForAll(c =>
        c.FaceValue == cards[0].FaceValue && c.Suit == cards[0].Suit && c.Name == cards[0].Name && c.Info == cards[0].Info && c.PinnedValues.Count == 0);

    /// <summary>The card lying, in this guess, where this one really lies.</summary>
    public int Of(int cardId) => _now.TryGetValue(cardId, out var face) ? face.Id : cardId;

    /// <summary>
    /// The card a place's card is in this guess, for a list that names some the seat knows: those stay what they are, and one it
    /// doesn't know is never one of them (it takes what stands where that one really lies), so no card is in the list twice.
    /// </summary>
    private int Of(int cardId, Func<int, bool> knows)
    {
        if (knows(cardId)) return cardId;
        var now = Of(cardId);
        while (now != cardId && knows(now)) now = Of(now);
        return now;
    }

    public PickSet? Of(PickSet? picks, Func<int, bool>? knows = null) => picks == null || _now.Count == 0
        ? picks
        : new PickSet(picks.Groups.Select(g => new PickGroup
        {
            Variable = g.Variable, IsCell = g.IsCell, Cell = g.Cell,
            Cards = g.Cards.Select(c => c with { CardId = knows == null ? Of(c.CardId) : Of(c.CardId, knows) }).ToList(),
        }).ToList());

    public BotIntention Of(BotIntention intention) => _now.Count == 0
        ? intention
        : intention with { CardId = intention.CardId is { } id ? Of(id) : null, Picks = Of(intention.Picks) };

    /// <summary>Deals the cards a seat doesn't know again, in a pretend room that was just put back to the real table.</summary>
    public static Guess Deal(Room room, int seat, SeatMemory? memory, Random random)
    {
        if (!room.IsPretend) throw new InvalidOperationException("Only a pretend room may be guessed about.");
        var guess = new Guess();
        var pool = new List<Card>();
        var places = new List<Card>();
        var faces = new List<(Card Place, Face Face)>();
        foreach (var cell in room.Grid)
        {
            if (cell.Cards.Count == 0) continue;
            var shown = room.ShownPlaces(cell, seat);
            List<Card>? hidden = null;
            for (var i = 0; i < cell.Cards.Count; i++)
                if (i >= shown || !room.CanSee(cell.Cards[i], cell, seat))
                    (hidden ??= new()).Add(cell.Cards[i]);
            if (hidden == null) continue;

            var remembered = memory == null ? new() : hidden.Where(c => memory.Knows(seat, c.Id)).OrderBy(c => c.Id).ToList();
            if (remembered.Count > 0)
            {
                var free = hidden.ToList();
                Shuffle(free, random);
                for (var i = 0; i < remembered.Count; i++) faces.Add((free[i], Face.Of(remembered[i])));
                guess.Nothing &= Alike(remembered);
                places.AddRange(free.Skip(remembered.Count));
                pool.AddRange(hidden.Except(remembered));
            }
            else
            {
                places.AddRange(hidden);
                pool.AddRange(hidden);
            }
        }

        // In the order of their ids first, so nothing of where they really lie is left, not even in which guess comes when:
        // the same bot at a table that only differs in cards it can't know thinks exactly the same (a test holds it to it)
        pool.Sort((a, b) => a.Id.CompareTo(b.Id));
        guess.Nothing &= Alike(pool);
        Shuffle(pool, random);
        for (var i = 0; i < pool.Count; i++) faces.Add((places[i], Face.Of(pool[i])));
        foreach (var (place, face) in faces) guess._now[place.Id] = face;
        foreach (var (place, face) in faces) face.PutOn(place);

        guess.Values(room, seat, memory, random);
        guess.Run(room, seat, memory, random);
        return guess;
    }

    private static void Shuffle(List<Card> cards, Random random)
    {
        for (var i = cards.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    private void Values(Room room, int seat, SeatMemory? memory, Random random)
    {
        foreach (var def in room.Variables)
        {
            if (def.Scope == VariableScopeEnum.Card) continue;
            var owners = VariableStore.OwnersOf(def, room.Players, room.Teams);
            if (def.Type == VariableTypeEnum.Cards)
            {
                foreach (var owner in owners)
                {
                    if (room.VariableValues.Get(def.Id, owner) is not { } value || CardLists.Read(value) is not { Count: > 0 } cards) continue;
                    // v0.59: another player chose them, and this seat may not read which: any of those offered
                    if (memory?.ChosenFrom(def.Id, owner, value, seat) is { } offered && !Sees(seat, owner))
                    {
                        Nothing = false;
                        cards = cards.Zip(offered.OrderBy(_ => random.Next()), (_, card) => new PickedCard(card.CardId, card.Cell)).ToList();
                    }
                    else if (_now.Count == 0) continue;
                    room.VariableValues.Set(def.Id, owner, CardLists.Store(cards.Select(c => c with { CardId = Of(c.CardId) })));
                }

                continue;
            }

            List<int> OwnersOf(int owner) => def.Scope switch
            {
                VariableScopeEnum.Player => new() { owner },
                VariableScopeEnum.Team => room.Players.Where(p => p.TeamId == owner).Select(p => p.Id).ToList(),
                _ => new(),
            };
            bool Sees(int viewer, int owner) => def.Visibility.CanSee(viewer, OwnersOf(owner), room.GetTeamOf);

            if (def.Visibility.Audiences.Contains(AudienceEnum.All)) continue;
            // Everyone is being asked for this one (rock, paper or scissors): the others' answers are theirs, whoever may see them
            var asked = room.RuleService.Asking is { EachOwn: true } question && question.VariableId == def.Id;
            if (def.Visibility.Audiences.Count == 0 && !asked) continue;
            var secret = owners.Where(o => !Sees(seat, o) && (asked ? o != seat : room.Players.Any(p => Sees(p.Id, o)))).ToList();
            if (secret.Count == 0) continue;
            Nothing = false;
            // What it could be: any value a player could choose, or for a number without limits one the seat does see
            var seen = owners.Except(secret).Select(o => room.VariableValues.Get(def.Id, o)).Where(v => v != null)
                .Append(VariableValues.Parse(def, null, room.Players)).ToList();
            foreach (var owner in secret)
            {
                var chosen = def.Type == VariableTypeEnum.Number && def.Choices is not { Count: > 0 } && (def.Min == null || def.Max == null)
                    ? null
                    : Asking.CanAsk(def) ? Asking.RandomValue(def, room.Players, random) : null;
                room.VariableValues.Set(def.Id, owner, chosen ?? seen[random.Next(seen.Count)]!);
            }
        }
    }

    /// <summary>
    /// Rules that wait in the middle (for an answer) keep the table from before, to see what changed, the cards that
    /// moved and the ones a player picked: those tell the hidden cards too, so they get the same guess.
    /// </summary>
    private void Run(Room room, int seat, SeatMemory? memory, Random random)
    {
        // v0.60: how the others voted, nobody knows before the vote is over (but where each vote is shown at once)
        if (room.RuleService.Asking?.Vote is { Seen: not VotesSeenEnum.AtOnce } vote)
        {
            Nothing = false;
            foreach (var other in vote.Given.Keys.Where(p => p != seat).ToList()) vote.Given[other] = vote.On == VoteOnEnum.YesOrNo ? random.Next(2) == 0 ? "true" : "false" : vote.Choices[other][random.Next(vote.Choices[other].Count)];
        }

        if (_now.Count == 0 || room.RuleService.Current is not { } run) return;
        var tables = new Dictionary<GameSnapshot, GameSnapshot>(ReferenceEqualityComparer.Instance);
        GameSnapshot? Table(GameSnapshot? old)
        {
            if (old == null) return null;
            if (tables.TryGetValue(old, out var done)) return done;
            var grid = old.Grid.Select(cell => cell.DeepCopy()).ToList();
            foreach (var card in grid.SelectMany(cell => cell.Cards))
                if (_now.TryGetValue(card.Id, out var face))
                    face.PutOn(card);
            return tables[old] = new GameSnapshot(grid, old.Players, old.Variables, old.Timers);
        }

        var live = room.Grid.SelectMany(cell => cell.Cards).ToDictionary(c => c.Id);
        Happened? Cards(Happened? what) => what == null
            ? null
            : what with { Moved = what.Moved?.Select(c => live.GetValueOrDefault(Of(c.Id), c)).ToList(),
                ChangedCard = what.ChangedCard is { } id ? Of(id) : null };

        // (what it picked itself, and laid face down, it knows)
        var own = run.UserId is { } who && room.GetPlayerIdForUser(who) == seat;
        run.Picks = Of(run.Picks, id => own && memory?.Knows(seat, id) == true);
        for (var i = 0; i < run.Queue.Count; i++)
        {
            var item = run.Queue[i];
            var waits = run.Waiting.Remove(RunState.WaitKey(item));
            run.Queue[i] = item with
            {
                Happened = Cards(item.Happened),
                Context = item.Context is { } c
                    ? new TriggerContext(room, Table(c.Before)!, GameSnapshot.LiveOf(room)) { IsEventCheck = c.IsEventCheck, Me = c.Me }
                    : null,
            };
            if (waits) run.Waiting.Add(RunState.WaitKey(run.Queue[i]));
        }

        run.GroupBefore = Table(run.GroupBefore);
        // v0.59: the cards one is to be chosen from (those shown to it it knows)
        if (run.Question is { Cards: { } offered } question)
            question.Cards = offered.Select(c => c with { CardId = Of(c.CardId, id => memory?.Knows(seat, id) == true) }).ToList();
    }
}
