# CGE game guide for AI (v0.60)

You build card games for the Card Game Engine (CGE) as one JSON object. This guide is short on purpose: read all of
it. The ENGINE CATALOG after it is generated from the engine and is the authority on every trigger, action and
parameter id; when this guide and the catalog differ, trust the catalog.

Part 1 is the checklist you must pass. Part 2 explains the pieces. Part 3 has recipes for game families; use the
one that fits (trick-taking, capture, shedding, …). Part 4 is a complete small example.

---

# Part 1. The checklist (hard rules)

Check every line before you answer. Each one comes from a real game that broke.

**First of all: seats go in a table (2.10).** A game where every seat has its own cells (a hand, a spot, a won
pile) has `"tables": [{"name": "Seats", "key": "Player", ...}]` with one row per player, and every rule, player
action, permission entry and test that would be repeated per seat is written **once** with `"each": "Seats"`
(inside a rule's list: a block `{"each": "Seats", "actions": [...]}`), naming `row.Hand`, `row.Spot`, `row.Player` instead of cell numbers and player ids. A game that
repeats the same rule or entry for seat 1, seat 2, seat 3, seat 4 is wrong: it is too long and gets cut off.
"One per seat" anywhere below means exactly this: written once, with `"each"`. A rule with `"each"` whose trigger is a
Condition or a Variable trigger must name `row` in it (`row.Player.Morale < 1`, For players `row.Player`): otherwise
it is true for every row at once and every row's steps run.

**And every game must end, even when everyone plays badly.** The app proves a game by letting bots play it at
random: they bid anything and play any allowed card. A game that ends only when someone reaches a target score
never ends for them (bad bids keep every score falling). Give it a second way out: a team at minus the target
(or at -200) loses, or the game ends after a set number of rounds and the best score wins.
**But the ending is the user's to choose.** When the request gives none (or says to play on as long as they like),
don't invent one: ask for it, with a suggestion ("First to -5 loses?"). The same for any rule you would have to
make up that changes how the game is played (a deck that doesn't divide between the hands, a target score): ask,
don't decide. Never take away or narrow what the user allowed ("at any time", "any card") to make the build
easier: when it clashes with something else they asked for, tell them and let them choose. Only when you must
build without asking, take the simplest and say so in your answer.

**Bots** each do one random allowed thing at a time: a hand move, a button, or a player action with a random set
of picks that fits its `which`, `min`/`max` and `readyWhen` (an action no such set fits is left alone). They never
reorder a hand. `"botsPress": 1` (2.6) works on player actions too.

**Board**
1. **A hand is one merged cell along its seat's side, held as a fan, where the player takes any card:**
   `"43": {"mergeTo": 47, "layout": "fan", "take": "any", "visibility": 4, "visibleTo": [-1], "label": "Seat 1 hand"}`.
   Deal into it with one Move Cards (Card Count 9 to that cell); the hand can grow and shrink freely. A plain cell
   gives only its top card, so piles nobody picks from (draw deck, discard, trick piles) stay plain cells, or a
   merged `"scatter"` cell for a messy discard. A row of cards everyone picks from (a market) is one merged cell with
   `"layout": "row"` and `"take": "any"`.
2. **Each player's cells are on their own side** (perspective: 1 bottom, 2 top, 3 left, 4 right): their hand row or
   column at that edge, their play spot just inside it. Cell id = row × width + column (0-based).
3. Shared cells (deck, discard, market) go in the middle, or at one side as one tall cell, **when the game
   allows it**. With two players facing each other, the opponent's area is yours turned half round about the
   board's centre: what is at your bottom-left is at their top-right ("symmetric" means this, not a mirror).
   So your left place lies across from their **right** one: places that face each other are those on the same
   column, whatever they are called.
   Symmetry is nice, not required: never rebuild a correct board only for it.
4. **Every cell says what it is.** A cell the game uses has a label and says who sees its cards
   (`"label": "Seat 1 hand"`, `"visibility"` 2 everyone, 3 nobody, 4 the players in `"visibleTo"`), also when
   everyone does. Every cell the game does not use is marked, several in one key:
   `"0-6,8,12": {"unused": true}` (nothing else in it). A cell left out of `"grid"` is an empty square players
   see: the checker asks for it to be marked.
   **Use the smallest board that holds the game: every row makes all the cards smaller, and an unused square is
   wasted table.** Before writing the board, list what it must hold (each seat's hand and spots, the shared piles)
   and fit that with nothing left over:
   - No empty row or column, at the edges or in between. Things that belong side by side (three lanes) take
     neighbouring squares, not every second one.
   - A hand is one cell merged across the squares beside it; it needs no row of its own with empty squares, and
     no square per card (a 5-square fan holds 13 cards).
   - A pile that would leave squares empty beside it is one tall or wide merged cell (a shared pile at the side,
     two rows tall).
   - The board need not be square: it fills the table, so 5 x 4 is as good as 5 x 5.
   - At most 7 rows as each seat sees it (players on the left and right see the board turned, so its width is
     their height): 4 players at most 7 x 7, 3 players (bottom, left, right) 7 x 6.
   One good board (not the only one), two players and three lanes on 5 x 4: row 1 holds the top player's hand
   merged across columns 2 to 4 (`"1": {"mergeTo": 3, ...}`), the draw pile in column 1 (cell 0) and a pile in
   column 5 (cell 4); rows 2 and 3 hold the lanes side by side, one square per lane and seat (cells 6, 7, 8 the
   top player's spots, 11, 12, 13 the bottom player's); the shared discard is one tall cell at the side, column 5
   rows 2 and 3 (`"9": {"mergeTo": 14, "layout": "scatter", ...}`); row 4 holds the bottom player's hand across
   columns 2 to 4 (`"16": {"mergeTo": 18, ...}`) with a pile in column 1 (cell 15). Only squares 5, 10 and 19 are
   unused (`"5,10,19": {"unused": true}`).

**Moves and permissions**
5. Every game with 2+ players uses move permissions (`"modules"` includes `"permissions"`,
   `"denyByDefault": true`). A player may take only from **their own** cells and the shared ones, never from
   another player's private cell (not even a partner's), unless taking from someone is the game (Old Maid: draw
   a hidden card from a neighbour's hand): then one take entry on that hand, for the player whose turn it is. The
   taker sees only backs and chooses a card by its place in the fan (`"take": "any"`); once in their own hand it
   takes that cell's visibility, so they see it then.
6. "One card per turn" = the drop permission requires the target to be empty: `cell(31).cards.count = 0`.
7. Follow-suit and other "which card may I play" rules = **one take permission, written once with `"each": "Seats"`** (`"playerIds": ["row.Player"], "cells": ["row.Hand"]`), whose `when`
   reads **the card being taken** with `this`: `this.suit = game.Lead_Suit`, `this.rank = 8` (see Recipe A).
8. An entry with no players and no teams is open to everyone: give every entry its players or teams.
9. **A move made of several cards, or one where the player chooses which cards, is a player action with picks**
   (2.6): capture table cards with a hand card, pass 3 cards, swap two cards, look at a card. Don't build it from
   extra cells and phases. One card from a hand to one place stays a hand move with a permission.

**Variables and formulas**
10. Use variables for everything the game must remember (phase, turn, bids, trump, scores). Hide internal ones from
   players (`"visibility": {"audiences": []}`); show only what players need (scores, trump, bid, whose turn).
   **Every name is ONE word of letters, digits and `_`, never spaces** (`Lead_Suit`, `Cards_Left`), and is used once
   in the whole game: a variable (game, player, team or card), a card value (Rank, Suit, Color), a table, a column
   and a function never share a name, ignoring case (not a player Score and a game Score: call one Round_Score);
   only a game variable may share a column's name. Not a language word: `game`, `row`, `tables`, `owner`, `me`,
   `this`, `here`, `moved`, `changed`, `and`, `or`, `not`, `true`, `false`, `yes`, `no`, `top`; a player, team or card variable and a
   column are also not a list word (`count`, `first`, `last`, `at`, `has`, `where`, `any`, `all`, `map`, `sum`,
   `max`, `min`, `sort`, `reverse`, `distinct`, `take`, `skip`, `plus`, `without`, `flat`, `cards`, `random`). Choices may
   repeat across Choice variables, never within one (ignoring case).
11. A "once" flag (e.g. Swapped) must be **set** by some rule, or it does nothing.
12. Choices, players and teams are written as plain words (`game.Phase = Bidding`, `game.Turn = North`); with
    spaces, quote them: `game.Phase = "Round over"`, `game.Turn = "Seat 3"`. A player or team with spaces before a
    dot is quoted too: `"Seat 1".Score`.
13. "Up to N, never below 0": clamp both ends, `max(0, min(2, Shadow.Score))`.

**Rules and timing**
14. **Conditions are checked after every single action.** If a rule's half-done state could match another rule's
    condition, either order the actions so it can't (reset a counter before setting the value it guards) or turn on
    the rule's `"finishFirst": true` (other rules wait until all its actions are done). Rules that match at the same
    moment run top to bottom, as written, and **all are decided at that moment**: a lower rule does not see what an
    upper one changes. A rule that needs another's result waits for a phase of its own, which the other sets as its
    last action (rule 16). Setting a variable to the value it already has changes nothing: a
    Condition that was already true does not fire again. **One move can set off several rules at once**: a rule
    started by that move (a card landing in an offer cell) and every Condition rule the move makes true (the hand
    it left is now empty). All of them run. When only one should, give the others a condition the first one's
    case fails (`... and cards(game.Offer) = 0`).
15. A rule's `"actions"` is **one list run top to bottom**: steps (actions), inner rules `{"rule": {...}}` and
    blocks `{"each": "Seats", "where": "<condition>", "actions": [...]}`. An inner rule's condition is checked **when
    the list reaches it**: it sees what the items above it did, not those below, and its actions run before the next
    item. So put a step above the inner rules that read what it changes, and below those that must see the old value.
    **Either/or**: an inner rule with `"otherwise": true` runs only if the inner rule right above it did not (if /
    otherwise if / otherwise; with no triggers it is the plain otherwise). Two inner rules that test the same value
    as either/or need it, because the first one's actions may change the value before the second is checked
    (the dealer draws below 17, otherwise stands). A block runs its list once for each row of the table (`where`
    left out: every row), with `row` = that row; it has no trigger. **Inside a block inside another "for each", name
    both rows** with `"as"`: `{"each": "Lanes", "as": "lane", ...}` on the block and `"as": "seat"` on the rule, then
    write `lane.Player` and `seat.Player` (a bare `row` there means the outer row). **An inner rule never waits**: what happens later
    (a card moved, a button, the next phase) needs a top-level rule of its own, e.g. "the taker takes the offered
    card" is not inside "the offer is placed".
16. Multi-step automatic sequences (end of round: bonuses → scoring → winner check → next round) are a **chain of
    phases**: each step is its own rule on `game.Phase = X`, and setting the next phase is its last action.
17. Turn-order changes inside a trick/phase must not hand the turn back to someone who already played.
    **When a player owns several places** (hand, offer slot, cards in front of them), "has no cards", "goes out"
    and "how many cards" may mean all of them or the hand alone: it depends on the game, so ask unless the rules
    say it, and write what was decided: all of them `cards(me.Hand) + cards(me.Offered) = 0`, the hand alone
    `cards(me.Hand) = 0`.
    **Players who are out (no cards left, eliminated) are skipped with a Turn_order list**, never with skip rules or
    extra phases: a game Player list variable (`"type": 4`, e.g. `Turn_order`) holding the players still in, set at
    the start of each round (Set Variable to the players, names or ids, comma-separated: `"Seat 1, Seat 2, Seat 3, Seat
    4"` or `"-1,-2,-3,-4"`); Change List (9: 12 the list, 15 `1`
    remove, 16 the player) takes one out; every Advance Variable of the turn follows it (14 = the list's id) and
    passes over whoever is out, also when the one going out held the turn. "The next player after the turn" (who
    you draw from): one rule with `"finishFirst": true` Sets a Player variable to `game.Turn`, then Advances it along
    the same list, then sets the next phase; rules that read it wait for that phase.

**Ending**
18. The step other rules wait for (the next phase) goes **last, after every item that changes the values**: when
    inner rules add the scores, the step `Phase = Round over` comes after them in the list, so the next rule looks
    at the new scores.
19. The game ends with the **End Game** action (title + message + **who won**). It shows the win card, stops buttons
    and moves, and the host gets Play again (which resets everything to the start by itself). Don't add your own
    "Play again" or "Reset scores" buttons. Every End Game says who won with exactly one of 45 (players), 46 (teams)
    or 47 (`draw`, `nobody`): the card shows it and bots play to win by it. Words in the message don't count.

**Delivery**
20. Parameter values are strings. Leave out parameters that only repeat their default (Card Count 1, Visible to
    1, Behavior On Change, Steps 1, Amount 1).
21. **Keep the JSON short; long answers get cut off.** Use the short forms everywhere: grid keys that name several
    cells (`"43-47"`, `"7,14,21"`) with no `id` and no empty lists; parameters as an object
    (`"parameters": {"12": "4", "9": "Spades"}`); leave out empty `"rules"`, `"actions"` and `"parameters"`.
    Never shrink the game itself (fewer cards, fewer players) to make it shorter.
22. In message text, `{Gold.Score}` shows the value; outside `{ }` nothing is read: `Gold.Score` is shown as written.
23. **Players can see every number that decides something.** When a rule counts with another number than the one a
    card, a player or the table shows (a bonus from a neighbour, a doubled trick, a penalty), show the real one where
    it counts: in that moment's message with where it comes from ("{game.Hit} damage: {game.Base} + {game.Bonus} from
    the neighbour"), or on the card itself with the same formula the rule uses (`cardShows`, 2.12).
24. **What rules change on a card is seen on the card**: a card variable rules set (health, a counter, frozen) or
    compare (attack, cost) and players must know gets an entry in `cardShows` (2.12). Never for the rank and suit.

---

# Part 2. The pieces

## 2.1 The game object

```json
{
  "name": "My Game",
  "width": 7, "height": 7,
  "startingPosition": 24,
  "modules": ["variables", "permissions", "teams"],
  "teams": [{"id": 1, "name": "Gold"}, {"id": 2, "name": "Shadow"}],
  "players": [{"id": -1, "role": "Seat 1", "description": "Bottom", "perspective": 1, "teamId": 1}],
  "variables": [],
  "permissions": {"denyByDefault": true, "entries": []},
  "grid": {"24": {"visibility": 3, "label": "Draw deck"},
           "43-47": {"merged": true, "layout": "fan", "take": "any", "visibility": 4, "visibleTo": [-1],
                     "label": "Seat 1 hand"}},
  "startingDeck": [{"value": 5, "suit": 1}],
  "manualTriggers": [],
  "rules": []
}
```

- **players**: ids -1, -2, … ; `role` is the name everyone sees; perspective 1 bottom, 2 top, 3 left, 4 right.
- **startingDeck**: every card listed; it starts on `startingPosition`. value 1 = Ace, 11 Jack, 12 Queen, 13 King,
  14 Joker (suit 5); suit 1 Hearts, 2 Diamonds, 3 Clubs, 4 Spades. A game with cards of its own (not Ace to King):
  see 2.8.
- **modules**: only the ones the game uses: `variables`, `permissions`, `teams`.
- **botGoal** (optional): how good a player stands, for bots that think ahead: a number formula with `me`, the higher
  the better (`"botGoal": "me.Score"`, `"0 - cards(me.Hand)"`). Worth it in long games (many rounds, a target score),
  needed where several players act at the same time. Everyone wins or loses together: without `me`
  (`"game.Level * 10 + game.Lives"`). One formula is enough when a score decides who wins or you know what counts: bots
  follow it exactly. When several things matter and you can't tell how much, give a list of 2 to 6
  (`"botGoal": ["me.Score", "me.Lives", "abs(21 - me.Points)"]`): bots play practice games at random and find out how
  much each line counts and whether more or less is better, so write no weights or signs. The cards in hand always count
  too (no line for them); of the rest only the listed lines do, so list all that matters, each in a straight line (a distance is written out, as above), and
  End Game must say who won (parameter 45 or 46).
- **playersChooseSeats** (optional, default false): people who join pick their own seat, also a bot's.

## 2.2 Cells

| visibility | meaning |
|---|---|
| 2 | everyone sees the cards (also when a cell doesn't say) |
| 3 | nobody sees them (face down) |
| 4 | only `visibleTo` players and `visibleToTeams` teams see them |

A grid key may name several cells that share the entry: a range `"8-12"`, a list `"7,14,21"`, or both
`"1-3,7"`. Each cell gets its own copy (its id is the cell number).

**Merged cells, layouts and taking any card** (three separate settings on a cell; all optional):

- `"mergeTo": N`: the cell becomes the rectangle from itself (top-left corner) to cell N (bottom-right corner), one
  cell with one id. The other squares are covered: never use their ids, and write nothing for them (used or
  not, they become part of the merged cell). Merged areas must not overlap.
- `"layout"`: how the cards are drawn, looks only: `pile` (default, only the top card shows), `scatter` (a messy
  pile, cards a little off and turned), `fan` (a hand held in an arc), `row` (side by side), `grid` (neat rows),
  `cascade` (a column stepping down, solitaire).
- `"lastCard": "anywhere"` (only with `scatter`), looks only: the last card (the top one) lies anywhere in the cell instead
  of in the middle, all of it inside, at one spot for everybody, and somewhere else each time another card becomes the
  last one (also by Sort Cards). For a target to hit or cards thrown on the table; merge squares to give it more room.
- `"take": "any"`: players may pick any card of the cell (default `top`: only the top card). Use it for hands and
  markets; the layout should show the cards (fan, row, grid, cascade), not `pile` or `scatter`.
- `"reorder": true` (optional): the players who see the cell's cards may drag them into their own order (a hand in
  a rummy). Everyone sees the new order; no rule sees it. Only with a layout that shows the cards. A drag to
  reorder is not a click: it never starts a click action on that card nor asks "which?".
- `"outline"`: `"always"` or `"never"` (optional), looks only: an empty cell shows its outline and name by itself where
  players take, put or pick cards; `"always"` shows them on a cell only rules use too (a pass or battle place).
- `"shownWhen"`: a formula (optional), looks only: a player's table shows the cell only while it is true (`me` is who
  looks), for a place used now and then: `"cards(16) > 0"`, `"game.Phase = Vault"`. Its place stays empty meanwhile. Moves
  and who sees its cards stay as they are, so give a move permission onto it the same condition.

The game's `"board"` (optional, leave it out for the usual table): the board uses the whole table (Fill the table
is on by default; `{"fill": false}` gives card-shaped squares of one size instead), with one card size on the table and each player's own hand bigger (`"biggerCards"`: `"mine"` default,
`"group"` for cells a player sees with their team or named players, `"none"`). `"bestHeld": "upright"` or `"side"`
shows a "turn your phone" hint to phone players holding it the other way.
`"gapWidth"` and `"gapHeight"` (0 to 24, leave them out for the usual gap of 8) say how far apart ALL cells stand, side by
side and above each other: `{"gapWidth": 0, "gapHeight": 0}` lets them touch, for a board whose squares are one picture (chess,
a map, a snake's field); 2 is a thin line, 16 a big gap. At 2 or less a cell shows its label only while it is empty. Only cells
whose cards can touch come close then (pile or scatter beside pile or scatter): hands and `"unused"` squares use the rest of the
table. So leave a row or column of `"unused"` squares between that board and the piles that are not part of it.
`"freeSpace": false` keeps the whole board tight in the middle instead, hands too.

Cards take their cell's visibility when they land (Move Cards' default, Visible to 1). A Move Cards action can say
who sees the moved cards instead: one choice (4), or players (11) and/or teams (17), which add up, e.g. a shared Vault
whose cards only Gold sees this round.

## 2.3 Variables

```json
{"id": 4, "name": "Phase", "type": 2, "scope": 0, "initialValue": "Waiting",
 "options": [{"id": 1, "name": "Waiting"}, {"id": 2, "name": "Bidding"}, {"id": 3, "name": "Playing"}],
 "visibility": {"audiences": [0]}}
```

- **type**: 0 Number, 1 Yes/No, 2 Choice (options in order; every option a rule sets or compares must be in the
  list), 3 Player, 4 Player list, 5 Cards, 6 Cell.
- **Cards (5) and Cell (6)** name cards and a cell of the board: what a player action's pick fills (2.6), or what
  a rule notes for later (the card that led the trick). Always scope 0, no `initialValue`, usually
  `"audiences": []`: `{"id": 10, "name": "Played", "type": 5, "scope": 0, "visibility": {"audiences": []}}`. A
  Cards variable holds cards in order, each with the cell it was taken from; the cards stay where they lie.
  Set Variable fills one from cells (the cards lying there now) or other Cards variables (`game.Played, game.Taken`),
  a Cell variable from one cell (`7`, `game.Played.first.cell`); an empty value clears it.
- **shownAs** (optional, any variable): what players see (`"shownAs": "Cards left"` for `Cards_Left`); empty: the
  name with `_` shown as spaces. Formulas always use the name. `cardColumns` rank, suit and color take it too.
- **scope**: 0 one value for the game, 1 one per player, 2 one per team, 3 one per card (card variable).
- **visibility.audiences**: [0] everyone, [1] the owner (that player / that team), [] nobody (internal).
- All variables go back to their starting values at Game Start and at Play again. `initialValue` may be a formula, worked out once
  then, for each player or team its own (`"random(1, 6)"`, `"players() * 10"`, `"game.players.random"`); not for an option.
- **Options** (`"askAtStart": true`, game variables of type 0, 1, 2 or 3): settings the host chooses in the lobby
  before the game starts (difficulty, length, a rule variant, who deals first). The starting value is the default.
  Give a number option a list or a range: `"choices": [8, 10, 15]`, or `"min": 1, "max": 5`. Rules read an option
  like any variable; don't change it in rules unless it only sets where something starts (lives):
  `{"id": 9, "name": "Mistakes", "type": 2, "scope": 0, "initialValue": "Easy", "askAtStart": true,
  "options": [{"id": 1, "name": "Easy"}, {"id": 2, "name": "Hard"}], "visibility": {"audiences": [0]}}`

**Card variables** (scope 3) are a card's fixed values: `"initialValue"` is a value or formula about the card,
`"exceptions"` override it:

```json
{"id": 2, "name": "Strength", "type": 0, "scope": 3, "initialValue": "this.rank",
 "exceptions": [{"when": "this.rank = Ace", "value": "14"}]}
```

Rules change a card variable only with Set Variable / Add To Variable and 5 on cards (cells, a Cards variable or a
formula giving cards: `moved`), 23 which cards; the value is worked out per card (`this.Power + 1`) and goes with the
card. A card variable's formula gives start values only: never worked out again (`this.Power * 2` doesn't follow). Reset Card Variables (16: 5 cards, 23 which, 12 one variable or all) gives the cards' own values back. Read them in formulas (`cell(31).top.Strength`, `cell(31).cards.sum(c => c.Treasure) + cell(25).cards.sum(c => c.Treasure)`).

## 2.4 Formulas

A formula is worked out from values, **one step at a time, left to right, each step after a dot. What comes before
the dot says whose it is**: `game.` the game's own variables, `me.` the player acting, `owner.` the player (or
team) a step works for, a player's or team's name (`North.`), `this.` the card asked about, `cell(17).top.` the top
card of a cell, `row.` this row of a table, `tables.Seats.` every row of a table. A plain word is a value: a
choice, player or team (`game.Phase = Bidding`), `yes`/`no`; quote one with spaces (`"Round over"`).

- **Variables**: `game.Round`, `me.Score` (a player's value), `Gold.Score` (a team's), `game.Turn.Score` (the
  player in the variable Turn), `owner.Score` (in a step that works per player: the player it is for),
  `game.players.Score` = every player's value (a list: `max(game.players.Score)`; `game.teams.Score` for teams).
  A name with spaces is quoted before the dot: `"Seat 1".Score`. `me` = the player who pressed the button or
  moved the card, in the rule's steps and in its inner rules' conditions alike (in button and permission
  conditions: the player looking at it). In a rule Game Start or a condition starts nobody acts: name the player.
- **Values and what comes after their dot:**

| value | written | after the dot |
|---|---|---|
| a cell | `cell(17)`, `here`, a Cell variable `game.Pile`, a cell column `me.Hand` | `cards`, `top` (its top card), `count` (how many cards: `me.Hand.count`), and where it leads: `up`, `go`, `path`, `row`, `column` (below) |
| a card | `cell(17).top` (the top card), an item of a list | `rank`, `suit`, `color`, `name`, every card variable (`Strength`, `Trick_Points`), `cell` (where it lies) |
| a list | `cell(17).cards`, a Cards variable `game.Taken`, a Player list variable, a cells column read for every row `tables.Seats.Hand` (then `cards(tables.Seats.Hand)` = how many cards lie in every hand) | the list words below |
| a player | `me`, a Player variable `game.Turn` | `name`, `team`, `next` / `previous` (seating order, going round: the other of two players is `me.next`; `next(2)`) |

- **From a cell to other cells** (chess, checkers, connect four, a snake): never number the squares in a table.
  - one cell: `here.up`, `here.up(3)`, `game.Head.go(game.Direction)` (a choice named as the directions). Directions: `up`, `down`,
    `left`, `right`, `up_left`, `up_right`, `down_left`, `down_right`.
  - every cell on the way, nearest first: `here.path(up, left)`; several at once: `straight` (4), `diagonal` (4), `around` (8).
  - how far, last between the brackets: a number, `until c => c.count > 0` (that cell included), `while c => c.count = 0` (before the
    first that fails), `edge`. Left out: 1 step for `up` and `go`, the edge for `path`.
  - past the edge there is no cell: `.exists` is no, `.count` 0. Cells beside the board (hands, piles) are on the way too: leave them
    out by place, e.g. `where(c => c.column <= 8)`. `row` and `column` count from 1.
  - a rook's squares: `here.path(straight, until c => c.count > 0)`; where a disc lands: `here.down(while c => c.count = 0)`; five in a
    row through here: `here.path(left, right, while c => c.top.suit = this.suit).count >= 4`.
- **List words** (the same for a list of anything):
  `count`, `first`, `last`, `at(n)` (**`at(0)` is the first**; `at(-1)` the last), `has(x)`,
  `where(c => ...)`, `find(c => ...)` (the one that passes, or nothing), `count(c => ...)`, `any(c => ...)`, `all(c => ...)`, `map(c => ...)`,
  `sum`, `max`, `min` (each also with `c => number`), `sort`, `sort(c => key)`, `reverse`, `take(n)`, `skip(n)`,
  `distinct`, `distinct(c => key)`, `plus(x)`, `without(x)`; by chance `random`, `random(n)` (below).
  `c => ...` names each item (any one word: `c`, `p`, `m`); inside, `c.rank` is that item's rank. A list inside
  another gets its own name: `me.Hand.cards.all(c => cell(17).cards.any(d => d.suit = c.suit))`.
  An item that is not there (the top card of an empty cell) is nothing: no rank, 0, no.
- **Common questions:**
  - how many cards in a cell: `cell(31).cards.count = 0`; in a Cell variable or column, or in several cells added up: `cards(me.Hand)`, `cards(game.Pile)`, `cards(0, 1, 2)`, `cards(tables.Seats.Hand)`
  - how many of a suit or rank: `me.Hand.cards.count(c => c.suit = Hearts)`, `cell(43).cards.count(c => c.rank = 8)`
  - a card value added up: `game.Taken.sum(c => c.rank)`, `cell(42).cards.sum(c => c.Points)`
  - the top card: `cell(31).top.Strength`; the first card picked: `game.Played.first.rank`; where it lay:
    `game.Played.first.cell`
  - is there one: `cell(43).cards.any(c => c.rank = Ace)`; are they all: `game.Taken.all(c => c.suit = game.Trump)`
- **`this`**: the card a condition is about, one card at a time: the card being taken in a permission `when` (on a
  direction 1 line, dropping, the card already on top of that cell, not the one moving: judge the moving card on
  its taking line), the card a pick may take (`which`), Move Cards' and Change Visibility's **which cards** (23), Sort Cards' keys,
  a card variable's formula. `this.rank = Ace`, `this.suit = game.Lead_Suit`. **`here`** is the cell it lies in or is
  dropped on: `here.cards.count < 4`. A rule's condition has no `this`.
- **Operators**: `+ - * /` (division rounds down), `= <> < > <= >=`, `and or not`, parentheses. Yes/No counts as
  1/0 in arithmetic: `20 * (cell(31).top.suit = game.Trump)`.
- **Built-in functions**: `if(condition, then, else)`, `max min sum avg count` (also over every player's value:
  `max(game.players.Score)`), `abs(x)`, `odd(x)`, `even(x)`, `mod(a, b)`, `range(a, b)`, `list(a, b, ...)`, `players()`,
  `teams()`; `adds(c => c.rank, 7, 8)` yes when some cards at cell 8 add up to exactly 7 (in a take permission: the card
  being taken is part of such a group). A game's own functions (2.11) are called the same way: `isSet(game.Taken)`.
- **Chance**: `random(1, 6)` is a whole number from 1 to 6, both ends included (a die); `.random` is one item of any list,
  `.random(3)` three different ones: `game.players.random`, `tables.Spots.where(s => s.Cell.count = 0).random.Cell` (a free cell).
  - Only where a formula is worked out **once**: a step's boxes, a variable's `initialValue`, a timer's time, and a function of
    the game used there. Every time the step runs it is drawn anew; in an `each` part once for every row.
  - **Never** in a condition, `availableWhen`, a permission, `which`, a card's look or `botGoal`: those are worked out again and
    again and it is an error there. Let a step keep it (Set Variable: `game.Roll` = `random(1, 6)`), then ask for `game.Roll`.
  - Two boxes are two draws: what is used twice (moved by the roll and shown in a message) is kept in a variable first.
  - An empty list has nothing to choose from (the step is skipped and the host told): ask first, `tables.Spots.any(s => s.Cell.count = 0)`.
  - **Never make a hidden shuffled pile of cards for chance** (a die, a random place, who begins). A deck people play with is
    still shuffled (Shuffle) and dealt.
- A choice copied into another choice keeps its name: Set Lead_Suit to `cell(17).top.suit` gives "Spades".
  A choice used as a number is its position (a card rank: Ace 1, Jack 11).

## 2.5 Rules

```json
{"description": "Bid 15", "finishFirst": true,
 "triggers": [{"id": -1}],
 "actions": [{"id": 6, "parameters": {"12": "7", "9": "15"}}]}
```

- A rule fires when **any** of its triggers matches. Event triggers: Game Start (0), buttons and player actions
  (negative ids; an action with picks fires once, when it is done), Card Moved (1). Condition (8, `{"id": 13, "value": "<formula>"}`) fires when its formula **becomes** true (On Change,
  the default) or after every action while true (Continuous, `{"id": 11, "value": "1"}`; rarely what you want).
- Card Moved (1): 1 from cell, 2 to cell, 0 how many cards moved at once (default 1; **0 = any number**, e.g. a
  hand-over of several cards). In its rule (and inner rules) `moved` = the cards that moved, a list:
  `moved.first.Cost`, `count(moved)`. Nowhere else.
- Variable (7): 19 variable, 17 players / 20 teams (whose; may be a formula like `game.Turn`), a comparison (7 =,
  8 <>, 5 <, 6 >), 11 behavior: 0 On Change (default), 1 Continuous, **2 Whenever it changes** (no comparison:
  after every action that leaves a new value). For a player's or team's variable, On Change and Whenever run the
  rule once per player (team, card) whose value changed, and the rule reads it as `changed` (`changed.Hand`). A rule must
  not change the value it watches (it would set itself off).
- A Seat Changes Hands (9): during the game a player left, came back, or a bot plays on for them; 48 only one of them
  (`left`, `back`, `bot`); `me` = that seat's player. Rarely needed: the game waits for that seat's turn and tells
  everyone what happened by itself (no message for it). Use it where all play at once (everyone not ready again).
- Timer Ends (12): 70 which timer: its time is over (2.15); `me` = the player it ran for.
- Timer Has Time Left (13): 70 which timer, 87 how much is left, 88 `percent` (of its time; left out: seconds); `me` as above.
- Inner rules (`{"rule": {...}}` in a rule's `"actions"`) are branches of that moment, checked where the list
  reaches them. They never wait for something later (rule 15).
- Game Start and buttons only start top-level rules, never inner ones.
- `"parameters"` maps parameter id → value (`{"12": "7", "9": "15"}`); the long form
  `[{"id": 12, "value": "7"}, …]` works too.
- `"finishFirst": true`: other rules wait until this rule (and its inner rules) have done all their actions.

Common actions (full list and every parameter in the catalog):

| action | id | key parameters |
|---|---|---|
| Move Cards | 2 | 1 from cell / 7 from cells (also Cards variables: 1 `game.Played`, 7 `game.Played, game.Taken`: those cards wherever they lie, all of them), 2 to cell / 8 to cells (also a Cell variable `game.Pile`, or `game.Played.first.cell`) (Card Count goes to **each**, in order: a deck that runs short leaves the last cells one short; count 0 with several to cells deals every card out evenly: 51 cards to 4 hands give 13, 13, 13, 12), 0 count (0 = all; or a formula such as `game.To_Draw`, where a result of 0 moves nothing), 23 which cards (a condition on each card: `this.rank = game.Asked_For`), 22 leave on top (that many top cards stay); who sees them there: 4 visible to (1 as the cell says, the default; 2 all players, 3 no players, 0 as before, 4 the player who did it, 5 their team), or in place of it 11 players (ids, names, or a formula such as `game.Dealer`) and 17 teams |
| Change Visibility | 14 | 5 cells or Cards variables (`game.Card`), 23 which cards, 4 visible to (2 all players, the default; 3 no players, 1 as the cell says, 4 the player who did it, 5 their team), or in place of it 11 players and 17 teams: who sees the cards changes, they don't move (flip a card; a peek = Change Visibility 4, Pause, Change Visibility 1; the others see that somebody looked, never the card: 36 `0` keeps it secret) |
| Swap Cards | 17 | 34 first, 35 second (a cell: its top card; or `game.Card`), 0 count: each takes the other's place |
| Shuffle | 3 | 5 cell |
| Sort Cards | 13 | 5 cells, 24 sort by (a formula per card: `this.suit`), 25 then by (for ties: `this.Strength`), 26 direction (0 low to high: lowest at the left of a fan, highest on top; 1 high to low) |
| Set Variable | 6 | 12 variable, 9 value or formula, 10 players, 13 teams; a card variable: 5 on cards, 23 which cards |
| Add To Variable | 7 | 12 variable, 9 amount (formula ok), 10 players, 13 teams; a card variable: 5 on cards, 23 which cards |
| Advance Variable | 8 | 12 variable (next turn / next phase / +1), 9 steps, 14 order (a Player list) |
| Show Message | 10 | 9 text (`{formula}` parts), 18 title, 19 style (0 toast, 1 banner (empty text clears it), 2 big title, 3 splash: big text in the middle for a moment, 4 speech bubble at a player's seat, 5 strip: one line right across the table for a moment), 30 said by (speech bubble only: a player's name, `me` or a formula like `game.Current`; empty = the player who pressed or moved; with nobody it is shown as a toast), 40 color, 41 icon, 42 sound (2.13) |
| Play Sound | 20 | 42 sound: a name (2.13); who hears it as in Show Message (left out: everyone) |
| Show Animation | 25 | 55 what (`arrow`, `pulse`, `screen_shake`, `in_front`), 56 on what, 51 from (2.14) |
| Pause | 11 | 20 seconds (players see the table before it changes) |
| Start Timer, Change Timer, Call a Vote | 30, 31, 32 | clocks and votes: 2.15 |
| End Game | 12 | 18 title, 9 text: the win card. Who won, one of: 45 players (ids, `me`, or a formula giving players: `game.Winner`, `game.players.where(p => p.Score = max(game.players.Score))`), 46 teams, 47 `draw` or `nobody`. 59 what fills the screen: left out, confetti for who won and a calm light for the others; `fireworks`, `calm`, `none` |

**How cards move is done for you** (deal, draw, take a trick, shuffle, turn): write nothing for it. Where the user asks
for more, or one moment deserves it, Move Cards takes looks: 31 leaves (2 fades, 3 burns, 4 shatters), 32 travels (2 the
first card picks up the others: a capture, 3 all shown big first: a reveal), 33 lands (2 slams down, 3 appears), 42 sound
(`slam_2`: heard at the slam, else at the fire or the break, else as it lands; Swap Cards takes 42 too). Looks never
change the rules; one or two such moments in a game, not every move. Setting 90 on any step of the cards is its animation
(1 normal, 2 fast, 3 glow, 6 glide, 4 none: instant; left out: as the whole game, 2.13). **At the same time**: steps play one after
another; a block `{"atOnce": true, "actions": [...]}` plays its steps together, and `"atOnce": true` on a block with
`"each"` plays all its rows together (everybody passes cards at once). The rules still run top to bottom, so a step in
it can't take a card that an earlier step in it is only bringing.

## 2.6 Buttons and player actions

```json
{"id": -1, "name": "Bid 15", "description": "Promise 15 points", "visibleTo": [-1, -2, -3, -4],
 "shownWhen": "game.Phase = Bidding", "availableWhen": "game.Turn = me and game.High_Bid < 15", "whenUnavailable": 0}
```

- `shownWhen` (optional): the button exists only while true (left out: always). `availableWhen`: usable while true (left out: at any time, also out of turn); otherwise greyed
  out (`whenUnavailable` 0) or hidden (1).
- `"botsPress": 1` (optional, buttons and player actions): test bots press it only when they can do nothing else. Without
  it they press it at random, also while they still have moves. Decide it for every button: **1 when pressing early only
  gives up moves the player could still make** (End Turn, Done, Pass, a Draw there even with a card to play), else parts
  of the game are never tested and test games may not end. **Not when stopping early is a real choice** (Stand, Fold, Knock).
- Hand moves are for single cards a player chooses; buttons are for choices and bulk work (bid, pass, pick trump,
  deal). Keep to 3-8 buttons, at most 20.

**Asking a player during play: the Ask action (15).** For a choice in the middle of a turn (a colour after a
wild card, a trump, a bid), one Ask replaces a row of buttons. The rules stop at Ask until the answer comes, then
carry on with the next action, so the rule reads in order:

```json
{"id": 15, "parameters": [{"id": 12, "value": "6"}, {"id": 16, "value": "game.Turn"},
                          {"id": 27, "value": "Choose the new colour"}]}
```

Parameters: 12 the variable (Number, Yes/No, Choice or Player; a number's `choices` or `min`/`max` limit the
answer), 16 who answers (a player formula; empty = the player who pressed or moved), or 29 `"every"` instead of
16 for a per-player variable (each answers their own: a secret bid, a vote), 27 the question, 28 the default
(what is shown picked and what bots answer). Nobody plays while the rules wait.

**Choose one of these cards**: 12 a Cards variable of the game and 58 the cards (cells, Cards variables or a formula
giving cards: `me.Hand`, `"4, 7"`, `game.Drawn`). They come up big, one tap takes one, and the variable holds it:
`{"id": 15, "parameters": {"12": "8", "58": "row.Other", "16": "me", "27": "Who burns?"}}`, then steps use `game.Chosen`.
Cards that lie face down to the player show their backs, unless 11 names the players who see their faces for this
question; from a face-up pile the player sees every card, the others its top one. No cards there: nobody is asked and the variable is empty. 28 empty: the first of them is the default. Don't use the variable of a pick for it.

**A way back**: 60 `"yes"` gives the question a Back button, for a player who pressed a button and changes their mind: the
table is as before the button, and it is still their move; from a second question it leads to the one before. It shows only
while nobody could have seen anything of it: put the questions first, before every step that moves, shows, says or
shuffles something. Not with 29 `"every"`. Never build a "cancel" choice or button for this.

**A round's scores the table waits on.** To show a result and go on only when every player has read it, Ask every
player (29 `"every"`) a per-player Choice variable with ONE option, e.g. `Continue` (`"type": 2, "scope": 1,
"initialValue": "1", "options": [{"id": 1, "name": "Continue"}]`, not shown to players), with the scores as the
question: a one-option question shows only a button named after the option. Message, question and End Game texts may have
several lines (`\n`; the first line of a question is its heading) and `**bold**` words; nothing else is formatted:

```json
{"id": 15, "parameters": [{"id": 12, "value": "12"}, {"id": 29, "value": "every"},
  {"id": 27, "value": "**Round {game.Round}**\n**North**: +{North.Round_Points}\n**South**: +{South.Round_Points}"}]}
```

**A player action** is a button that asks for cards before its rules run. The player picks, nothing happens in
the game meanwhile (nobody else sees the picks), and its rules run once when it is done. **Each pick fills a
variable** (type 5 Cards, or 6 Cell to pick a cell), and that name is how everything reads the pick:

```json
"variables": [{"id": 15, "name": "Chosen", "type": 5, "scope": 0, "visibility": {"audiences": []}}]

{"id": -5, "name": "Pass 3 cards", "visibleTo": [-1], "availableWhen": "game.Phase = Passing and me.Passed = 0",
 "startsWith": 1,
 "picks": [{"variable": 15, "from": [43], "min": 3, "max": 3, "prompt": "Pick 3 cards to pass"}],
 "alwaysConfirm": true}
```

Its rule: Move Cards from `game.Chosen` to the pass cell.

- `startsWith`: 0 a button (default; pressing it starts the picking), 1 a click on a card or a cell, 2 a double click
  on a card (1 and 2 show no button). The first pick is what is clicked: cards, or for 1 also a cell (a type 6 variable).
  A cell is clicked on its empty part, when it is empty, or on a card there that starts no action itself: a card's own
  action always comes first. So "a click beside the target is a miss" is a second action that picks the cell.
- **"Double-click a card and it goes straight to its place"** is a player action with `startsWith` 2, one pick
  (`max` 1) and a rule that moves `game.Picked` there. Tapping the card and then its destination is the ordinary
  hand move (2.7). Give both when the user asks for both; they then never clash. Double-clicking is not built in:
  each destination is its own such action. When two double-click actions could start on the same card at the
  same moment, the first in the list starts and the player is not asked: make their `availableWhen` never true
  together (`game.Phase = Offering and game.Offerer = me` for one, a different phase for the other).
- A pick: `variable` (**required**: the id of a Cards variable, or of a Cell variable to pick one cell; every
  pick of an action its own); `from` cells (leave out = any cell; a cell the player sees only as backs works
  too: the card at the clicked place is picked, e.g. a double click takes a hidden card from a neighbour's hand);
  `which` a condition for each card, where
  `this` is the card being clicked (`this.suit = game.Played.first.suit`); `min` (default 1) and `max` (default 1,
  **0 = any number**); `prompt` the text the player reads (`{formula}` parts are filled in);
  `reason` a few words for a tapped card `which` refuses; `glow` (default
  true) shows which cards can be picked, `false` leaves finding them to the player.
- `readyWhen` (optional): a formula over the picks, e.g. `game.Taken.sum(c => c.rank) = game.Played.first.rank`. The action can
  only be done while it is true. Without it the action is ready when every pick has its minimum.
- **When it finishes.** By itself when its last pick is full, or when `readyWhen` is filled in and holds.
  Otherwise the player presses a confirm button once every pick has its minimum (so a last pick with `max` 0
  and no `readyWhen` always ends with confirm). `"alwaysConfirm": true`: always the confirm button. Clicking a
  picked card takes it back.
- `keys` (optional, buttons and player actions): keys that do it on a computer, for games of speed or direction or when
  the user asks: `"keys": [{"key": "Space"}]`. A key is Space, Enter, Up, Down, Left, Right, a letter or a digit; F and Esc
  are the play screen's. On a button it presses the button. On a click or double-click action it taps the first card the
  action takes, and `taps` says in which cells it looks, in that order (numbers, or text such as `"me.Hand"`):
  `"keys": [{"key": "Up", "taps": [8]}, {"key": "Left", "taps": [12]}]` steers with **one** action, never one action per key.
  Two actions may have the same key: a press does the first in the list that can be done now (Space = Ready, then Space = play).
  A key does only what a click could do, and a phone has none: the game must play fully without them. Players see each key on
  the button or in the first cell it taps; `"hideKeys": true` leaves the ones in cells out when the table shows them already.
  With `each`, a key can come from the row: `{"key": "{row.Key}"}`.
- **One action with `"each": "Seats"`** when the cells differ (each seat picks from its own hand):
  `"visibleTo": ["row.Player"]`, `"from": ["row.Hand"]`. The seats' actions share the same variables, safely: each
  player picks on their own (several may be picking at once, nobody sees or disturbs another's picks) and an
  action's variables are filled only when it finishes, one action at a time. `availableWhen` cannot read picks (they are
  empty there); `which`, `prompt`, `readyWhen` and the action's rules can.
- Rules: Move Cards from `game.Played` (parameter 1) or `game.Played, game.Taken` (parameter 7); two picked cards
  change places with Swap Cards (34 `game.Card`, 35 `game.Other`); cards to a picked cell: To `game.Pile`. A pick's
  variable reads as the pick until the action's rules (and the rules they set off) have finished, then it is
  empty again. To keep cards for later a rule copies them: Set Variable `Led` (another Cards variable) to
  `game.Played`. Never Set Variable on a pick's own variable in its action's rules.
- **Clicks on the same card.** A click action (click a card, then a second one: a pair) and a double-click action
  (a card straight to its place) on the same card **don't clash**: a quick second click on the same card starts
  the double-click action instead. What clashes is two things that both start with **one** click on the same
  card: a click action and moving that card by hand (click it, then click where it goes), or two click
  actions. Every click on such a card then shows a small menu asking which. To avoid it, start one of them with a
  double click (`startsWith` 2), or deny taking from those cells by hand (2.7).
- **Only one possible move: the game can make it.** When a player has exactly one move and nothing about it is a
  choice (their only card to offer, the only card left to play), a rule may do it for them: one click less, and the
  game cannot go on without it. Not a law: keep it a player's move when WHEN to make it is part of the game (a game
  of timing like In Sync) or the move itself matters for another reason.
- **"Doesn't matter"**: when the user says a detail doesn't matter, build it the simplest, least error-prone way.
- **When a request asks for two things that clash, tell the user and ask** which way they want (keep the menu,
  or move those cards by double click only). Never drop or narrow one of them yourself to avoid the clash (pairs
  "at any time" must stay at any time).
- How strict a game is, is up to `which`: any card that still fits lets players go wrong (they take a card back
  with another click); `adds()` in `which` lets them pick only cards that lead somewhere (it leaves the cards
  already picked out).

## 2.7 Permissions

```json
{"effect": 0, "playerIds": [-1], "teamIds": [], "cells": [43], "direction": 0, "visibilities": [],
 "when": "game.Phase = Playing and game.Turn = me", "description": "Seat 1: play from this hand cell"}
```

- effect 0 allow, 1 deny; direction 0 take from, 1 drop onto, 2 both.
- **`"visibilities": [1]` on every line that covers dropping**: the card lies as the cell shows it and the player is
  asked nothing. Empty, the player may choose for each card who sees it, also face down on a pile everyone sees.
  2 face up, 3 face down, 4 only the player who moved it, 5 their side; several numbers = the player chooses.
- **`"reason": "Follow suit"`** on a take entry (one with a `when`, or a deny): a card it refuses shakes when tapped
  and says these words; `{formula}` parts are filled in (`Play {game.Lead_Suit}`). Two to five words.
- A move needs a take entry for the source **and** a drop entry for the target.
- A broken `when` formula counts as false and is reported to the host.
- In `when`, **`this`** is the card being checked: in a take entry, `this.suit`, `this.rank`, `this.Strength`
  are those of **the card being taken** (any card of a `"take": "any"` hand), so one entry for the hand lets each card
  through on its own merits; **`here`** is the cell, `here.cards.count` its count.
- Move Cards' **which cards** (23) uses `this` the same way, card by card: `cell(43).cards.count(c => c.rank = this.rank) = 4` moves every
  card of which the hand holds all four (a book). It is **decided before any card leaves**: every card that
  matches when the action starts can move (up to Card Count, from the top down), even when moving one changes a
  count the condition reads.
- **Pairs by rank** (Old Maid and the like), H being the hand: Card Count 0 with
  `cell(H).cards.count(c => c.rank = this.rank) = 2 or cell(H).cards.count(c => c.rank = this.rank) = 4` throws every pair and four of a kind at once. **Three of
  a kind (throw two, keep one)**: first Sort Cards on H by `this.rank` (the same ranks lie together), then a
  Move Cards with Card Count 2 and `cell(H).cards.count(c => c.rank = this.rank) = 3`, written as many times as a hand can hold three of a
  kind (5 for 13 cards): each takes the top two of one such rank, which then holds 1 and no longer matches. When
  one card comes in at a time (a draw), only a pair can form: the first action is enough.

---

## 2.8 Cards of the game's own (only when it isn't played with Ace to King)

Every card has a Rank, a Suit and a Color. A game with other cards renames them and lists its own choices in
`cardColumns`. Leave `cardColumns` out for a standard deck.

```json
"cardColumns": {
  "rank": {"name": "Number", "options": [
    {"id": 101, "name": "0", "number": 0}, {"id": 102, "name": "1", "number": 1},
    {"id": 111, "name": "Skip", "number": 20}, {"id": 114, "name": "Wild", "number": 50}]},
  "suit": {"name": "Colour", "options": [
    {"id": 101, "name": "Crimson"}, {"id": 102, "name": "Gold"}, {"id": 5, "name": "No colour"}]},
  "color": {"off": true}
},
"startingDeck": [{"value": 102, "suit": 101}, {"value": 111, "suit": 102}, {"value": 114, "suit": 5, "name": "Wild"}]
```

- `options` is the **whole** list of choices, in order. Choices of the game's own get ids **from 101**. Standard
  ids keep their meaning and may be kept or renamed: rank 1-13 Ace to King, 14 Joker; suit 1-4, and **5 = no suit**
  (keep 5 when some cards have no suit, like a Wild).
- A deck card's `value` is a rank id and its `suit` a suit id. Its name is "Skip of Gold" (just "Wild" with suit 5);
  give `"name"` for another one ("Gold Skip").
- `number` is what a choice counts as in formulas and when sorting. Compare with a **number** to use it
  (`this.rank <= 9` = a number card), with a **name** to mean that choice (`cell(16).top.rank = Skip`).
- Formulas, permissions and Sort Cards use the game's names for the choices, after the same dots (`rank`, `suit`): `this.suit = game.Current_Colour`,
  `this.rank = cell(16).top.rank`, `cell(43).cards.count(c => c.suit = Gold)`, `cell(43).cards.count(c => c.rank = Skip)`.
- `"off": true` switches one off (no formula may use it). Anything else a card has is a card variable (2.3).
- A variable that holds a colour is a Choice with the same names: Set Current_Colour to `cell(16).top.suit`.
- Never write `face` or a picture: the creator adds pictures in the builder; a card without one shows its name. What is
  **behind** the cards you may set (only a look): `"pictures": {"behind": "none"}` takes the cards away, so only what
  they show lies on the table (bubbles, coins, spirits); a color like `"#fdf3d8"` is a card in that color. One card for itself:
  `"behind": "none"` on that deck card, or `"card"` for a usual card in such a game. `"pictures": {"back": "none"}` hides
  face-down cards completely: nobody sees that one lies there. On a pile the picture under a card with nothing behind it shows
  through (a chess piece on its square's card). If only one picture of a pile should be seen, keep the others in another cell,
  or face down with `"back": "none"`. `"pictures": {"showName": false}` keeps the names off the cards:
  rules and messages still use them, the cards show only their picture and their values. One card for itself:
  `"showName": false` (or `true`) on that deck card. A card without a picture then needs a value on it (`cardShows`), or
  nobody sees what it is. Leave all of this out unless the creator's idea asks for it.
- Standard cards that count differently: a card variable with exceptions (2.3: Strength with Ace 14, Points)
  is the usual way and leaves Rank as it is. Give Rank itself other numbers only when the whole game reads a rank
  as another number (Chkobba: Queen 8, Jack 9, King 10): list the deck's ranks under `"rank"` with their standard
  ids and a `number` each (no `name` for the column, nothing for suit and color), and read `rank` everywhere.

## 2.9 Other ways to play (variants)

One game can hold several ways to play it: Hearts for 4 and Hearts for 3, a short game and a long one, a 2x1 and a
2x2 team game. The players pick the way in the lobby. Only write one when the user asks for it, and only for a game
that already works.

Which tool for which wish:
- **A switch or a number** (play to 11 or 21, with or without Jokers scoring, easy or hard): an **option at the
  start** (2.3: a game variable with `"askAtStart": true`), read by the rules. One game, no variant.
- **Another shape** (other rules, another board, another number of players or teams, other cards): a **variant**.
- Don't mix them up: three variants that differ only in a target score are one option; a 3-player game is never
  an option.

How to write a variant: never a second full game. Your instructions ("Another way to play") give the three
steps: a ```plan block, board commands when the board changes, then only the changes. An example on a 2-player
game with hands in cells 0 and 5 on a 3x2 board, asked for 3 players:

```plan
Way: For 3 players
Players: 3 (Seat 3 is new)
Board: 3 wide, 3 high (one more row for the new hand)
Cells: nothing moves; cell 8 is Seat 3's hand
Rules: the deal gives 3 hands; "Next player" goes round 3 seats
Same: the pile, scoring, the end
```
```commands
[{"do": "size", "width": 3, "height": 3}]
```

The engine answers with the game on the new board. Then:

```json
{ "variantName": "For 3 players", "variantDescription": "Three hands, 17 cards each.",
  "changes": {
    "players": [{ "id": -3, "role": "Seat 3", "description": "Third player", "perspective": 2 }],
    "grid": { "8": { "label": "Seat 3 hand", "visibility": 4, "visibleTo": [-3], "layout": "fan" } },
    "rules": [
      { "id": 1, "actions": [{ "id": 3, "parameters": { "1": "2", "7": "0,5,8", "4": "17" } }] },
      { "id": 9, "after": 4, "description": "Seat 3 played: next is Seat 1",
        "triggers": [{ "id": 8, "parameters": { "13": "game.Turn = \"Seat 3\"" } }], "actions": [ ... ] },
      { "id": 6, "remove": true }
    ] } }
```

- A part you do not mention stays exactly as the game has it. Write only the fields that change.
- How the changes merge: lists whose parts have an `id` (players, variables, buttons, rules and inner rules,
  permission lines, tests, tables and their rows) part by part: the id and only the fields that change; a new
  id adds a part; `{"id": 4, "remove": true}` takes one out (a rule with its inner rules). A rule's `"actions"`
  in a change replace its whole list: keep an inner rule as the game has it with `{"rule": {"id": 12}}`, and change
  only some fields of an inner rule with `"rules": [{"id": 12, ...}]` in its rule's change. An empty list
  (`"entries": []`) takes every part of it out. Everything else field by field. A grid cell too:
  giving a cell the game marks not used a label or a visibility makes it used; write `{"unused": true}` for a
  cell the variant stops using. A group key in CURRENT GAME (`"0-6": {"unused": true}`) covers every cell in it,
  and a cell you name alone wins over it. Cell numbers are those of the board as it is now (after your board
  commands).
- Keep the game's board where you can: put new cells (a new seat's hand, an offer slot) on squares it does not
  use, and keep its hands and merged areas where they are. Moving or reshaping a merged area means working out
  every square it covered before and after: do it only when nothing else fits, and decide it in the plan.
- When the game gets a seat, look at every rule, button, permission and test that lists the hands or the
  players and change each one that must know the new seat; count them in your plan.
- Variables the rules of both ways read keep their names and ids.
- The variant must work as a whole game by itself: its own deal, its own end, every seat with its cells.
- One variant per reply. Never put `"variants"` in a game yourself.

The same `"changes"` form, without `"variantName"`, is how you change a game that comes from the app's builder
(its rules carry an `"id"`): `{ "changes": { "rules": [{ "id": 6, "description": "..." }] } }`. Never send such a
game back whole.

**Renaming and copying** (a game from the builder). To give a variable, function, table, column, choice, player or
side another name, or to copy a variable or function, never rewrite the places that use it yourself. Send a
` ```commands ` list first and stop; the engine renames it in every formula and setting (and in the game's other
ways to play), then sends CURRENT GAME again with the new names:

```commands
[{"do": "rename", "kind": "variable", "from": "Bid", "to": "Contract"},
 {"do": "rename", "kind": "choice", "of": "Phase", "from": "Bidding", "to": "Calling"},
 {"do": "rename", "kind": "column", "of": "Seats", "from": "Hand", "to": "Cards"},
 {"do": "duplicate", "kind": "function", "from": "points", "to": "points_2"}]
```

`"of"` is a column's table or a choice's variable. A function's name is one word. Board commands and these may
share the one list. Then write only the changes still left, with the new names.

## 2.10 Tables: write a rule once for every seat

When every seat has the same things (a hand, a spot on the table, a pile of won cards), **do not write one rule,
button and permission line per seat.** Put the seats in a table and write each of them once.

```json
"tables": [{
  "id": 1, "name": "Seats", "key": "Player",
  "columns": [
    {"name": "Player", "type": "player"},
    {"name": "Hand", "type": "cell"}, {"name": "Spot", "type": "cell"}, {"name": "Won", "type": "cell"},
    {"name": "Power", "type": "number", "formula": "row.Spot.top.Strength * (row.Spot.top.suit = game.Lead_Suit)"}
  ],
  "rows": [
    {"id": 1, "Player": "South", "Hand": 43, "Spot": 31, "Won": 42},
    {"id": 2, "Player": "West",  "Hand": 7,  "Spot": 23, "Won": 0},
    {"id": 3, "Player": "North", "Hand": 1,  "Spot": 17, "Won": 6},
    {"id": 4, "Player": "East",  "Hand": 13, "Spot": 25, "Won": 48}
  ]
}]
```

- Column types: `number`, `yesNo`, `text`, `player`, `players`, `team`, `cell`, `cells`, `choice`, `variable`
  (a choice column adds `"of"`: a Choice variable's name, `Rank` or `Suit`). A list type holds several: `"16, 18"`.
- **A `variable` column names one variable per row, so one step changes each row's own** (never one inner rule per
  variable): `{"name": "Damage", "type": "variable", "of": "game number"}` (`"of"`: whose, `game`/`player`/`side`/`card`,
  and what it holds, `number`/`yesNo`/`choice`/`player`/`players`/`cards`/`cell`), cells `"Damage_Left"`, `"Damage_Right"`.
  In a block `{"each": "Lanes", "as": "lane", ...}`, Set / Add To / Advance Variable take `"12": "lane.Damage"` and
  change that row's variable. Read, `lane.Damage` is its value; a player's or side's needs whose: `lane.Hurt.of(lane.Player)`.
- A cell holds a fixed value (`43`, `"South"`), a variable of that type (`"game.Dealer"`) or a formula. A column
  with `"formula"` is worked out for every row each time it is read; a row may still give its own value.
  A formula may name the row's other columns (`row.Spot`) and anything else a formula can read.
- **Rules never write into a table.** What changes while playing is a variable (a cell may point at one).
- `"key"` is the column a row is found by. A column may share its name with a game variable; every other name is unique (checklist 10).

**`"each": "Seats"`** on a rule, a button, a permission line or a test, and inside a rule's list on a block of
steps and inner rules (`{"each": "Seats", "where": "row.Player <> game.Turn", "actions": [...]}`): it is written
once and runs once per row. Inside it, a column's name is that row's value. A step there that sets or adds to a
player's (or side's) variable names whose with For players `row.Player` (For teams `row.Team`): left empty it changes
everyone's value once per row.

```json
{"description": "Plays a card", "each": "Seats",
 "triggers": [{"id": 1, "parameters": {"2": "row.Spot"}}],
 "actions": [{"id": 8, "parameters": {"12": "2"}}]}
```
```json
{"id": -1, "name": "Pass 3 cards", "each": "Seats", "visibleTo": ["row.Player"],
 "availableWhen": "game.Phase = Passing and cards(row.Give) = 0",
 "picks": [{"variable": 15, "from": ["row.Hand"], "min": 3, "max": 3}]}
```
```json
{"effect": 0, "each": "Seats", "playerIds": ["row.Player"], "cells": ["row.Hand"], "direction": 0,
 "when": "game.Turn = me"}
```

Reading a table in a formula (the same way a per-player variable is read):

| written | means |
|---|---|
| `row.Hand` inside a part with `"each"` (or in the table's own formula) | this row's Hand |
| `row.next.Hand`, `row.previous.Hand`, `row.next(2).Hand` | the Hand of the row after / before this one (round the table), 2 rows on |
| `tables.Seats.Hand` | every row's Hand (a list), anywhere: `cards(tables.Seats.Hand)`, `max(tables.Seats.Power)` |
| `me.Hand`, `South.Hand`, `game.Turn.Hand` | the Hand in the row whose key is the player acting, South, the player in the variable Turn |
| `tables.Seats.at(1).Hand` | the Hand of row 2 (rows count from 0) |
| `tables.Seats.find(Power = max(tables.Seats.Power)).Player` | the Player of the one row whose Power is the highest (nothing if none; more than one is a mistake) |
| `tables.Seats.find(Hand = this.cell).Player` | who holds this card (the row found by its Hand) |
| `tables.Lanes.where(Player = me)` | the rows of Lanes whose Player is me (a list); several names together: `find(Player = me, Lane = 2)` |

  What comes before the dot is a player (`me`, a name, a Player variable such as `game.Target`) or `tables.Seats`:
  `game.Target.Hand`, never a formula in brackets. In a part with `"each"`, another column of the row is `row.Score`.

- One button with `"each"` is one button per row, each seen by its own player; a rule triggered by that button
  (`{"id": -1}`) with the same `"each"` runs for the row of the player who used it.
- Without `"each"`, one permission line can still cover everybody's own cells:
  `{"playerIds": [], "cells": ["me.Hand"]}`. Lists (`visibleTo`, a pick's `from`, `playerIds`, `teamIds`,
  `cells`) may mix numbers and such texts.
- Card Moved's from and to cell, and a step's players (10) and teams (13), take a column or a formula too.
- Several columns go together wherever cells go: `cards(tables.Seats.Hand) + cards(tables.Seats.Offer)` counts every hand and every offer cell,
  Move Cards from `tables.Seats.Hand, tables.Seats.Offer` gathers them. Never type out the cell numbers a table holds.
- Use a table only for what repeats per row. Turn_order, phases, scores stay ordinary variables.

**How many play:** `players()` and `teams()` are numbers in any formula (`52 / players()`). A choice of a Choice
variable may count as such a formula instead of a number: `{"id": 4, "name": "Full_climb", "formula": "100 / players()"}`.

## 2.11 A game's own functions (optional)

When the same question is asked in several places (is this a set, what is this hand worth), write it once as a
function and ask it by name. `"functions"` is a list beside `variables` and `tables`:

```json
"functions": [
  {"id": 1, "name": "isSet", "description": "3 or 4 cards of one rank, every suit once",
   "inputs": [{"name": "cards", "type": "list of card"}],    "formula": "cards.count >= 3 and cards.all(c => c.rank = cards.first.rank) and cards.distinct(c => c.suit).count = cards.count"},
  {"id": 2, "name": "points", "description": "What the cards are worth",
   "inputs": [{"name": "cards", "type": "list of card"}],    "with": [{"name": "faces", "formula": "cards.count(c => c.rank >= Jack)"}],
   "formula": "cards.sum(c => c.rank) + 5 * faces"}
]
```

- Called like a built-in function anywhere a formula goes: `isSet(game.Taken)`, `points(me.Hand.cards) >= 51`,
  `isSet(cell(20).cards)` in a permission, and as what cards are sorted by: with a function
  `high(card)` (the Ace on top), Sort Cards' Sort By `high(this)`, a list `me.Hand.cards.sort(c => high(c))`.
- **Types** of inputs: `number`, `yesNo`, `text`, `player`, `team`, `cell`, `card`, `choice of Suit` (or of Rank,
  or of a Choice variable), and `list of` any of them (`list of card`, `list of player`). Every input says its
  type. The answer has none to write: the engine works it out from the formula (isSet gives yes/no).
- Inside, the formula reads its inputs by name (`cards.count`), the game's variables, and other functions (a
  function may call itself, with `if` to stop). It does not read `me`, `this` or `here`: pass them in.
  `with` gives a name to a part worked out first, read by the names below it and the formula.
- A function changes nothing; one name each, one word (letters, digits and `_`).

## 2.12 Values on the cards (when cards have health, attack, a cost, a counter...)

`"cardShows"`, a list beside `variables`, draws card variables on the cards, wherever their faces are seen: on every card,
or only on the ones you name. A change is seen as it happens: the heart empties, "-2" floats off. Looks only: rules never
read it.

```json
"cardShows": [
  {"id": 1, "value": "this.Health", "look": "liquid", "shape": "heart"},
  {"id": 2, "value": "this.Attack + drummers(this)", "name": "Attack", "normal": "this.Attack", "look": "badge", "shape": "sword",
   "at": "bottom left", "colors": ["#ffd166", "#ffd166", "#ffd166"], "cards": ["Archer", "Knight"]},
  {"id": 3, "value": "this.Cost", "look": "badge", "shape": "gem", "at": "top left", "higher": "bad"},
  {"id": 4, "value": "this.Asleep", "look": "badge", "shape": "circle", "icon": "moon", "at": "top right"}
]
```

- **value**: a card variable or a formula about the card (`this`); everyone reads the same, so no `me`. When a rule
  counts with a worked-out number, show that same formula with a `name`: card and rule can't disagree.
- Its variables must be visible to everyone (`"visibility": {"audiences": [0]}`). A Yes/No shows its icon while it is
  Yes, a Choice its word (look `tab`, `flag`, `pill` or `badge`).
- `normal`: what it normally is (left out: what the card started with); above it the number turns green, below it red.
  `"higher": "bad"` for a cost, where more is worse. `full`: what a full bar stands for (left out: the variable's
  `max`, else normal); `empty` when a bar doesn't start at 0.
- **`cards`**: when only some cards have it (a Healer never attacks), their names as in the deck (`7 of Hearts` for a card
  without a name of its own); it counts for every copy. Left out: every card. One variable may look different on two kinds of
  cards: one entry each, with its `cards`.
- `"when": "not normal"` or a condition (`"this.Shield > 0"`) shows it only then: for what changes in play (which cards
  have it at all is `cards`).
- **At most four on one card, each at its own place** (`at`: top left, top, top right, left, center, right, bottom left,
  bottom, bottom right), the most important first: a small card shows only the first two. In a fanned hand only the left side is free.
- **Looks**: health `liquid` with shape `heart`, `bar` or `icons`; attack `badge` with shape `sword`; cost `badge` with
  shape `gem`; points `badge` with shape `star`; a counter `ring`; turns left `hourglass`; a word `tab`; the whole card
  `cracks`, `burnt`, `frozen` (nothing at full, all of it at empty). A look comes with a place, colors and effects that
  suit it: leave out the rest. `down` and `up` (at most three each) are its effects: `float`, `shake`, `hit`, `slash`,
  `glow`, `shine`, `bandage`. The user picks others in the builder.

**How a card is, for as long as something is true** (frozen, poisoned, turned sideways because it was used): the same list,
a look of its own that needs no value, only `when`. Rules change the variable, the look comes, stays and goes by itself:
never a step that shows it or takes it away. Players may see its variables too, and it takes `cards` too. At most six on a
card, besides the four values.

```json
{"id": 5, "look": "iced", "when": "this.Frozen > 0"}, {"id": 6, "look": "sideways", "when": "this.Used"}
```

`iced`, `poisoned`, `burning`, `asleep`, `shielded`, `sideways` (lies on its side: used this turn).

## 2.13 The look and the sounds (optional: when the user asks, or the game's story calls for it)

```json
"appearance": {"theme": "felt", "table": "#27465c", "sounds": {"card.shuffle": "waves", "game.end": "none"}, "music": "sea_song",
  "animations": {"card.deal": "at_once", "card.value": "none"}}
```

- **table**: `green-felt`, `blue-felt`, `walnut`, `midnight`, or any color `#rrggbb`: what is written on the table stays
  readable by itself. `theme`: `felt`, `arcade`, `paper`. A player who picked a table keeps their own.
- **Big card**: a card the mouse rests on, or a finger holds, is shown big. `"cardZoom": false` switches that off for the
  game: right for a board game with pieces or pictures and for a game of speed, where the big card only hides the board. Leave
  it out in a game whose cards have words or values to read.
- **Sounds and music are files, and you can't make a file** (never write `files`). Use the app's sounds by their names
  (`coin`, `bell`, `drum`, `win`, `fire_1`, `glass_1`, `slam_1`, ...: all in the catalog), or name one that isn't there yet by what it is (`thunder`, `sea_song`): the user adds the file under
  that name on the page Look & sound, and until then the app's usual sound is heard. Tell the user which names wait.
- `sounds` replaces what the app plays by itself (a card lands, your turn, ...; the names are in the catalog); `none` is
  silence. Leave it out unless the user wants other sounds there. Also `card.deal`, `card.turn`, `card.sort`, `card.value`.
- **How the whole game shows what its cards do**: `animations`, left out: the app's way. `none` is instant: the cards are
  simply there and nothing waits for them; `fast` takes half the time. Both for `card.move`, `card.deal`, `card.swap`,
  `card.shuffle`, `card.turn`, `card.sort`, `card.value` (a number on a card changes). More: `card.move` `glow` (there at
  once, lit up for a moment), `glide`, `slams_down`, `fades`; `card.deal` `at_once`; `card.value` `no_waiting` (it counts while the
  game goes on). Leave it out unless the user asks for a quick or quiet table, or a **board of many cells** is laid out
  card by card or many pieces step on every turn (a snake, falling blocks): then `"card.deal": "at_once"`,
  `"card.move": "none"` or `"glow"`. One step another way than the game: its setting 90.
- **`"card.move": "glide"`: smooth steps of a game that goes on by itself** (2.15). The card slides to its new cell at an even
  speed for as long as the timer runs that moved it, and goes on from there without a stop. Nothing waits: the rules, the
  timer and taps see it in the new cell at once. It is one card that moves on, so move that same card from cell to cell;
  don't take it away and put another one there. A tap still counts for the card when a timer has moved it on meanwhile, if
  the pick's `from` has the new cell too: list every cell it passes.
- **A sound marks a moment** (a won round, a lost life): Play Sound (20), or a message's own (42; `none` keeps it quiet).
  Cards that move, slam down or shatter and messages are heard already.
- A message's color (40, `#c0392b`) is its edge and its drawing; the words stay readable. Its icon (41) is one of the
  catalog's names (`skull`). Left out, each has its usual one.
- **A sound, an icon or a color may be a formula** that gives a name: `if(me.Score >= 10, win, coin)`,
  `if(me.Lives = 0, skull, none)`, or a Choice variable whose choices are such names (`game.Weather`).

## 2.14 Effects: an attack, a fireball, a heal (when cards fight or help each other, or the user asks for animations)

**Set Variable and Add To Variable take an effect** (50): what the change looks like. The number changes at the moment of
contact, on a card or on a player's score. Only looks: rules and values are the same without it.

```json
{"id": 7, "parameters": {"12": "3", "5": "game.Target", "9": "0 - game.Attacker.first.Power", "50": "attack", "51": "game.Attacker"}}
```

- **50 effect**: `attack` (the card runs into its target), `projectile` (something flies there), `hit` (struck where it
  lies), `area` (a wave over all of them at once), `heal`. `attack` and `projectile` need 51, where they come from: a Cards
  variable, a cell or a player.
- Optional: 52 how it ends (`hits`, `blocked`, `stopped`), 53 words read at the contact (`Blocked`, `{amount}`), 40 color,
  42 sound (it has a fitting one), 54 speed (`slow`, `fast`). **A blocked attack still changes the number**: the rule
  adds 0 then.
- **Several results of one blow** (the target loses 4, the attacker 1) go in one `"atOnce": true` block: they change at
  the same contact.
- **Show Animation** (25) shows something while no value changes: 55 `arrow` (51 from, 56 to), `pulse` (look here),
  `screen_shake`, or `in_front`: the cards of 56 come up big over the dark table and stay until a step moves them (a card
  that is turned over and then does what it says). 11: players who get to see its face (also for a card from under
  the top of a pile).
- **An effect of the game's own** is made of one of these, with a name; every step that names it changes with it:
  `"effects": {"fireball": {"name": "Fireball", "looks": "projectile", "color": "#ff6a00", "sound": "whoosh"}}`, then
  `"50": "fireball"`. `text` and `speed` work there too.
- An effect is for the moments that count, not for every point that is added. For a card that stays frozen or poisoned
  write no effect that is taken away later: that is a state (2.12).

## 2.15 Time and votes (optional: when the user asks for a time limit, a fast game, a vote)

A **timer** is a clock on the table. It only counts down; rules start it, and a rule says what its end does (or a moment before it).

```json
"timers": [{"id": 1, "name": "Turn_Clock", "time": "30"},
           {"id": 2, "name": "Time_Bank", "time": "300", "each": true}],
"rules": [
  {"description": "The clock goes to the player whose turn it is",
   "triggers": [{"id": 0}, {"id": 7, "parameters": {"19": "1", "11": "2"}}],
   "actions": [{"id": 30, "parameters": {"70": "1", "16": "game.Turn"}}]},
  {"description": "Time is over: the turn passes",
   "triggers": [{"id": 12, "parameters": {"70": "1"}}],
   "actions": [{"id": 10, "parameters": {"9": "{me.name} ran out of time"}}, {"id": 8, "parameters": {"12": "1"}}]},
  {"description": "A warning before it",
   "triggers": [{"id": 13, "parameters": {"70": "1", "87": "10"}}],
   "actions": [{"id": 10, "parameters": {"9": "10 seconds, {me.name}!"}}]}]
```

- `time` is seconds (a number or a formula). `"each": true`: every player has one, shown at their name (a chess clock).
- Start Timer (30): 70 timer, 16 player it runs for (a formula), 20 other seconds, only this once. One that runs starts
  again from the beginning. Change Timer (31): 70 timer, 71 `pause`, `continue`, `stop` (it goes away, its end does
  nothing) or `add` with 20 seconds (below 0: takes time away); 16 whose, for one each player has (empty: everybody's).
- **At its end do what lets the game go on**: the move a slow player would make anyway (pass, draw a card, play the first
  card allowed), never nothing.
- **A moment before the end**: Timer Has Time Left (13): `"87": "10"` ten seconds, `"87": "50", "88": "percent"` half of its
  time. Never a second hidden timer for it: that one doesn't stand still or get more time with the first. It must be less
  than the timer's time, and 0 is its end (12). It runs again when the timer got more time and comes down to it again.
- **Never wait for time with a condition** (`game.Turn_Clock.left = 0`, `< 10`): rules are not looked at because time passes;
  use Timer Ends (12) or Timer Has Time Left (13). In actions and inner rules you may read `game.Turn_Clock.left` (whole seconds, 0 when it isn't
  started), `.running` and `.player`; a player's: `me.Time_Bank.left`.
- **A chess clock**: at the start, Start Timer without a player (everybody's), then Change Timer `pause`; when the turn has
  passed, `pause` for all and `continue` with 16 `game.Turn`; its end: `me` lost on time.
- Time stands still by itself while cards move and while the game is paused, and stops at the end of the game.
- **A game that goes on by itself** (a snake that creeps, things that fall): a short timer, `"time": "0.3"`, started once (30);
  the rule at its end (12) does one step of the game and starts it again. Its pace is even by itself. 0.2 is the least; for
  several speeds a formula. Under 1 second it is shown nowhere, is silent and the host can't change it: no `place` and no
  `look` for it, and it is never a question's limit. A beat of a second or more gets `"place": "hidden"`: a timer players
  see ends 0.75 seconds late, for their last tap. A step that moves or turns cards, or changes a value drawn on
  them (`cardShows`), takes as long as that plays, and the timer on top; one that only changes other variables takes no more
  time. In `animations` (2.13), `"card.move": "glide"`, `"none"` or `"glow"` and `"card.value": "none"` or `"no_waiting"`
  keep the pace even there too. What happens less often counts the steps: no second timer.
- **A question with a time limit**: Ask (15) with 72 the timer. When the time is over the default (28) counts and the rule
  goes on; no rule for the end is needed. A timer that runs already goes on, else the question starts it. In a game with
  a turn clock give every Ask a limit, or the clock's end waits for the answer.
- Where and how: left out, it is a ring in the turn bar (a player's: at the player). `"place"`: `turn bar`, `middle`, `cell`
  (with `"cell": 24`), `player`, `hidden`; `"look"`: `ring`, `hourglass`, `bar`, `fuse`, `digital`, ... (the looks of 2.12 that
  are not about the card). Its last 5 seconds are red and tick (`"last": 10`, `"lastSound": "none"`); a `hidden` one is
  silent too, but with a `lastSound` of its own. The host may choose another time before the start (`"hostSets": false`: not); `"time": "0"` = no limit until the host switches it on.
- **A vote**: Call a Vote (32) asks everyone yes or no and waits; the next action reads the result. 27 question, 12 the
  result: a Yes/No variable of the game, or a Choice with Open (its start), Passed, Declined and Tie. 73 passes with `most`
  (more yes than no) or `all`. 78 as many yes as no: `declined`, `passed`, or `tie` (the result is Tie, only in such a Choice:
  an inner rule on `game.Vote = Tie` says what happens; with two players one no is a tie). 77 who reads who voted what:
  `no` (nobody), `after` (everybody, once it is over), `live` (everybody, at once). Who pressed the button for it counts as a yes (74 `no`: is asked too); 75 who doesn't answer: `nothing`, `no`, `yes`; 10, 13, 16 who votes;
  72 a time limit: then the votes given so far decide. Everybody is told the result by itself (76 `no`: not).
  **On own choices or a player**: the variable says it (79 isn't needed). A Choice with them and Tie (Attack, Hide, Tie;
  start it at Tie) or a Player variable: the most votes win, and it then holds that choice or player; after a tie Tie, or
  nobody (`game.Thief = ""`). 73 `all`: everybody has to vote for the same one. 80 what nobody can vote for, with commas:
  `Hide`; for players `me` (nobody votes for themselves), `game.players.where(p => p.Out)`. 74, 75, 78 are only for yes or no.
  After a no the button can be pressed again at once, and bots do: let it be usable only while `game.Vote = Open`, and set
  the variable back to Open where a new vote is fine (a new round, a new turn).

---

# Part 3. Recipes

**Wherever a recipe below says "one per seat" (a rule, a block in a rule's list, a permission entry), write it
once with a Seats table and `"each": "Seats"` (2.10): SLOT, HAND and the like become the columns `row.Spot`,
`row.Hand`.** Per-seat copies written out by hand still work, but they are longer and easier to get wrong.

## Recipe A. Trick-taking (with bidding, trump, teams)

Built and played in full: "Crown & Sabotage" (4 players, 2 teams, 40 cards). Use its shapes.

**Board (7 × 7 for 4 players):**

```
row 0:  T   S3  S3  S3  S3  S3  T      hands: Seat 3 top "1": {"mergeTo": 5}, Seat 1 bottom "43": {"mergeTo": 47},
row 1:  S4  .   .   .   .   .   S2     Seat 4 left "7": {"mergeTo": 35}, Seat 2 right "13": {"mergeTo": 41}
row 2:  S4  .   x   p3  x   .   S2     play slots p around the deck: Seat 3 17, Seat 4 23, Seat 2 25, Seat 1 31
row 3:  S4  .   p4  D   p2  .   S2     draw deck D in the centre (24)
row 4:  S4  .   x   p1  x   .   S2     shared extras x on the diagonals (16, 18, 30, 32)
row 5:  S4  .   .   .   .   .   S2     trick piles T in the corners (0, 6, 42, 48)
row 6:  T   S1  S1  S1  S1  S1  T
```

**The seats, once** (every rule below that says `row.Hand`, `row.Spot`, `row.Won` or `row.Power` is written a single
time with `"each": "Seats"`; never write it out per seat):

```json
"tables": [{"id": 1, "name": "Seats", "key": "Player", "columns": [
   {"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"},
   {"name": "Spot", "type": "cell"}, {"name": "Won", "type": "cell"},
   {"name": "Power", "type": "number",
    "formula": "row.Spot.top.Strength + 100 * (row.Spot.top.suit = game.Trump) + 20 * (row.Spot.top.suit = game.Lead_Suit)"}],
 "rows": [{"id": 1, "Player": "Seat 1", "Hand": 43, "Spot": 31, "Won": 42},
          {"id": 2, "Player": "Seat 2", "Hand": 13, "Spot": 25, "Won": 48},
          {"id": 3, "Player": "Seat 3", "Hand": 1,  "Spot": 17, "Won": 6},
          {"id": 4, "Player": "Seat 4", "Hand": 7,  "Spot": 23, "Won": 0}]}]
```

(Keep the weights apart: the lead suit adds more than the strongest card (20 > 14), trump more than a lead card can
reach (100 > 34), or two cards get the same Power and the trick has no winner. No trump: leave that term out of Power. **With teams** add a column `{"name": "Team", "type": "team"}` with each
row's team name (`"Team": "North-South"`), give both partners' rows the same Won cell, and write a team's
variable for the row as parameter **13** `"row.Team"`, never parameter 10 with a player: a player is not a team.
In a formula, `row.Team.Tricks_Won` is that row's team's value.)

**Variables:** Phase (Waiting, Dealing, Bidding, Trump, Playing, Scoring, Round over, Game over), Turn (Player),
Dealer (Player), Round, Trump (choice: None + suits), Lead_Suit (choice: None + suits), Cards_Played, Trick,
High_Bid, Bidder (Player), Passes, per-team Round_Points / Tricks_Won / Score, card variables Strength and Points.

**Phases as a chain:** Game Start → `Phase = Dealing`. Every round starts on `game.Phase = Dealing`: reset round
variables, shuffle, deal 9 cards to each hand (Move Cards, to cells = the 4 hands, Card Count 9), Sort Cards on the 4
hands (by `this.suit`, then `this.Strength`), set Turn = `game.Dealer` then Advance Turn, `Phase = Bidding`.

**Bidding:** buttons Bid 15/18/21/24 + Pass, `shownWhen: game.Phase = Bidding`, `availableWhen: game.Turn = me and
game.High_Bid < 15` (Pass: `game.High_Bid > 0 or game.Passes < 3` so the last player can't pass if nobody bid). A bid sets
**Passes = 0 first**, then High_Bid, Bidder = me, Advance Turn. Condition `game.Phase = Bidding and game.Passes = 3 and
game.High_Bid > 0` → Turn = `game.Bidder`, `Phase = Trump`. Trump buttons set Trump and move on.

**Playing one card (permissions):** two entries, each written once with `"each": "Seats"` and
`"playerIds": ["row.Player"]` (the hand `"cells": ["row.Hand"]`, then the slot `"cells": ["row.Spot"]`):

```json
{"effect": 0, "each": "Seats", "playerIds": ["row.Player"], "cells": ["row.Hand"], "direction": 0,
 "when": "game.Phase = Playing and game.Turn = me and cards(row.Spot) = 0 and (game.Lead_Suit = None or this.suit = game.Lead_Suit or row.Hand.cards.count(c => c.suit = game.Lead_Suit) = 0)"},
{"effect": 0, "each": "Seats", "playerIds": ["row.Player"], "cells": ["row.Spot"], "direction": 1, "visibilities": [1],
 "when": "game.Phase = Playing and game.Turn = me and cards(row.Spot) = 0"}
```

**A card lands on a spot**: ONE rule for all seats (never one per seat), its list in this order: the first card
sets the suit, special cards, the count, then the next player (it sees the new count).

```json
{"description": "A card is played", "each": "Seats",
 "triggers": [{"id": 1, "parameters": {"2": "row.Spot"}}],
 "actions": [
  {"rule": {"description": "First card sets the suit to follow",
   "triggers": [{"id": 8, "parameters": {"13": "game.Cards_Played = 0"}}],
   "actions": [{"id": 6, "parameters": {"12": "LEAD SUIT ID", "9": "row.Spot.top.suit"}}]}},
  {"rule": {"description": "Special cards, e.g. a heart breaks hearts",
   "triggers": [{"id": 8, "parameters": {"13": "row.Spot.top.suit = Hearts and game.Hearts_Broken = No"}}], "actions": ["..."]}},
  {"id": 7, "parameters": {"12": "CARDS PLAYED ID"}},
  {"rule": {"description": "Next player", "triggers": [{"id": 8, "parameters": {"13": "game.Cards_Played < 4"}}],
   "actions": [{"id": 8, "parameters": {"12": "TURN ID"}}]}}]}
```

**Who wins the trick:** the Power column above is each seat's card in the trick. ONE rule on four cards
played (never "Seat 1 wins", "Seat 2 wins", ...): the turn goes to the seat of the best card, found with `find`,
and that seat takes the trick:

```json
{"description": "Four cards played", "finishFirst": true,
 "triggers": [{"id": 8, "parameters": {"13": "game.Phase = Playing and game.Cards_Played = 4"}}],
 "actions": [
  {"id": 11, "parameters": {"20": "2"}},
  {"id": 6, "parameters": {"12": "TURN ID", "9": "tables.Seats.find(Power = max(tables.Seats.Power)).Player"}},
  {"id": 7, "parameters": {"12": "ROUND POINTS ID", "9": "total(c => c.Points, tables.Seats.Spot)", "10": "game.Turn"}},
  {"id": 2, "parameters": {"7": "tables.Seats.Spot", "2": "game.Turn.Won", "0": "0"}},
  {"id": 6, "parameters": {"12": "CARDS PLAYED ID", "9": "0"}},
  {"id": 6, "parameters": {"12": "LEAD SUIT ID", "9": "None"}},
  {"id": 7, "parameters": {"12": "TRICK ID"}}]}
```

(Words in capitals stand for your variables' ids. When Round_Points is kept per team, that step is
`{"id": 7, "parameters": {"12": "ROUND POINTS ID", "9": "...", "13": "game.Turn.team"}}`.)
Exactly one row has the highest Power (the best card is trump or lead suit, and ranks don't repeat in a suit).
The turn is set first: once the cards move, the Power column reads empty spots.

**End of round** on `game.Phase = Playing and game.Trick = 10` (9 tricks): bonuses as inner rules, then the step
`Phase = Scoring`. On `game.Phase = Scoring`: made bid / failed bid / defenders' points as inner rules, then the
step `Phase = Round over`. On `game.Phase = "Round over"`: a team at the target and ahead → End Game (46 = that team); otherwise collect
every card to the deck, +1 Round, Advance Dealer, `Phase = Dealing`.

**Passing cards before play (Hearts):** one extra cell per seat next to its hand, seen only by that seat
(`"layout": "row"`, e.g. `"37": {"mergeTo": 39}` between the bottom hand and its play slot): a `Give` column
of the Seats table. Phase = Passing: take from your hand and drop onto your pass cell
while `cell(PASS).cards.count < 3`. Condition "all four pass cells hold 3" → one inner rule per direction (a Passing choice set
from the round number: `mod(game.Round, 4)`), each moving every pass cell to the hand that receives it (Card Count 0),
then Sort Cards and `Phase = Playing`.

**Special cards that pick "the strongest card"** (e.g. burn the best opposing card): one inner rule per candidate,
`power(this) > power(other)`; an empty slot's power is 0.

## Recipe B. Capture games (Chkobba, Casino)

A card played takes table cards: one worth the same, or several that add up to it. The player picks them: a
player action with two picks (the hand card, then the table cards) whose `readyWhen` says the cards add up.

**Board (2 players, 7 × 4, 3-card hands):**

```
row 0:  P2pile  .   P2  P2  P2  .   .        P2 hand 2-4 (merged fan, take any, visible to Player 2), P2 won cards 0
row 1:  Deck    T   T   T   T   T   .        deck 7-14 (merged), table 8-19 (merged, "layout": "grid")
row 2:  Deck    T   T   T   T   T   .
row 3:  .   .   P1  P1  P1  .   P1pile       P1 hand 23-25 (visible to Player 1), P1 won cards 27
```

For 4 players in 2 teams use Recipe A's 7 × 7 board (hands on the four sides) with the table and the card played
in the centre and one pile of won cards per team.

What a card counts is Rank's own number in this game (2.8), so every formula reads `rank`:

```json
"cardColumns": {"rank": {"options": [
  {"id": 1, "name": "Ace", "number": 1}, {"id": 2, "name": "2", "number": 2}, {"id": 3, "name": "3", "number": 3},
  {"id": 4, "name": "4", "number": 4}, {"id": 5, "name": "5", "number": 5}, {"id": 6, "name": "6", "number": 6},
  {"id": 7, "name": "7", "number": 7}, {"id": 12, "name": "Queen", "number": 8},
  {"id": 11, "name": "Jack", "number": 9}, {"id": 13, "name": "King", "number": 10}]}}
```

(When several ranks count the same, or a card's worth depends on its suit too, use a card variable instead and
write its name where this recipe says Rank.)

Nobody moves a card by hand (`"permissions": {"denyByDefault": true, "entries": []}`, and no cell for the card
played): each seat has two player actions (2.6), and both seats' actions fill the same two Cards variables. For
Player 1 (hand 23, table 8):

```json
"variables": [..., {"id": 10, "name": "Played", "type": 5, "scope": 0, "visibility": {"audiences": []}},
                   {"id": 11, "name": "Taken", "type": 5, "scope": 0, "visibility": {"audiences": []}}]

{"id": -1, "name": "Capture", "visibleTo": [-1], "availableWhen": "game.Phase = Playing and game.Turn = me",
 "startsWith": 1,
 "picks": [{"variable": 10, "from": [23]},
           {"variable": 11, "from": [8], "max": 0, "glow": false,
            "which": "this.rank <= game.Played.first.rank - game.Taken.sum(c => c.rank) and (cell(8).cards.count(c => c.rank = game.Played.first.rank) = 0 or this.rank = game.Played.first.rank)",
            "prompt": "Pick the table cards it takes: they add up to {game.Played.first.rank + 0} (so far {game.Taken.sum(c => c.rank)})"}],
 "readyWhen": "game.Played.first.rank - game.Taken.sum(c => c.rank) = 0"},
{"id": -2, "name": "Throw", "visibleTo": [-1], "availableWhen": "game.Phase = Playing and game.Turn = me",
 "startsWith": 2, "picks": [{"variable": 10, "from": [23]}], "botsPress": 1}
```

Capture: a click on a hand card, then on table cards. A table card can be picked while it fits in what is still
missing, and when a table card is worth the same as the hand card only such a card (an equal card goes before a
sum). Once they add up the action is done by itself. Throw: a double click on a hand card lays it on the table;
`"botsPress": 1` makes test bots throw only when they found nothing to take. Players can throw a card that could
have taken something: that is the game. (For a game that never lets a player go wrong, set `"glow": true` and
use `adds(c => c.rank, game.Played.first.rank - game.Taken.sum(c => c.rank), 8)` as `which`.)

Rules. "Capture is done" (trigger -1, one rule per seat): Move Cards from `game.Played` to 8 (everyone sees the card
played), Pause, Move Cards from `game.Played, game.Taken` (parameter 7) to that seat's pile, remember who captured last, Phase = Taken. "Throw"
(trigger -2): Move Cards from `game.Played` to 8, Phase = Next. Condition rules: Taken with an empty table is a Chkobba
(not on the round's last card), then Next: pass the turn, deal again when the hands are empty, or score the round
when the deck is empty too (what is left on the table goes to the player who captured last). Count points with
formulas over the piles: `cell(27).cards.count > cell(0).cards.count`, `cell(27).cards.count(c => c.suit = Diamonds)`, `cell(27).cards.count(c => c.rank = 7)` (yes/no counts as 1/0, so
several can be added up in one Set Variable).

## Recipe C. Shedding and collecting games (Crazy Eights, Go Fish)

Built and played in full: the Library's "Crazy Eights" (4 players) and "Go Fish" (3 players). Use their shapes.

**Board (7 × 7, 4 players):** hands are merged fan cells, take any: Seat 1 bottom `"43": {"mergeTo": 47}`, Seat 3 top
`"1": {"mergeTo": 5}`, Seat 2 left `"7": {"mergeTo": 35}`, Seat 4 right `"13": {"mergeTo": 41}`. The discard is the
3 × 3 scatter in the middle (`"16": {"mergeTo": 32, "layout": "scatter", "visibility": 2}`), the draw pile in a corner
(0, face down, the starting position). Go Fish (3 players) is 7 × 6: hands bottom, left and right, the pond in the
middle and each seat's books in front of its hand.

**Crazy Eights.** Game Start: shuffle, deal 7 to each hand (to cells = the 4 hands, Card Count 7), turn up 1 card on
the discard, Current_Suit = `cell(16).top.suit`, Phase = Playing. One take entry per seat on its hand:

```
game.Phase = Playing and game.Turn = me and (this.rank = 8 or this.suit = game.Current_Suit or this.rank = cell(16).top.rank)
```

and one drop entry on the discard for everyone (`game.Phase = Playing and game.Turn = me`). Card Moved to the discard,
inner rules: an 8 → Ask `game.Turn` to choose Current_Suit (a Choice variable with the four suits), then Advance Turn;
any other card → Current_Suit = `cell(16).top.suit`, Advance Turn. A Draw button (once per turn, a per-player Yes/No) moves 1 card from
the draw pile to the hand of the player whose turn it is (one inner rule per seat); Pass after drawing. When the draw
pile runs out (Condition `cell(0).cards.count = 0 and cell(16).cards.count > 1`): Move Cards from the discard to the draw pile, Card
Count 0, **leave on top 1**, then shuffle it. Win: Condition `cell(HAND).cards.count = 0` → End Game (45 = that player). (Don't name a variable
like a built-in card value: `Current_Suit`, not `Suit`.)

**Go Fish (asking for a rank).** The player drops one of their own cards on an opponent's hand (take entry on their
hand, drop entry on the other hands, both `game.Phase = Asking and game.Turn = me`). Card Moved from MY HAND to THEIR HAND
(one rule per pair), inner rule `game.Phase = Asking and game.Turn = "Seat N"`: Asked_For = `cell(THEIR HAND).top.rank` (the card
that just arrived), move 1 card back from their hand to mine, Given = `cell(THEIR HAND).cards.count(c => c.rank = game.Asked_For)`, then Move
Cards from their hand to mine, Card Count 0, which cards `this.rank = game.Asked_For`, Phase = Asked. Conditions on
`game.Phase = Asked`: `game.Given > 0` → ask again; `game.Given = 0` → Phase = Fishing (take entry on the pond, drop on your
own hand). Books: Card Moved to a hand with Card Count 0 → Move Cards from that hand to its books cell, Card Count 0,
which cards `cell(HAND).cards.count(c => c.rank = this.rank) = 4`.

---

# Part 4. Complete example: War (2 players, buttons only)

```json
{
  "name": "War",
  "width": 3, "height": 3, "startingPosition": 4,
  "modules": ["variables", "permissions"],
  "players": [{"id": -1, "role": "Player 1", "perspective": 1}, {"id": -2, "role": "Player 2", "perspective": 2}],
  "variables": [
    {"id": 1, "name": "Cards_Left", "shownAs": "Cards", "type": 0, "scope": 1, "initialValue": "0",
     "visibility": {"audiences": [0]}},
    {"id": 3, "name": "Strength", "type": 0, "scope": 3, "initialValue": "this.Rank",
     "exceptions": [{"when": "this.Rank = Ace", "value": "14"}], "visibility": {"audiences": []}}
  ],
  "permissions": {"denyByDefault": true, "entries": []},
  "grid": {
    "0": {"visibility": 3, "label": "Player 2 deck"},
    "1": {"visibility": 2, "label": "Player 2 card"},
    "2": {"visibility": 3, "label": "Player 2 won"},
    "4": {"visibility": 3, "label": "Deck"},
    "6": {"visibility": 3, "label": "Player 1 won"},
    "7": {"visibility": 2, "label": "Player 1 card"},
    "8": {"visibility": 3, "label": "Player 1 deck"},
    "3,5": {"unused": true}
  },
  "startingDeck": [{"value": 1, "suit": 1}, {"value": 13, "suit": 2}, "… every card of the deck …"],
  "manualTriggers": [{"id": -1, "name": "Battle", "description": "Both turn over their top card",
                      "visibleTo": [-1, -2], "availableWhen": "cards(7) = 0 and cards(1) = 0"}],
  "rules": [
    {"description": "Shuffle and deal 26 each", "triggers": [{"id": 0}],
     "actions": [{"id": 3, "parameters": {"5": "4"}},
                 {"id": 2, "parameters": {"1": "4", "8": "8,0", "0": "26"}},
                 {"id": 6, "parameters": {"12": "1", "9": "cards(8, 6)", "10": "-1"}},
                 {"id": 6, "parameters": {"12": "1", "9": "cards(0, 2)", "10": "-2"}}]},
    {"description": "Battle", "triggers": [{"id": -1}],
     "actions": [{"id": 2, "parameters": {"1": "8", "2": "7"}},
                 {"id": 2, "parameters": {"1": "0", "2": "1"}}]},
    {"description": "Player 1 has the stronger card",
     "triggers": [{"id": 8, "parameters": {"13": "cards(7) > 0 and cards(1) > 0 and cell(7).top.Strength > cell(1).top.Strength"}}],
     "actions": [{"id": 11, "parameters": {"20": "1"}},
                 {"id": 2, "parameters": {"7": "1,7", "2": "6", "0": "0"}},
                 {"id": 6, "parameters": {"12": "1", "9": "cards(8, 6)", "10": "-1"}},
                 {"id": 6, "parameters": {"12": "1", "9": "cards(0, 2)", "10": "-2"}}]},
    {"description": "Player 1 wins when Player 2 has no cards left",
     "triggers": [{"id": 8, "parameters": {"13": "cards(0, 1, 2) = 0"}}],
     "actions": [{"id": 12, "parameters": {"45": "-1", "18": "Player 1 wins!", "9": "Player 1 holds {\"Player 1\".Cards_Left} cards"}}]}
  ]
}
```

(Shortened here: the deck lists all 52 cards, and Player 2's "stronger card" and "wins" rules mirror Player 1's.
In your answer use the short forms, but never leave anything out.)
