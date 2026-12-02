# CGE game guide for AI (v0.30)

You build card games for the Card Game Engine (CGE) as one JSON object. This guide is short on purpose: read all of
it. The ENGINE CATALOG after it is generated from the engine and is the authority on every trigger, action and
parameter id; when this guide and the catalog differ, trust the catalog.

Part 1 is the checklist you must pass. Part 2 explains the pieces. Part 3 has recipes for game families; use the
one that fits (trick-taking, capture, shedding, …). Part 4 is a complete small example.

---

# Part 1. The checklist (hard rules)

Check every line before you answer. Each one comes from a real game that broke.

**Board**
1. **A player who chooses among N cards needs N cells, one card each.** A cell shows and gives only its top card.
   A 9-card hand is 9 cells; a 4-card market everyone picks from is 4 cells. Only piles nobody picks from (draw
   deck, discard, trick piles, burn pile) are single cells.
2. **Each player's cells are on their own side** (perspective: 1 bottom, 2 top, 3 left, 4 right): their hand row or
   column at that edge, their play spot just inside it. Cell id = row × width + column (0-based).
3. Shared cells (table, deck, market) go near the middle **when the game allows it**; symmetry is nice, not
   required. Never rebuild a correct board only to make it symmetric.
4. Leave cells the game doesn't use out of `"grid"` (or mark them `"unused": true` to shape the table). Label every
   used cell (`"label": "Seat 1 hand"`).

**Moves and permissions**
5. Every game with 2+ players uses move permissions (`"modules"` includes `"permissions"`,
   `"denyByDefault": true`). A player may take only from **their own** cells and the shared ones, never from
   another player's private cell (not even a partner's).
6. "One card per turn" = the drop permission requires the target to be empty: `cards(82) = 0`.
7. Follow-suit and other "which card may I play" rules = **one take permission per seat** whose `when` uses
   `here` (the hand cell being checked): `[Suit:here] = [Lead Suit]` (see Recipe A).
8. An entry with no players and no teams is open to everyone: give every entry its players or teams.

**Variables and formulas**
9. Use variables for everything the game must remember (phase, turn, bids, trump, scores). Hide internal ones from
   players (`"visibility": {"audiences": []}`); show only what players need (scores, trump, bid, whose turn).
10. A "once" flag (e.g. Swapped) must be **set** by some rule, or it does nothing.
11. Names with spaces may be written without quotes when they are a known player, team or choice option
    (`[Phase] = Round over`), but quoting them is always safe: `[Phase] = "Round over"`.
12. "Up to N, never below 0": clamp both ends, `max(0, min(2, [Score:Shadow]))`.

**Rules and timing**
13. **Conditions are checked after every single action.** If a rule's half-done state could match another rule's
    condition, either order the actions so it can't (reset a counter before setting the value it guards) or turn on
    the rule's `"finishFirst": true` (other rules wait until all its actions are done).
14. Inner rules' conditions are checked **when the rule fires**, before its actions run. Their actions run after the
    rule's own actions, in order.
15. Multi-step automatic sequences (end of round: bonuses → scoring → winner check → next round) are a **chain of
    phases**: each step is its own rule on `[Phase] = X`, and setting the next phase is its last action.
16. Turn-order changes inside a trick/phase must not hand the turn back to someone who already played.

**Ending**
17. The game ends with the **End Game** action (title + message). It shows the win card, stops buttons and moves,
    and the host gets Play again (which resets everything to the start by itself). Don't add your own "Play again"
    or "Reset scores" buttons.

**Delivery**
18. Parameter values are strings. Leave out parameters that only repeat their default (Card Count 1, Visibility
    Cell, Behavior On Change, Steps 1, Amount 1).
19. **Keep the JSON short; long answers get cut off.** Use the short forms everywhere: grid keys that name several
    cells (`"111-119"`, `"11,22,33"`) with no `id` and no empty lists; parameters as an object
    (`"parameters": {"12": "4", "9": "Spades"}`); leave out empty `"rules"`, `"actions"` and `"parameters"`.
    Never shrink the game itself (fewer hand cells, merged cells) to make it shorter.
20. In message text, `{[Score:Gold]}` shows the value; `[Score:Gold]` without braces is shown as written.

---

# Part 2. The pieces

## 2.1 The game object

```json
{
  "name": "My Game",
  "width": 5, "height": 5,
  "startingPosition": 12,
  "modules": ["variables", "permissions", "teams"],
  "teams": [{"id": 1, "name": "Gold"}, {"id": 2, "name": "Shadow"}],
  "players": [{"id": -1, "role": "Seat 1", "description": "Bottom", "perspective": 1, "teamId": 1}],
  "variables": [],
  "permissions": {"denyByDefault": true, "entries": []},
  "grid": {"12": {"visibility": 3, "label": "Draw deck"},
           "111-119": {"visibility": 4, "visibleTo": [-1], "label": "Seat 1 hand"}},
  "startingDeck": [{"value": 5, "suit": 1}],
  "manualTriggers": [],
  "rules": []
}
```

- **players**: ids -1, -2, … ; `role` is the name everyone sees; perspective 1 bottom, 2 top, 3 left, 4 right.
- **startingDeck**: every card listed; it starts on `startingPosition`. value 1 = Ace, 11 Jack, 12 Queen, 13 King;
  suit 1 Hearts, 2 Diamonds, 3 Clubs, 4 Spades.
- **modules**: only the ones the game uses: `variables`, `permissions`, `teams`.

## 2.2 Cells

| visibility | meaning |
|---|---|
| 2 | everyone sees the cards |
| 3 | nobody sees them (face down) |
| 4 | only `visibleTo` players and `visibleToTeams` teams see them |

A grid key may name several cells that share the entry: a range `"111-119"`, a list `"11,22,33"`, or both
`"1-3,7"`. Each cell gets its own copy (its id is the cell number).

Cards take their cell's visibility when they land (Move Cards' default "Cell"). A Move Cards action can give the
moved cards their own visibility instead: `"visibleTo"` players and/or `"visibleToTeams"` teams (they add up), e.g.
a shared Vault whose cards only Gold sees this round.

## 2.3 Variables

```json
{"id": 4, "name": "Phase", "type": 2, "scope": 0, "initialValue": "Waiting",
 "options": [{"id": 1, "name": "Waiting"}, {"id": 2, "name": "Bidding"}, {"id": 3, "name": "Playing"}],
 "visibility": {"audiences": [0]}}
```

- **type**: 0 Number, 1 Yes/No, 2 Choice (options in order), 3 Player, 4 Player list.
- **scope**: 0 one value for the game, 1 one per player, 2 one per team, 3 one per card (card variable).
- **visibility.audiences**: [0] everyone, [1] the owner (that player / that team), [] nobody (internal).
- All variables go back to their starting values at Game Start and at Play again.

**Card variables** (scope 3) are a card's fixed values: `"initialValue"` is a value or formula about the card,
`"exceptions"` override it:

```json
{"id": 2, "name": "Strength", "type": 0, "scope": 3, "initialValue": "[Rank]",
 "exceptions": [{"when": "[Rank] = Ace", "value": "14"}]}
```

Card variables can't change during play; read them in formulas (`[Strength:82]`, `total([Treasure], 82, 62)`).

## 2.4 Formulas

- References: `[Round]`, `[Score:Gold]` (team value), `[Swapped:me]` (player value), `[Strength:82]` (card variable
  of the top card in cell 82), built-in card values `[Rank]`, `[Suit]`, `[Color]`, `[Name]`.
- `me` = the player who pressed the button or moved the card (in button and permission conditions: the player
  looking at it).
- Operators: `+ - * /` (division rounds down), `= <> < > <= >=`, `and or not`, parentheses. Yes/No counts as 1/0
  in arithmetic: `20 * ([Suit:82] = [Trump])`.
- Functions: `cards(16, 18)` cards in cells; `suit(16, 17, Hearts)` / `rank(16, 7)` how many of a suit/rank;
  `total([Points], 9, 10)` a card value added over cells; `max min sum avg count` over every player's/team's value;
  `abs(x)`; `odd(x)`, `even(x)`; `mod(a, b)`.
- A choice copied into another choice keeps its name: Set Lead Suit to `[Suit:38]` gives "Spades". A choice used as
  a number is its position (a card rank: Ace 1, Jack 11).

## 2.5 Rules

```json
{"description": "Bid 15", "finishFirst": true,
 "triggers": [{"id": -1}],
 "actions": [{"id": 6, "parameters": {"12": "7", "9": "15"}}]}
```

- A rule fires when **any** of its triggers matches. Event triggers: Game Start (0), buttons (negative ids), Card
  Moved (1). Condition (8, `{"id": 13, "value": "<formula>"}`) fires when its formula **becomes** true (On Change,
  the default) or after every action while true (Continuous, `{"id": 11, "value": "1"}`; rarely what you want).
- Inner rules (`"rules"`) are branches: checked when the parent fires, run after the parent's actions.
- Game Start and buttons only start top-level rules, never inner ones.
- `"parameters"` maps parameter id → value (`{"12": "7", "9": "15"}`); the long form
  `[{"id": 12, "value": "7"}, …]` works too.
- `"finishFirst": true`: other rules wait until this rule (and its inner rules) have done all their actions.

Common actions (full list and every parameter in the catalog):

| action | id | key parameters |
|---|---|---|
| Move Cards | 2 | 1 from cell / 7 from cells, 2 to cell / 8 to cells (Card Count goes to **each**), 0 count (0 = all), 4 visibility, 11 visible to players, 17 visible to teams |
| Shuffle | 3 | 5 cell |
| Set Variable | 6 | 12 variable, 9 value or formula, 10 players, 13 teams |
| Add To Variable | 7 | 12 variable, 9 amount (formula ok), 10 players, 13 teams |
| Advance Variable | 8 | 12 variable (next turn / next phase / +1), 9 steps, 14 order (a Player list) |
| Show Message | 10 | 9 text (`{formula}` parts), 18 title, 19 style (0 toast, 1 banner, 2 big) |
| Pause | 11 | 20 seconds (players see the table before it changes) |
| End Game | 12 | 18 title, 9 text: the win card |

## 2.6 Buttons

```json
{"id": -1, "name": "Bid 15", "description": "Promise 15 points", "visibleTo": [-1, -2, -3, -4],
 "shownWhen": "[Phase] = Bidding", "availableWhen": "[Turn] = me and [High Bid] < 15", "whenUnavailable": 0}
```

- `shownWhen` (optional): the button exists only while true. `availableWhen`: usable while true; otherwise greyed
  out (`whenUnavailable` 0) or hidden (1).
- Hand moves are for single cards a player chooses; buttons are for choices and bulk work (bid, pass, pick trump,
  deal). Keep to 3-8 buttons, at most 20.

## 2.7 Permissions

```json
{"effect": 0, "playerIds": [-1], "teamIds": [], "cells": [111], "direction": 0, "visibilities": [],
 "when": "[Phase] = Playing and [Turn] = me", "description": "Seat 1: play from this hand cell"}
```

- effect 0 allow, 1 deny; direction 0 take from, 1 drop onto, 2 both; `visibilities` limits the "place as" choices
  on drop (e.g. [2] face up).
- A move needs a take entry for the source **and** a drop entry for the target.
- A broken `when` formula counts as false and is reported to the host.
- In `when`, **`here`** is the cell being checked: `cards(here)`, `[Suit:here]`, `[Strength:here]`. One entry
  covering a whole hand (`"cells": [111, 112, …, 119]`) with `[Suit:here] = [Lead Suit]` lets each card through on
  its own merits.

---

# Part 3. Recipes

## Recipe A. Trick-taking (with bidding, trump, teams)

Built and played in full: "Crown & Sabotage" (4 players, 2 teams, 40 cards). Use its shapes.

**Board (11 × 11 for 4 players with 9-card hands):** each hand is a row/column of 9 one-card cells on its side
(Seat 1 bottom row 111-119, Seat 3 top row 1-9, Seat 4 left column 11, 22, … 99, Seat 2 right column 21, 32, …
109); each play slot just inside (Seat 1 82, Seat 3 38, Seat 4 58, Seat 2 62); draw deck in the centre (60);
shared extras around it; one trick pile per team.

**Variables:** Phase (Waiting, Dealing, Bidding, Trump, Playing, Scoring, Round over, Game over), Turn (Player),
Dealer (Player), Round, Trump (choice: None + suits), Lead Suit (choice: None + suits), Cards Played, Trick,
High Bid, Bidder (Player), Passes, per-team Round Points / Tricks Won / Score, card variables Strength and Points.

**Phases as a chain:** Game Start → `Phase = Dealing`. Every round starts on `[Phase] = Dealing`: reset round
variables, shuffle, deal 1 card to **each** hand cell (Move Cards, to cells = all hand cells), set Turn = `[Dealer]`
then Advance Turn, `Phase = Bidding`.

**Bidding:** buttons Bid 15/18/21/24 + Pass, `shownWhen: [Phase] = Bidding`, `availableWhen: [Turn] = me and
[High Bid] < 15` (Pass: `[High Bid] > 0 or [Passes] < 3` so the last player can't pass if nobody bid). A bid sets
**Passes = 0 first**, then High Bid, Bidder = me, Advance Turn. Condition `[Phase] = Bidding and [Passes] = 3 and
[High Bid] > 0` → Turn = `[Bidder]`, `Phase = Trump`. Trump buttons set Trump and move on.

**Playing one card (permissions):** two entries per seat (cells = that seat's 9 hand cells, then its slot):

```
take from HAND CELLS when: [Phase] = Playing and [Turn] = me and cards(SLOT) = 0
  and ([Lead Suit] = None or [Suit:here] = [Lead Suit] or suit(HAND CELLS, [Lead Suit]) = 0)
drop onto SLOT when: [Phase] = Playing and [Turn] = me and cards(SLOT) = 0   (visibilities [2])
```

**A card lands on a slot** (one rule per seat, trigger Card Moved to SLOT, no own actions), inner rules in this
order:
1. If `[Cards Played] = 0`: Set Lead Suit = `[Suit:SLOT]`.
2. Special cards: If `[Rank:SLOT] = Queen and [Suit:SLOT] = Hearts` → …
3. If `[Cards Played] < 3`: Advance Turn.
4. If `true`: Add 1 to Cards Played (**last**, so "4 cards played" sees every effect).

**Who wins the trick:** a card's power in the trick (repeat per slot cell):

```
[Strength:82] + 20 * ([Suit:82] = [Trump]) + 10 * ([Suit:82] = [Lead Suit])
```

Rule on `[Phase] = Playing and [Cards Played] = 4`: Pause 2, then one inner rule per seat:
"my power > each other seat's power" → add `total([Points], 82, 62, 38, 58)` to that team's Round Points, +1 Tricks
Won, move the 4 slots to that team's trick pile, Cards Played = 0, Lead Suit = None, Turn = that seat, +1 Trick.
Exactly one seat's condition is true (the best card is trump or lead suit, and ranks don't repeat in a suit).

**End of round** on `[Phase] = Playing and [Trick] = 10` (9 tricks): bonuses as inner rules, last inner rule
`Phase = Scoring`. On `[Phase] = Scoring`: made bid / failed bid / defenders' points as inner rules, last
`Phase = Round over`. On `[Phase] = "Round over"`: a team at the target and ahead → End Game; otherwise collect
every card to the deck, +1 Round, Advance Dealer, `Phase = Dealing`.

**Special cards that pick "the strongest card"** (e.g. burn the best opposing card): one inner rule per candidate,
`power(this) > power(other)`; an empty slot's power is 0.

## Recipe B. Capture games (Chkobba, Casino)

**Board (2 players, 7 × 5, 3-card hands, up to 10 table cards):**

```
row 0:  P2pile  P2  P2  P2  .   .   .        P2 hand 1-3 (visible to Player 2), P2 capture pile 0
row 1:  .   T   T   T   T   T   .            table 8-12 (everyone sees)
row 2:  Deck .  .   .   .   .   .            draw deck 14
row 3:  .   T   T   T   T   T   .            table 22-26
row 4:  .   .   .   P1  P1  P1  P1pile       P1 hand 31-33 (visible to Player 1), P1 capture pile 34
```

For 4 players in 2 teams use Recipe A's 11 × 11 board (hands on the four sides) with the table cells around the
centre and one capture pile per team.

Hands as one-card cells, a table area of one-card cells (with spare empty ones), one capture pile per player or
team. Captures are hand moves today: the player moves the matching table cards to their pile by hand (permissions
only on their turn), and a rule checks totals with `total([Value], …)` and `rank(cells, X)`. Count points at the end
with Condition rules (`rank(14, 7) >= 3`, `suit(14, 15, Diamonds)`).

## Recipe C. Shedding and turn-based games (Crazy Eights, Uno-style)

One-card hand cells, a discard pile, a draw pile. Play permission: `[Turn] = me` and the card matches
(`[Rank:here] = [Rank:DISCARD] or [Suit:here] = [Suit:DISCARD]`, one entry per seat as in Recipe A). A Card Moved rule on the
discard advances the turn; "Draw" is a button that moves 1 card from the draw pile to the first empty hand cell: one
inner rule per hand cell, `cards(c) = 0 and cards(earlier cells) = <how many earlier cells>` (inner rules are all checked
at once, so each must exclude the others). Win: a Condition `cards(hand cells of seat) = 0` → End Game.

---

# Part 4. Complete example: War (2 players, buttons only)

```json
{
  "name": "War",
  "width": 5, "height": 5, "startingPosition": 12,
  "modules": ["variables", "permissions"],
  "players": [{"id": -1, "role": "Player 1", "perspective": 1}, {"id": -2, "role": "Player 2", "perspective": 2}],
  "variables": [
    {"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0", "visibility": {"audiences": [0]}},
    {"id": 3, "name": "Strength", "type": 0, "scope": 3, "initialValue": "[Rank]",
     "exceptions": [{"when": "[Rank] = Ace", "value": "14"}], "visibility": {"audiences": []}}
  ],
  "permissions": {"denyByDefault": true, "entries": []},
  "grid": {
    "6": {"visibility": 3, "label": "Player 2 deck"},
    "7": {"visibility": 2, "label": "Player 2 card"},
    "8": {"visibility": 3, "label": "Player 2 won"},
    "12": {"visibility": 3, "label": "Deck"},
    "16": {"visibility": 3, "label": "Player 1 won"},
    "17": {"visibility": 2, "label": "Player 1 card"},
    "18": {"visibility": 3, "label": "Player 1 deck"}
  },
  "startingDeck": [{"value": 1, "suit": 1}, {"value": 13, "suit": 2}, "… every card of the deck …"],
  "manualTriggers": [{"id": -1, "name": "Battle", "description": "Both turn over their top card",
                      "visibleTo": [-1, -2], "availableWhen": "cards(17) = 0 and cards(7) = 0"}],
  "rules": [
    {"description": "Shuffle and deal 26 each", "triggers": [{"id": 0}],
     "actions": [{"id": 3, "parameters": {"5": "12"}},
                 {"id": 2, "parameters": {"1": "12", "8": "18,6", "0": "26"}}]},
    {"description": "Battle", "triggers": [{"id": -1}],
     "actions": [{"id": 2, "parameters": {"1": "18", "2": "17"}},
                 {"id": 2, "parameters": {"1": "6", "2": "7"}}]},
    {"description": "Player 1 has the stronger card",
     "triggers": [{"id": 8, "parameters": {"13": "cards(17) > 0 and cards(7) > 0 and [Strength:17] > [Strength:7]"}}],
     "actions": [{"id": 11, "parameters": {"20": "1"}},
                 {"id": 2, "parameters": {"7": "7,17", "2": "16", "0": "0"}},
                 {"id": 7, "parameters": {"12": "1", "10": "-1"}}]},
    {"description": "Player 1 wins when Player 2 has no cards left",
     "triggers": [{"id": 8, "parameters": {"13": "cards(6, 7, 8) = 0"}}],
     "actions": [{"id": 12, "parameters": {"18": "Player 1 wins!", "9": "{[Score:Player 1]} battles won"}}]}
  ]
}
```

(Shortened here: the deck lists all 52 cards, and Player 2's "stronger card" and "wins" rules mirror Player 1's.
In your answer use the short forms, but never leave anything out.)
