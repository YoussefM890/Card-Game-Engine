# Card Game Engine (CGE) - Complete Reference Guide

**Last Updated**: 2026-11-27
**Version**: 2.0 (Features, teams, variables, formulas, button conditions)

## File Organization Note

**Single file is optimal for LLM usage:**
- ✅ Easy navigation with line-based `view` commands
- ✅ Single source of truth
- ✅ Interconnected concepts in one place
- ✅ ~4,000 lines fits well in context windows

---

## Table of Contents
1. [Core Concepts](#core-concepts)
1b. [Features, Teams, Variables and Formulas](#features-teams-variables-and-formulas-read-first-overrides-older-sections) ⭐ NEW, READ FIRST
2. [Enums Reference](#enums-reference)
3. [Game Object Structure](#game-object-structure)
4. [Filter Syntax](#filter-syntax)
5. [Grid System](#grid-system)
6. [Triggers Deep Dive](#triggers-deep-dive)
7. [Actions Deep Dive](#actions-deep-dive)
8. [Rules & Execution](#rules--execution)
9. [Common Design Patterns](#common-design-patterns)
10. [Anti-Patterns (Common Mistakes)](#anti-patterns-common-mistakes)
11. [Decision Trees](#decision-trees)
12. [Game Feasibility Analysis](#game-feasibility-analysis) ⭐ NEW
13. [Complete Example: Chkobba](#complete-example-chkobba)
14. [Complete Example: 21 Card Trick](#complete-example-21-card-trick)
15. [More Examples by Game Type](#more-examples-by-game-type)
16. [Configuration Validation Checklist](#configuration-validation-checklist)
17. [Best Practices](#best-practices)
18. [LLM Generation Guidelines](#llm-generation-guidelines)

---

## Core Concepts

### Players vs Users
- **Players**: Game roles/positions defined in game setup (e.g., "Dealer", "Player 1"). These are permanent parts of the game configuration.
- **Users**: People who connect to the room. They can be assigned to players or remain spectators.
- **Key**: Game is tied to players, not users. Users can disconnect and be replaced.

### Perspectives
Each player has a viewing angle that rotates the grid visually in the UI:
- **Bottom (1)**: Default view, no rotation
- **Top (2)**: Grid rotated 180°
- **Left (3)**: Grid rotated 270° (or -90°)
- **Right (4)**: Grid rotated 90°

**CRITICAL**: Grid cell IDs never change. Perspectives only affect visual rotation in UI. All players reference the same cell IDs.

**Put each player's own cells on their side**: the Bottom (1) player's cells go in the bottom rows (high cell IDs), the Top (2) player's cells in the top rows (low IDs). Shared piles (draw, discard) go in the middle, next to each other. Otherwise each player sees their own cards on the far side of the table.

### Visibility System
Three levels:
- **All (2)**: Visible to all players (green)
- **None (3)**: Hidden from all players (red)
- **Specific (4)**: Visible to specific players only (gradient colors)

### Moving Cards by Hand vs Buttons (DESIGN PRINCIPLE — READ FIRST)

**During play, every player can move cards by hand.** They click a cell, optionally click it again to change the move visibility (it starts at Cell; then Keep, Visible, **Private** = only the mover sees it, Hidden), then click the target cell. This moves the **top card** of that cell (one card). Without the `"permissions"` feature any player can do this at any time; with it, the game decides who may move what, from and to which cells, and when (see "Move permissions and unused cells").

Because of this, **most single-card decisions should NOT be buttons.** Design the board (cells with the right visibility) so players can do them by hand, and explain those moves in "How to play".

**Do by hand (no manual trigger):**
- Draw a card, discard a card, play a card to the table
- Swap one card: move it out, then move the new card in
- Take a card back, put a penalty card in front of you
- Peek at a face-down card: move it to your own peek cell (visible only to you), look, then move it back
- Any one-off action a player chooses freely (which card, which slot, which opponent)

**Let the cells decide visibility, so every hand move is one click.** On the play screen the move visibility starts at **Cell** (the card takes the visibility of the cell it lands in). Any other visibility means clicking the source cell again to cycle through options, which is slow and easy to get wrong. So give each cell the visibility a card should have when it lands there, and every hand move works with the default:
- Discard pile, table, revealed cards → **2 (All)**
- Draw pile, face-down slots (when owners don't see their own cards), penalty slots → **3 (None)**
- A player's own hand, holding cell or peek cell → **4 (Specific)** with `visibleTo: [that player]`. Give **each player their own** holding/peek cell. A shared one can't be private to whoever uses it.

Then drawing (draw pile → my holding cell), peeking (slot → my peek cell and back), discarding (→ discard pile) and swapping all keep the default. Only use the Private, Visible or Hidden move options in **button** actions, where they don't cost the player any clicks.

**Use a manual trigger (button) only for:**
1. **Many cards at once**: dealing, collecting, new round, reveal all, reshuffling the discard into the draw pile
2. **Fixed multi-step sequences** where the order matters and is easy to get wrong by hand
3. **Checks and automation** a player can't do by hand: formulas, conditions, card-count checks
4. **Score and variable changes** (players cannot change variables by hand)

**Button budget**: aim for about 3–8 buttons. **20 manual triggers is the hard maximum**, and one player should never see more than about 8 at once: give buttons that only matter at some moments an `availableWhen` and `"whenUnavailable": 1` so they are hidden the rest of the time. **Never create one button per slot, per card or per player combination** ("Swap with slot 1", "Swap with slot 2", … is an anti-pattern: that's a hand move). If two players need the same button for their own cells, give each player their own version with `visibleTo: [thatPlayer]`, never one shared "my cards" button that hard-codes one player's cells.

**Cells hand moves need:**
- A **holding cell per player** (Specific, visibleTo that player) for a drawn card they must see before deciding. One cell per player can serve as both holding cell and peek cell.
- A **peek cell per player** (Specific, visibleTo that player) when players look at face-down cards
- Extra cells for **penalty cards** or cards that don't fit the normal slots
- A player's own cells use visibility **3 (None)** when the rules say players don't see their own cards (memory games like Pablo, Cabo, Golf). Use **4 (Specific, visibleTo that player)** only for a normal hand the owner may look at.

**Every cell you name in "How to play" must be the cell the rules actually use.** If the text says "draw pile = cell 21", every deal, collect and reshuffle action must use 21, not 0.

**⚠️ Put the starting deck on the draw pile with `"startingPosition"`.** The engine places every `startingDeck` card in the cell given by the top-level `"startingPosition"` (default 0) when the game loads. Set it to the draw pile cell, e.g. `"startingPosition": 24`, so no rule has to move the deck there; the GameStart rule only shuffles and deals. The draw pile must be a used cell with visibility 3 (None).

**Score buttons: as few as possible.** Scores are a "Score" player variable (see "Features, Teams, Variables and Formulas"). Players can't change it by hand, so scores need buttons, but:
- One button per player per amount the rules use ("+1 Player 1", "+1 Player 2"), each Add To Variable on Score for that player. Add "−1" buttons only if the rules really take points away.
- When the engine can see the result (card counts with `cards(n)`, other variables), score automatically with a Condition or Variable trigger instead of a button.
- Don't split the same score change by reason ("P1 called Pablo and won" and "P1 won the round" are both +1 for P1: one button).
- Always add one **"Reset scores"** button (Set Variable Score = 0, no Players = everyone) to undo mistakes.
- Variables can now remember things (who called, whose turn, the phase, bids), so track them instead of asking players to remember.

**Don't call a rule "impossible" just because it can't be automated.** If a player can do it by hand (peeking via their peek cell, throwing a card out of turn, taking a penalty card), say "done by hand" and make sure the board has the cells for it.


### Card Stacking vs Spreading

**CRITICAL UNDERSTANDING**: Any cell can hold unlimited cards, but **ONLY the top card is visible to players**. This is a hard limitation that affects grid design.

#### When Cards Stack (Only Top Visible)

**Use cases for stacking:**
- Deck piles (position 0 typically holds all 52 cards)
- Discard piles
- Collection piles where you only care about counting cards, not seeing them

**Example:**
```json
// Position 0 holds 52 cards, players only see the top card
"startingDeck": [/* 52 cards */]  // All spawn at "startingPosition"
```
**The starting deck spawns in the `"startingPosition"` cell** (default 0). Set it to the draw pile (see "Moving Cards by Hand vs Buttons").

#### When Cards Must Be Spread (All Visible Simultaneously)

**CRITICAL RULE**: If players need to see all cards at the same time, you MUST use separate cells for each card.

**Use cases requiring spreading:**
- Player hands (players need to see all their cards to choose which to play)
- Community cards in poker (all players need to see all community cards)
- Laid out sequences or sets

**Example - Blackjack:**
```
Dealer: Position 8 (hole card, 1 card hidden) + Positions 9-12 (4 visible cards spread)
Player: Positions 22-26 (5 cards spread so player can see all options)
```

**Why spreading matters:**
- In Hearts, each player has 13 cards
- Players need to see all 13 to decide which to play
- Therefore: 13 separate cells per player required
- Cannot stack all 13 in one cell (would only see top card)

---

## Features, Teams, Variables and Formulas (READ FIRST: overrides older sections)

The engine now has **features (modules)**, **teams**, **variables**, a **formula language**, **button conditions** and **team visibility**. Scores are no longer special: a score is just a variable. The generated **ENGINE CATALOG** at the end of this prompt is the authority on ids and parameters.

### Features (modules)
A game lists the optional features it uses in a top-level `"modules"` array. Core (cards, grid, moving, shuffling, buttons) is always on.
- `"variables"`: variables, Set/Add/Advance Variable, Change Player List, Variable and Condition triggers. **On in almost every game** (scores are variables).
- `"teams"`: players grouped into teams.
- `"permissions"`: move permissions, which decide who may move cards by hand, where and when (see below). Use it for turn-based games.

Only list what the game uses. A module the rules use is switched on automatically anyway.

### Scores are variables
Every game that keeps score declares a **player variable named "Score"** (convention: id 1):
```json
"variables": [
  {"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0", "options": [],
   "visibility": {"audiences": [0], "playerIds": [], "teamIds": []}}
]
```
- Add points: **Add To Variable** (action 7) with Variable = 1, Players = who, Amount.
- Reset scores: **Set Variable** (action 6) with Variable = 1, Value "0" and **no Players** (= everyone).
- Win checks: **Condition** trigger (8), e.g. `max([Score]) >= 21`.
- The old AddScore (4), SetScore (5) and score triggers (3, 5, 6) **no longer exist**. Never use them.

### Teams
```json
"teams": [{"id": 1, "name": "North-South"}, {"id": 2, "name": "East-West"}],
"players": [
  {"id": -1, "role": "North", "perspective": 2, "teamId": 1},
  {"id": -2, "role": "East",  "perspective": 4, "teamId": 2},
  {"id": -3, "role": "South", "perspective": 1, "teamId": 1},
  {"id": -4, "role": "West",  "perspective": 3, "teamId": 2}
]
```
- Team ids are **positive** (1, 2, ...). Player ids stay negative.
- A player with no `teamId` plays on their own (the engine gives them a one-person team).
- Add `"teams"` to `"modules"`.

### Variables
Top-level `"variables"` list. Each variable:

| Field | Meaning |
|---|---|
| `id` | Positive, unique (1, 2, 3...). Rules refer to it by id. |
| `name` | Shown to players and used in formulas: `[Round]`. |
| `type` | 0 Number, 1 Yes/No, 2 Choice (ordered list), 3 Player, 4 Player list |
| `scope` | 0 one value for the game, 1 one value per player, 2 one value per team, 3 one fixed value per card (see "Card Variables") |
| `initialValue` | Text. Number "0"; Yes/No "true"/"false"; Choice: an option id or name; Player: a player id; Player list: ids comma-separated, e.g. "-1,-2,-3,-4" |
| `options` | Choice only, in order: `[{"id": 1, "name": "Deal"}, {"id": 2, "name": "Bid"}, {"id": 3, "name": "Play"}]` |
| `visibility` | `{"audiences": [...], "playerIds": [], "teamIds": []}`: audiences 0 Everyone, 1 the owner (the player / the team's members), 2 the owner's team (player variables), 3 specific players, 4 specific teams. `[]` = hidden (only rules use it). Game variables can't use 1 or 2. |

All variables go back to their `initialValue` when **Game Start** fires.

Common variables:
- **Turn order**: Player list, game scope, initial = all players in seating order.
- **Current player**: Player, game scope, initial = the first player.
- **Phase**: Choice, game scope, options in play order.
- **Round**: Number, game scope.
- **Bid / Tricks won**: Number, player (or team) scope; a secret bid uses audience 1 (owner only).

### Variable actions
All take Variable (param 12). For player/team variables, **Players (10)** and **Teams (13)** pick whose value changes; picking a player for a team variable means that player's team. **No Players and no Teams = everyone's value.**

| Action | id | Parameters |
|---|---|---|
| Set Variable | 6 | 12 Variable, 9 Value (plain value or formula), 10 Players, 13 Teams |
| Add To Variable | 7 | 12 Variable (Number), 9 Amount (default 1, can be negative or a formula), 10, 13 |
| Advance Variable | 8 | 12 Variable, 9 Steps (default 1; 2 skips one, -1 goes back), 14 Order (a game Player list variable; default seating order), 10, 13 |
| Change Player List | 9 | 12 Variable (Player list), 15 Change: "0" Reverse, "1" Remove player, "2" Add player, "3" Rotate, "4" Shuffle; 16 Player (name, `me`, or a formula like `[Current]`) |

**Advance Variable** is how turns and phases move: on a Player variable it goes to the next player in the Order (wrapping round); on a Choice variable to the next choice; on a Number it adds Steps.

### Variable and Condition triggers
- **Variable (7)**: 19 Variable, 17 Player / 20 Team (default: any), comparisons 7 =, 8 <>, 5 <, 6 > (values may be formulas), 11 Behavior ("0" on change, "1" continuous). Choices compare by their order, so `> Bid` means "past bidding".
- **Condition (8)**: 13 Condition = a formula that must be true, 11 Behavior ("0" fires when it becomes true). Use it for win checks and anything combining several values.

### Formula language
Used in Set/Add/Advance values, Variable trigger comparisons, Condition triggers and button `availableWhen`.
- **Values**: numbers, `true`/`false`, names (a choice or player name; use quotes if it has spaces: `"Big Blind"`).
- **References**: `[Round]`; `[Score:Alice]` (a player's value), `[Tricks:North-South]` (a team's value), `[Score:me]` (the player who pressed the button / moved the card), `[Score:Current]` (owner = whoever the Player variable "Current" holds). Inside a per-player action or trigger, a bare `[Bid]` means that player's value.
- **Operators**: `+ - * /` (whole-number division), `= <> < > <= >=`, `and`, `or`, `not`, parentheses.
- **Card values**: `[Points:17]` = the card variable Points of the top card at cell 17 (0 / No / nothing when the cell is empty); `total([Points], 9, 10, 11)` = Points added up over every card at those cells (any formula about a card works: `total([Suit] = Hearts, 13)` counts the hearts at cell 13). Built-in card variables: `[Rank]`, `[Suit]`, `[Color]`, `[Name]`.
- **Functions**: `max([Score])`, `min(...)`, `sum(...)`, `avg(...)`, `count(...)` over every player's or team's value; `cards(16)` = number of cards at cell 16 (`cards(16, 18)` adds them up); `rank(16, 7)` = how many 7s are at cell 16 (ranks 1-13 or Ace, Jack, Queen, King); `suit(16, Diamonds)` = how many diamonds (Hearts, Diamonds, Clubs, Spades); `rank(6, 28, 7)` counts over several cells; `abs(x)`.
- **Combine checks with `and` / `or` in one Condition** instead of nesting rules. Example, Barmila in Chkobba (cells 28 and 6 are the two capture piles): player 1 wins it with `rank(28, 7) >= 3 or (rank(28, 7) = 2 and rank(6, 7) = 2 and rank(28, 6) > rank(6, 6))`.
- `me` alone is the acting player, e.g. `[Current] = me`.

Examples: `max([Score]) >= 21`, `[Score:North] - [Score:East] > 10`, `[Phase] = Play and cards(24) = 4`, `[Round] + 1`, `[Bid] * 10`.

### Button conditions (availableWhen)
A manual trigger can carry `"availableWhen": "<formula>"`. While it is false the button is greyed out for that player and the server refuses it. `me` is the player looking at / pressing it.
```json
{"id": -1, "name": "End turn", "description": "Pass to the next player", "visibleTo": [-1, -2, -3],
 "availableWhen": "[Current] = me"}
```
This is how to enforce turns: give each turn-dependent button `availableWhen: "[Current] = me"`, and `"[Phase] = Bid"` style conditions for phases. Leave it out (or empty) for buttons anyone may use at any time.

### Hiding buttons
A button with `availableWhen` is greyed out while the formula is false. Add `"whenUnavailable": 1` to hide it instead (`0`, the default, greys it out). Hide buttons that only matter at one moment: "Deal" before a round, "Play again" at game over, "Knock" in the last phase.
```json
{"id": -2, "name": "Play again", "description": "Deal a new game", "visibleTo": [-1, -2],
 "availableWhen": "[Phase] = Over", "whenUnavailable": 1}
```

### Card Variables
What a card is worth in THIS game is a **card variable**: a variable with `"scope": 3` (one fixed value per card). Its value is worked out once, when the game is created, from `initialValue` (a value or a formula about the card) and an ordered list of `exceptions` (the first whose `when` is true gives the value). Rules only **read** card variables; nothing changes them.

```json
"variables": [
  {"id": 4, "name": "Points", "type": 0, "scope": 3, "initialValue": "min([Rank], 10)", "options": [],
   "exceptions": [{"when": "[Rank] = Ace", "value": "11"}],
   "visibility": {"audiences": [], "playerIds": [], "teamIds": []}},
  {"id": 5, "name": "Penalty", "type": 0, "scope": 3, "initialValue": "0", "options": [],
   "exceptions": [{"when": "[Suit] = Hearts", "value": "1"}, {"when": "[Rank] = Queen and [Suit] = Spades", "value": "13"}],
   "visibility": {"audiences": [], "playerIds": [], "teamIds": []}}
]
```
- Types: Number, Yes/No or Choice (not Player). Card variables are never shown to players: `"audiences": []`.
- **Built-in card variables** (don't define them, and don't name a variable like them): `[Rank]` Ace, 2…10, Jack, Queen, King, Joker (compare by name or number: `[Rank] = Queen`, `[Rank] > 10`, `min([Rank], 10)`); `[Suit]` Hearts, Diamonds, Clubs, Spades; `[Color]` Red, Black; `[Name]` the card's name, e.g. `"Queen of Spades"`, for a value given to one card only.
- Inside a card variable's value and exceptions, `[Rank]`, `[Suit]`, `[Points]` mean *this card*. Elsewhere name the card by its cell: `[Points:17]`, or add up a cell: `total([Points], 17)`.
- Card filters (Deck Card Count) can test card variables too: property `v<id>`, e.g. `"0,(,v5,2,0,)"` style conditions "Penalty > 0".
- A card variable may use other card variables (`"initialValue": "[Points] * 2"`), but never in a loop (A uses B, B uses A, or A uses itself): the game check reports it as an error and those values fall back to 0.
- **Values typed by hand** (rare): a starting deck card can carry `"values": {"<variable id>": "<value>"}`; that one copy then has that value whatever the formula says. Use it only when two copies of the same card must differ (two decks shuffled together); otherwise prefer `exceptions`:
  `"startingDeck": [{"value": 7, "suit": 4}, {"value": 7, "suit": 4, "values": {"4": "20"}}]`

| Game | Card variable | Rule |
|---|---|---|
| War | Strength = `[Rank]`, Ace → 14 | Condition `cards(17) > 0 and cards(7) > 0 and [Strength:17] > [Strength:7]` → winner takes both |
| Blackjack | Points = `min([Rank], 10)` | Bust: `total([Points], 9, 10, 11, 12, 13) > 21`; dealer draws while `total([Points], 2, 3, 4, 5, 6) < 17`; a soft ace adds `10 * (rank(9, 10, 11, 12, 13, Ace) > 0 and total([Points], 9, 10, 11, 12, 13) <= 11)` |
| Hearts | Penalty (above) | Collecting a trick: Add To Variable Score, Amount `total([Penalty], 59, 60, 61, 62)` before the cards move |
| Chkobba | Value = `[Rank]`, Jack → 8, Queen → 9, King → 10 | Capture checks with `[Value:x]` and sums |

### Show Message and game end
**Show Message** (action 10) shows players a message: 9 Message (text; `{formula}` parts are worked out, e.g. `{Current} wins with {[Score:Current]} points`), 18 Title (optional), 19 Style (`"0"` toast that fades, `"1"` banner that stays, `"2"` big title that stays until closed), and who sees it: 10 Players (ids, names, `me`), 13 Teams, 16 Player (a formula like `[Current]`). Nobody chosen = everyone.

**Game end** is a variable plus a message, not a special feature:
1. A "Phase" Choice variable (game scope) with options Play and Over (more phases before them if the game has them).
2. The win check is a Condition trigger whose actions are Set Variable Phase = Over and Show Message style "2" (title "Player 1 wins!").
3. Buttons and move permissions require `[Phase] = Play`; a "Play again" button (`availableWhen: "[Phase] = Over"`, `whenUnavailable: 1`) collects, shuffles, deals and sets Phase back to Play.

A Condition rule with no actions does nothing: never leave a win check without them.

### Pattern: put a card in the first empty slot
"Hit" in Blackjack, drawing into a row of hand cells: give the rule **no actions of its own** and one inner rule per slot, each checking that the slot before it is filled and this one is empty (`cards(16) > 0 and cards(17) = 0` → Move Cards to 17). Inner rules are checked against the board as it is when the rule starts, so exactly one matches. Never put the first move in the outer rule and the rest in inner rules: the outer move happens anyway and the cards pile up.

### Team visibility
- Cells: `"grid": {"12": {"id": 12, "visibility": 4, "visibleTo": [], "visibleToTeams": [1]}}` = visible to everyone on team 1. `visibleTo` and `visibleToTeams` can be combined.
- Move Cards (action 2): Visibility (4) also accepts `"4"` Only the mover and `"5"` Mover's team. **Visible To (11)** = players and **Visible To Teams (17)** = teams set exact viewers (don't combine them with param 4).
- On the play screen, players moving cards by hand get a "Team" option in team games.

### Turn-based template (use this shape)
**Every game where players take turns uses Move Permissions**, so a player can only move cards on their turn, and only their own cells and the shared ones; the cells a player can't use are greyed out for them, and bots wait their turn. Without permissions anyone can move any card at any time. The deck starts on the draw pile through `"startingPosition"`, and cells the board doesn't need are `"unused": true`.
```json
"modules": ["variables", "permissions"],
"startingPosition": 24,
"permissions": {
  "denyByDefault": true,
  "entries": [
    {"effect": 0, "playerIds": [], "teamIds": [], "cells": [24], "direction": 0, "when": "[Current] = me", "visibilities": [], "description": "Draw on your turn"},
    {"effect": 0, "playerIds": [-1], "teamIds": [], "cells": [44, 45, 46], "direction": 2, "when": "[Current] = me", "visibilities": [1], "description": "South's hand"},
    {"effect": 0, "playerIds": [], "teamIds": [], "cells": [16, 18, 30, 32], "direction": 1, "when": "[Current] = me", "visibilities": [1], "description": "Play to the table"}
  ]
},
"variables": [
  {"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0", "options": [], "visibility": {"audiences": [0], "playerIds": [], "teamIds": []}},
  {"id": 2, "name": "Turn order", "type": 4, "scope": 0, "initialValue": "-1,-2,-3,-4", "options": [], "visibility": {"audiences": [0], "playerIds": [], "teamIds": []}},
  {"id": 3, "name": "Current", "type": 3, "scope": 0, "initialValue": "-1", "options": [], "visibility": {"audiences": [0], "playerIds": [], "teamIds": []}}
],
"manualTriggers": [
  {"id": -1, "name": "End turn", "description": "Pass to the next player", "visibleTo": [-1, -2, -3, -4], "availableWhen": "[Current] = me"}
],
"rules": [
  {"triggers": [{"id": -1, "parameters": []}],
   "actions": [{"id": 8, "parameters": [{"id": 12, "value": "3"}, {"id": 14, "value": "2"}]}],
   "rules": []},
  {"triggers": [{"id": 8, "parameters": [{"id": 13, "value": "max([Score]) >= 21"}]}],
   "actions": [], "rules": []}
]
```
### Move permissions and unused cells
**Unused cells**: a cell the game doesn't need gets `"unused": true` in `"grid"` (e.g. `"3": {"id": 3, "visibility": 2, "visibleTo": [], "visibleToTeams": [], "unused": true}`). It is blank on the board and nobody can move cards there by hand. Never use an unused cell in rules or as the `"startingPosition"`. Prefer a smaller board over many unused cells; use them to shape the table (e.g. empty corners).

**Move permissions** (`"modules": [..., "permissions"]`) check every hand move on the server and grey out the cells a player can't put the picked-up card on. Rules and buttons are never limited.
```json
"permissions": {
  "denyByDefault": true,
  "entries": [
    {"effect": 0, "playerIds": [], "teamIds": [], "cells": [16], "direction": 0, "when": "[Current] = me", "visibilities": [], "description": "Draw on your turn"},
    {"effect": 0, "playerIds": [-1], "teamIds": [], "cells": [1, 2, 3], "direction": 2, "when": "[Current] = me", "visibilities": [], "description": "Your own hand"},
    {"effect": 0, "playerIds": [], "teamIds": [], "cells": [22], "direction": 1, "when": "[Current] = me", "visibilities": [1], "description": "Play to the table"}
  ]
}
```
- `effect`: 0 Allow, 1 Deny. `direction`: 0 taking from the cells, 1 putting onto them, 2 both. Empty `playerIds` and `teamIds` = every player; empty `cells` = every cell.
- `when` (optional): a formula; `me` = the player moving.
- `visibilities` (Allow lines covering putting cards down): the move visibility choices offered there (0 Keep, 1 Cell, 2 Visible, 3 Hidden, 4 Only the mover, 5 Mover's team). `[1]` = no choice is asked: the card takes the cell's visibility. Prefer `[1]` wherever the cell's visibility is the right one.
- No line matching = `denyByDefault` decides. Several lines matching = the **lowest** line wins (put exceptions below the general line).
- **Turns come from permissions**: a player whose moves are all denied is waiting. With `"denyByDefault": true`, allow each player their own cells and the shared cells only when `[Current] = me`, and pass the turn with a rule (e.g. an "End turn" button with `availableWhen: "[Current] = me"` that advances Current through the turn order).
- Allow every move a player legitimately makes by hand in the rules (draw, discard, play, peek cells, swaps); a missing line blocks the game. Moves outside your turn (e.g. snap, throwing in a matching card) need their own Allow lines without the `[Current] = me` condition.
- When permissions are on, spectators can't move cards.

**Dealer and rounds**: give the game a `"Dealer"` Player variable when one player deals each round. Show the dealing buttons only when it is the dealer's job (`"availableWhen": "[Dealer] = me and cards(1, 2, 3) = 0"`: dealer only, hands empty) and pass the deal with Advance Variable on Dealer at the end of a round. A "Deal" that starts a round and a "Redeal" mid-round must never be usable at the same time: tell them apart with card counts (e.g. the table is empty, or the draw pile is full).

**Several games in one sitting**: when a game is won, add 1 to a team or player "Games won" variable, reset the scores, and let the dealer start again, so players keep a running tally.

**Shared cells placed symmetrically**: deal shared table cards into cells spread evenly around the centre (e.g. the four corners of the table area), not side by side in one row. Give each player their own capture or score pile next to them, and combine them by team when scoring (`cards(10, 11)`, `suit(10, 11, Diamonds)`).

Trick-taking "winner leads": with follow-suit the winning card depends on the led suit, so players still pick the winner: add one small "Won trick" button per player or a single button whose `availableWhen` is `[Current] = me`, with **Set Variable** Current = `me`. Score the trick automatically in the same rule, before the cards move, e.g. Add To Variable Score (Players `me`) with Amount `total([Penalty], 59, 60, 61, 62)`. Games without follow-suit compare cards automatically with card variables (`[Strength:17] > [Strength:7]`).

---
## Enums Reference

### Trigger Enums
```typescript
enum TriggerEnum {
  GameStart = 0,
  CardMoved = 1,
  DeckCardCount = 2,
  // 3, 5, 6 were score triggers: REMOVED (use Variable / Condition)
  Formula = 4,      // old card-chain formulas (cards only); prefer Condition (8)
  Variable = 7,     // compare a variable
  Condition = 8,    // formula condition (variables, cards(n), max/sum...)
}
```

### Action Enums
```typescript
enum ActionEnum {
  MoveCard = 2,
  ShuffleDeck = 3,
  // 4 (AddScore) and 5 (SetScore) were REMOVED: scores are variables
  SetVariable = 6,
  AddToVariable = 7,
  AdvanceVariable = 8,   // next player / next phase / +n
  ChangePlayerList = 9,  // reverse, remove, add, rotate, shuffle a Player list
  ShowMessage = 10,      // toast / banner / big title to players (see "Show Message and game end")
}
```

### Trigger Parameter Enums
```typescript
enum TriggerParameterEnum {
  CardCount = 0,
  FromPosition = 1,
  ToPosition = 2,
  Positions = 3,
  By = 4,
  LessThan = 5,
  GreaterThan = 6,
  EqualTo = 7,
  NotEqualTo = 8,
  PositionsRelation = 9,
  TriggerBehavior = 11,
  Filter = 12,
  Condition = 13,   // Condition trigger formula
  Player = 17,      // Variable trigger: whose value
  Variable = 19,    // Variable trigger: which variable
  Team = 20,        // Variable trigger: which team's value
  // 10, 14, 15, 16, 18 belonged to removed score triggers
}
```

### Action Parameter Enums
```typescript
enum ActionParameterEnum {
  CardCount = 0,
  FromPosition = 1,
  ToPosition = 2,
  ShuffleCount = 3,
  Visibility = 4,
  AtPositions = 5,
  AllCards = 6,
  FromPositions = 7,
  ToPositions = 8,
  Value = 9,         // Set/Add/Advance value (plain or formula)
  Players = 10,      // whose value (variable actions)
  VisibleTo = 11,    // Move Cards: exact players who see the cards
  Variable = 12,     // variable actions: which variable
  Teams = 13,        // variable actions: which teams' values
  Order = 14,        // Advance Variable: Player list to follow
  Operation = 15,    // Change Player List: "0" reverse, "1" remove, "2" add, "3" rotate, "4" shuffle
  Player = 16,       // Change Player List: the player to remove/add
  VisibleToTeams = 17, // Move Cards: teams whose members see the cards
  Title = 18,        // Show Message: heading
  Style = 19,        // Show Message: "0" toast, "1" banner, "2" big title
}
```

### Visibility Enums
```typescript
enum VisibilityEnum {
  All = 2,
  None = 3,
  Specific = 4,
}

enum VisibilityOptionEnum {
  Keep = "0",    // Keep current visibility
  Cell = "1",    // Adopt cell's visibility (DEFAULT, RECOMMENDED)
  Visible = "2", // Visible to all
  Hidden = "3",  // Hidden from all
  Private = "4", // Visible only to the player who triggered the move (button or hand move)
  MoversTeam = "5", // Visible to the mover and their team
}
```

### Suit Enums
```typescript
enum SuitEnum {
  HEARTS = 1,
  DIAMONDS = 2,
  CLUBS = 3,
  SPADES = 4,
  OTHER = 5,
}
```

### Perspective Enums
```typescript
enum PerspectiveEnum {
  Bottom = 1,
  Top = 2,
  Left = 3,
  Right = 4,
}
```

### Other Option Enums
```typescript
enum PositionsRelationOptionEnum {
  Sum = '0',  // Sum card counts across positions
  All = '1',  // All positions must meet condition
  Any = '2',  // Any position must meet condition
}

enum TriggerBehaviorOptionEnum {
  OnChange = '0',    // Trigger when value changes to meet condition
  Continuous = '1'   // Trigger continuously while condition met
}

```

### Reference & Operator Enums
```typescript
enum ReferenceEnum {
  Suit = 0,
  FaceValue = 1,
}

enum OperatorEnum {
  EqualTo = 0,
  NotEqualTo = 1,
  GreaterThan = 2,
  LessThan = 3,
  GreaterThanOrEqualTo = 4,
  LessThanOrEqualTo = 5,
  In = 6,
  NotIn = 7,
}

enum LogicalOperatorEnum {
  AND = 0,
  OR = 1
}
```

---

## Game Object Structure

```json
{
  "rules": [
    {
      "triggers": [
        {
          "id": 0,              // TriggerEnum value
          "parameters": [
            {
              "id": 3,          // TriggerParameterEnum value
              "value": "16,18"  // Parameter value (format depends on parameter type)
            }
          ]
        }
      ],
      "actions": [
        {
          "id": 2,              // ActionEnum value
          "parameters": [
            {
              "id": 1,          // ActionParameterEnum value
              "value": "0"      // Parameter value
            }
          ]
        }
      ],
      "rules": [],              // Inner rules (nested)
      "description": "Deal 3 cards to each player when both hands are empty"  // What the rule is for
    }
  ],
  "width": 7,                   // Grid width
  "height": 7,                  // Grid height
  "startingPosition": 24,       // Cell the starting deck is placed in (the draw pile; default 0)
  "startingDeck": [
    {
      "value": 1,               // Card face value (1-13, where 11=J, 12=Q, 13=K, 14=Joker)
      "suit": 1                 // SuitEnum value
    }
  ],
  "manualTriggers": [
    {
      "id": -1,                 // Negative IDs starting from -1
      "name": "Draw Card",
      "description": "Draw a card from deck",
      "visibleTo": [-1, -2],    // Player IDs who can see this trigger
      "availableWhen": ""       // Optional formula, e.g. "[Current] = me"; empty = always
    }
  ],
  "players": [
    {
      "id": -1,                 // Negative IDs starting from -1
      "role": "Player 1",
      "description": "Main player",
      "perspective": 1,         // PerspectiveEnum value
      "teamId": 1               // Optional (teams module): a team id from "teams"
    }
  ],
  "grid": {
    "0": {
      "id": 0,
      "visibility": 2,          // VisibilityEnum value
      "visibleTo": [],          // Player IDs if visibility=4
      "visibleToTeams": [],     // Team IDs if visibility=4 (teams module)
      "label": "Draw pile"      // Short name shown on the cell (give every cell that matters one)
    }
  },
  "modules": ["variables"],     // Optional features used: "variables", "teams"
  "teams": [],                  // Teams module: [{"id": 1, "name": "Team A"}]
  "variables": [],              // Variables module: see "Features, Teams, Variables and Formulas"
  "name": "Battle",             // Optional: the game's name, shown in the builder and on the table
  "appearance": {               // Optional: how the game looks (see "Game name and look")
    "theme": "felt", "table": "green-felt", "cardBack": "burgundy", "cardFace": "classic",
    "animationSpeed": "normal"
  }
}
```

### Game name and look

Always give the game a short `"name"`. `"appearance"` is optional and purely cosmetic: rules never read it, and each
player can still pick their own look. Leave a field out to use the default. Use only these ids (any other id is
reported by the game check and replaced by the default):

| Field | Ids |
|---|---|
| `theme` | `felt` (Felt Lounge: warm card room, the default), `arcade` (Arcade Night: bright and playful), `paper` (Paper: light) |
| `table` | `green-felt`, `blue-felt`, `walnut`, `midnight` |
| `cardBack` | `burgundy`, `felt-gold`, `sunburst`, `minimal` |
| `cardFace` | `classic`, `big-index` (large corner letters, easier to read), `four-colour` (diamonds blue, clubs green) |
| `animationSpeed` | `slow`, `normal` (default), `fast`: how fast cards slide on the table |

### Pause: let players see what happened

The board animates every card move, one action at a time. The **Pause** action (`"id": 11`, parameter
`"seconds"` = id 20, default 1, at most 10) holds the board still for that long before the next step plays. Only the
animation waits: the rules run on at once, so a Pause never changes the game. Put one right after cards are revealed
and before they are collected, e.g. War's battle button: move both top cards face up to the table, then
`{"id": 11, "parameters": [{"id": 20, "value": "1.2"}]}`, so players can compare them before the winner takes them.
Don't pause after every action (slow games feel sluggish); one pause per reveal is enough.

Match the look to the game when the user describes a mood ("casino night" → `felt` + `green-felt`; "party game for
kids" → `arcade` + `midnight` + `sunburst`). Use `four-colour` for games where telling suits apart quickly matters.

---

## Filter Syntax

Filters are used in `DeckCardCount` triggers to filter which cards to count.

### Filter Structure
Format: `(,reference,operator,value[,logicalOperator,...])`

**Simple Filter:**
```
(,0,0,2,)
```
- Reference: 0 (Suit)
- Operator: 0 (EqualTo)
- Value: 2 (Diamonds)
- Meaning: Cards where Suit = Diamonds

**Compound Filter (AND):**
```
(,0,0,2,0,1,0,7,)
```
- First filter: Suit = 2 (Diamonds)
- Logical: 0 (AND)
- Second filter: FaceValue = 7
- Meaning: Cards where (Suit = Diamonds) AND (FaceValue = 7) → 7 of Diamonds

**Compound Filter (OR):**
```
(,1,0,7,1,1,0,6,)
```
- First filter: FaceValue = 7
- Logical: 1 (OR)
- Second filter: FaceValue = 6
- Meaning: Cards where (FaceValue = 7) OR (FaceValue = 6) → All 7s and 6s

**Complex Filter with Groups:**
For priority/parentheses: `(,ref,op,val,logOp,GROUP(,ref,op,val,logOp,ref,op,val,),logOp,...)`

Groups are used to control operator precedence (like parentheses in math).

### Common Filter Examples
```javascript
// All Hearts
"(,0,0,1,)"

// All face cards (J, Q, K): values 11, 12, 13
"(,1,6,[11,12,13],)"  // Using "In" operator

// All red cards (Hearts OR Diamonds)
"(,0,0,1,1,0,0,2,)"

// 7 of Diamonds specifically
"(,0,0,2,0,1,0,7,)"

// Sevens (value = 7)
"(,1,0,7,)"

// Sixes (value = 6)
"(,1,0,6,)"

// Cards with value >= 10
"(,1,4,10,)"  // Operator 4 = GreaterThanOrEqualTo
```

---

## Grid System

### Cell Numbering
For a grid of width W and height H:
- **Total cells**: W × H
- **Numbering**: Left-to-right, top-to-bottom, starting at 0

**Example 7×7 grid:**
```
 0  1  2  3  4  5  6
 7  8  9 10 11 12 13
14 15 16 17 18 19 20
21 22 23 24 25 26 27
28 29 30 31 32 33 34
35 36 37 38 39 40 41
42 43 44 45 46 47 48
```

**Example 5×3 grid:**
```
 0  1  2  3  4
 5  6  7  8  9
10 11 12 13 14
```


### Table Layout: Symmetry and Room to Play

- **Keep the board symmetric.** Each player's area mirrors the opponent's, and shared cells sit in the
  middle. With an odd width, the middle column is the centre line.
- **Table cards don't go in a single row.** For a 4-card table, use a centred square with a gap cell
  between cards:
  ```
  c . c
  . . .
  c . c
  ```
  or a centred row with the board widened so the row is in the exact middle.
- **Leave room for more cards on the table.** In games where cards pile up on the table (Chkobba,
  Casino, Rummy melds), give the table area several extra empty visible cells around the starting cards,
  so players can lay down cards by hand.
- Label the cells (`"label"`) so players see "Table", "Draw pile", "Alice's captures" on the board.

### Grid Efficiency Guidelines

Grid efficiency should be measured as:
```
Efficiency = (Used Cells / Total Cells) × 100%
```

**Acceptable efficiency ranges:**
- **Excellent**: 60-80% (like Hearts at 70.4%)
- **Good**: 40-60%
- **Acceptable**: 30-40%
- **Poor**: <30% (suggests oversized grid)

**Key insight**: Grid doesn't have to be square! Optimize dimensions to actual needs.

**Example - Blackjack Optimization:**
- 7×7 Grid (49 cells): 11 cells used = 22.4% efficiency ❌
- 7×5 Grid (35 cells): 11 cells used = 31.4% efficiency ✓

### Position Value Format
- **Single position**: `"16"` (string with cell ID)
- **Multiple positions**: `"16,18,24"` (comma-separated string)

### Perspective Rotation
**IMPORTANT**: Cell IDs never change. Perspectives only rotate the visual display.

Example: Cell 0 (top-left in default view)
- **Bottom perspective**: Top-left
- **Top perspective**: Bottom-right (rotated 180°)
- **Right perspective**: Top-right (rotated 90°)
- **Left perspective**: Bottom-left (rotated 270°)

**All players still reference it as cell 0!**


### Multi-Player Grid Layout Patterns

#### 2-Player Vertical Symmetry

**Pattern**: Players on same columns, different rows

**Example (7×5 Blackjack):**
```
 0  1  2  3  4  5  6
 7 [8][9][10][11][12] 13   ← Dealer (row 1, cols 1-5)
14 15 16 17 18 19 20
21[22][23][24][25][26] 27  ← Player (row 3, cols 1-5)
28 29 30 31 32 33 34

Symmetry: Column-aligned (8↔22, 9↔23, 10↔24, 11↔25, 12↔26)
Efficiency: 11 used / 35 total = 31.4%
```

**Key principle**: Vertical mirroring on the same columns creates intuitive spatial relationships.

#### 4-Player Symmetry Patterns

**Pattern 1: Edge Distribution (Small Hands - 2-4 cards)**

Used in Chkobba (3 cards per player):
```
7×7 Grid:
 0  1 [2][3][4] 5  6        ← P3 (Top)
 7  8  9 10 11 12 13
[14]15 16 17 18 19[20]      ← P4 (Left) | P2 (Right)
21 22 23 24 25 26[27]       
[28]29 30 31 32 33[34]      
35 36 37 38 39 40 41
42 43[44][45][46]47 48      ← P1 (Bottom)

P1: 44,45,46 (row 6, center columns)
P2: 20,27,34 (column 6, center rows)
P3: 2,3,4 (row 0, center columns)
P4: 14,21,28 (column 0, center rows)
```

**Pattern 2: Wrapping Layout (Large Hands - 10-13 cards)**

For games requiring many visible cards per player (e.g., Hearts with 13 cards each):
```
9×9 Grid:
 0 [1][2][3][4][5][6][7] 8
[9]10[11][12][13][14][15]16[17]
[18][19]20 21[22]23 24[25][26]
[27][28]29 30 31 32 33[34][35]
[36][37]38 39 40 41[42][43][44]
[45][46]47 48 49 50 51[52][53]
[54][55]56 57 58 59 60[61][62]
[63]64[65][66][67][68][69]70[71]
72[73][74][75][76][77][78][79]80

P1 (South/Bottom - 13 cards): 
   65,66,67,68,69,73,74,75,76,77,78,79,58
   Rows 7-8, spreading left to right

P2 (West/Right - 13 cards):
   17,25,26,34,35,42,43,44,52,53,61,62,71
   Column 8, spreading top to bottom

P3 (North/Top - 13 cards):
   1,2,3,4,5,6,7,11,12,13,14,15,22
   Rows 0-1, spreading left to right

P4 (East/Left - 13 cards):
   9,18,19,27,28,36,37,38,45,46,54,55,63
   Columns 0-1, spreading top to bottom

Center (shared play area):
   31,39,41,49 (cross pattern)

Corner collect piles:
   0 (top-left), 8 (top-right), 72 (bottom-left), 80 (bottom-right)

Efficiency: 57 used / 81 total = 70.4% ✓✓✓
```

**Key insights:**
1. **Wrapping hands** around edges maximizes space for large card counts
2. **Corner positions** perfect for collection piles (equidistant from all players)
3. **Each player's collect pile = corner to their right** (clockwise convention)
4. Players spread **along their edge** (horizontal for top/bottom, vertical for left/right)
5. **Dual-purpose positions**: Position 0 can serve as both deck AND a collect pile when they're mutually exclusive in time

#### Corner Collection Pile Pattern

**The "Corner to Your Right" Convention** (for 4-player games):

**Mapping (Clockwise):**
- P1 (Bottom/South) → Corner to right = 8 (top-right)
- P2 (Right/West) → Corner to right = 72 (bottom-left)
- P3 (Top/North) → Corner to right = 0 (top-left)
- P4 (Left/East) → Corner to right = 80 (bottom-right)

**Why this works:**
- Corners are **equidistant** from all players (fairness)
- **Visually clear** which pile belongs to whom
- **Maximum separation** between piles (no overlap)
- Works in any NxN grid where N is odd

**When to use:**
- Collection piles in trick-taking games
- Score piles where cards accumulate
- "Won cards" areas

---

## Triggers Deep Dive

### GameStart (id: 0)
Triggers once when the game begins.

**Parameters**: None

**Example**:
```json
{
  "id": 0,
  "parameters": []
}
```

**Use case**: Initial setup (shuffle deck, deal cards)

---

### CardMoved (id: 1)
Triggers when cards are moved from one position to another.

**Parameters**:
- `FromPosition` (id: 1): Cell ID where card moved from
- `ToPosition` (id: 2): Cell ID where card moved to
- `CardCount` (id: 0): Number of cards moved

**Example**:
```json
{
  "id": 1,
  "parameters": [
    {"id": 1, "value": "5"},
    {"id": 2, "value": "16"},
    {"id": 0, "value": "1"}
  ]
}
```
Triggers when 1 card moves from cell 5 to cell 16.

---

### DeckCardCount (id: 2)
Triggers based on card count at specific positions, with optional filtering.

**Parameters**:
- `Positions` (id: 3): Comma-separated cell IDs to monitor
- `Filter` (id: 12): Optional card filter (see Filter Syntax)
- Comparison operators (pick ONE):
  - `EqualTo` (id: 7): Count = value
  - `NotEqualTo` (id: 8): Count ≠ value
  - `LessThan` (id: 5): Count < value
  - `GreaterThan` (id: 6): Count > value
- `PositionsRelation` (id: 9): Optional (default: Sum)
  - `"0"` = Sum: Total count across all positions
  - `"1"` = All: All positions must meet condition
  - `"2"` = Any: Any position must meet condition
- `TriggerBehavior` (id: 11): Optional (default for this trigger: `"1"` Continuous, fires after every action while the count matches)
  - `"0"` = On Change: fires once when the count starts to match. **Use `"0"` whenever the rule's actions don't move the counted cards away** (e.g. "who holds the 2 of Clubs leads": it only sets a variable, so Continuous would fire after every action forever and the engine stops the rules after 1000 actions).

**Examples**:

**Check if deck is empty:**
```json
{
  "id": 2,
  "parameters": [
    {"id": 3, "value": "0"},
    {"id": 7, "value": "0"}
  ]
}
```

**Check if positions have 20+ cards total:**
```json
{
  "id": 2,
  "parameters": [
    {"id": 3, "value": "1,5,47,43"},
    {"id": 6, "value": "20"}
  ]
}
```

**Check if positions have 5+ Diamonds:**
```json
{
  "id": 2,
  "parameters": [
    {"id": 3, "value": "1,5,47,43"},
    {"id": 12, "value": "(,0,0,2,)"},
    {"id": 6, "value": "5"}
  ]
}
```

**Check if positions have the 7 of Diamonds:**
```json
{
  "id": 2,
  "parameters": [
    {"id": 3, "value": "1,5,47,43"},
    {"id": 12, "value": "(,0,0,2,0,1,0,7,)"},
    {"id": 7, "value": "1"}
  ]
}
```

---

### Variable (id: 7)
Fires when a variable meets a comparison. Parameters: Variable (19), Player (17) or Team (20) for per-player/per-team variables (default: any), EqualTo (7), NotEqualTo (8), LessThan (5), GreaterThan (6) (values may be formulas), TriggerBehavior (11: "0" on change, "1" continuous). Choices compare by their order.

**Example**: when the Phase variable (id 5) reaches "Play":
```json
{"id": 7, "parameters": [{"id": 19, "value": "5"}, {"id": 7, "value": "Play"}]}
```

### Condition (id: 8)
Fires when a formula is true (see "Formula language"). Parameters: Condition (13), TriggerBehavior (11: "0" fires when it becomes true, "1" while true).

**Example**: someone reaches 21 points:
```json
{"id": 8, "parameters": [{"id": 13, "value": "max([Score]) >= 21"}]}
```

**Example**: team difference above 10 (teams "North-South" and "East-West", team variable "Points"):
```json
{"id": 8, "parameters": [{"id": 13, "value": "abs([Points:North-South] - [Points:East-West]) > 10"}]}
```

### Formula (id: 4)
Triggers when a custom formula evaluates to true.

**Parameters**:
- `Condition` (id: 13): Formula expression

**Example**:
```json
{
  "id": 4,
  "parameters": [
    {"id": 13, "value": "root.positions.at(9).cards.at(0).rank.biggerThan(root.positions.at(14).cards.at(0).rank)"}
  ]
}
```

---

### Manual Triggers (negative IDs)
User-created triggers activated by button clicks.

**Example**:
```json
{
  "id": -1,
  "parameters": []
}
```

References the manual trigger with id: -1 defined in `manualTriggers` array.

---

## Actions Deep Dive

### ShuffleDeck (id: 3)
Shuffles cards at specified positions.

**Parameters**:
- `AtPositions` (id: 5): Comma-separated cell IDs

**Example**: Shuffle deck at position 0
```json
{
  "id": 3,
  "parameters": [
    {"id": 5, "value": "0"}
  ]
}
```

---

### MoveCard (id: 2)
Moves cards between positions.

**Parameters** (mutually exclusive groups):

**Group 1: Source**
- `FromPosition` (id: 1): Single source cell (e.g., "0")
- OR `FromPositions` (id: 7): Multiple source cells (e.g., "0,5,10")

**Group 2: Destination**
- `ToPosition` (id: 2): Single destination cell
- OR `ToPositions` (id: 8): Multiple destination cells

**Allowed combinations**:
- ✅ FromPosition → ToPosition (one-to-one)
- ✅ FromPosition → ToPositions (one-to-many: distribute cards)
- ✅ FromPositions → ToPosition (many-to-one: collect cards)
- ❌ FromPositions → ToPositions (NOT ALLOWED)

**Other parameters**:
- `CardCount` (id: 0): Number of cards **per destination** (and per source)
  - Default: 1
  - **0 = move ALL cards**: only use with a single destination (`ToPosition`). With `ToPositions`, 0 puts every card into the FIRST destination.
  - ⚠️ **With `ToPositions`, CardCount is how many cards EACH listed cell gets.** Total moved = CardCount × number of destinations.
    - Deal 1 card to each of 8 slots: `ToPositions "16,17,18,19,30,31,32,33"` + `CardCount "1"` (8 cards total) ✅
    - Deal 4 cards to each of 2 hands: `ToPositions "10,20"` + `CardCount "4"` (8 cards total) ✅
    - ❌ `ToPositions` with 8 slots + `CardCount "8"` asks for 64 cards: the whole deck gets dealt (8 per slot) and the draw pile is left empty.
  - With `FromPositions` (collect), CardCount is how many cards are taken from EACH source.
- Visibility (pick ONE):
  - `Visibility` (id: 4): Visibility mode
    - `"0"` = Keep: Maintain current visibility (a face-up card stays face up!)
    - `"1"` = Cell: Adopt destination cell's visibility (**DEFAULT, RECOMMENDED**)
    - `"2"` = Visible: Visible to all players
    - `"3"` = Hidden: Hidden from all players
    - `"4"` = Private: Visible only to the player who clicked the button (peeking, drawing a card only you see)
  - OR `VisibleTo` (id: 11): Specific player IDs (e.g., "-1,-3")

**How cards move (stack order):**
- Every cell is a stack. A move always takes cards from the **top** and puts them on the **top** of the destination.
- Actions in a rule run **in order**, and each one sees the result of the previous one.
- **Swap recipe** (replace the card in slot S with the card in holding cell H, old card to discard D):
  1. Move S → D first (old card out, e.g. Visible)
  2. Then move H → S (new card in, e.g. Hidden)
  - ❌ Moving H → S and then S → H moves the SAME card back, because after step 1 the top card of S is the new card. Always empty the target first, then fill it.
- When collecting for a new round, use `Visibility "3"` (Hidden), not `"0"` (Keep): otherwise cards that were face up stay face up inside the draw pile.

**IMPORTANT**:
- **Leave out parameters that repeat their default**: Card Count 1, Visibility "1" (Cell), Steps 1, Amount 1,
  Behavior "0". Only set Visibility to **override** the target cell's visibility: moving onto a visible cell
  needs no Visibility "2", onto a hidden cell no "3". The import also strips such parameters.
- Don't mix `Visibility` with `VisibleTo` (11) / `VisibleToTeams` (17): the lists set the exact viewers
- `Visibility` "4" = only the mover, "5" = the mover's team
- If you've designed grid visibility properly, use default `Visibility: Cell`

**Examples**:

**Deal a 52-card deck evenly to 4 positions (13 each):**
```json
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},
    {"id": 8, "value": "16,18,30,32"},
    {"id": 0, "value": "13"}
  ]
}
```

**Move 1 card from position 5 to 16, visible to all:**
```json
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "5"},
    {"id": 2, "value": "16"},
    {"id": 0, "value": "1"},
    {"id": 4, "value": "2"}
  ]
}
```

**Collect cards from multiple positions to deck:**
```json
{
  "id": 2,
  "parameters": [
    {"id": 7, "value": "16,18,24,30"},
    {"id": 2, "value": "0"},
    {"id": 0, "value": "0"}
  ]
}
```

---

### Set Variable (id: 6)
Sets a variable. Parameters: Variable (12), Value (9: a plain value or a formula), Players (10) / Teams (13) for per-player/per-team variables (none = everyone).

**Example**: reset every player's Score (variable 1):
```json
{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "0"}]}
```

**Example**: the player who pressed the button becomes the current player (variable 3):
```json
{"id": 6, "parameters": [{"id": 12, "value": "3"}, {"id": 9, "value": "me"}]}
```

### Add To Variable (id: 7)
Adds to a Number variable. Parameters: Variable (12), Amount (9, default 1, may be negative or a formula), Players (10) / Teams (13).

**Example**: +1 Score for Player 1:
```json
{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1"}, {"id": 9, "value": "1"}]}
```

**Example**: every player scores their bid times 10 (bare `[Bid]` = that player's bid):
```json
{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "[Bid] * 10"}]}
```

### Advance Variable (id: 8)
Moves a Player variable to the next player (following the Order Player list, default seating order), a Choice variable to the next choice, or adds Steps to a Number. Wraps around. Parameters: Variable (12), Steps (9, default 1; 2 skips one, -1 goes back), Order (14), Players (10) / Teams (13).

**Example**: next player's turn following "Turn order" (variable 2):
```json
{"id": 8, "parameters": [{"id": 12, "value": "3"}, {"id": 14, "value": "2"}]}
```

### Change Player List (id: 9)
Edits a Player list variable. Parameters: Variable (12), Operation (15: "0" reverse, "1" remove player, "2" add player, "3" rotate, "4" shuffle), Player (16: a name, `me`, or `[Current]`).

**Example**: Uno reverse card:
```json
{"id": 9, "parameters": [{"id": 12, "value": "2"}, {"id": 15, "value": "0"}]}
```

---

## Rules & Execution

### Rule Structure
```json
{
  "triggers": [...],  // OR logic: any trigger activates rule
  "actions": [...],   // Execute in order
  "rules": [...]      // Inner rules (AND logic with parent)
}
```

### Trigger Logic
- **Multiple triggers in same rule**: OR logic (any trigger activates)
- **Inner rules**: AND logic (parent trigger + inner trigger both must be true)

**Example**:
```json
{
  "triggers": [{"id": 0}],  // Game Start
  "actions": [...],
  "rules": [
    {
      "triggers": [{"id": 2, ...}],  // Deck count check
      "actions": [...]  // Only executes if BOTH GameStart AND DeckCount conditions met
    }
  ]
}
```

### Execution Order

When an event fires (Game Start or a button), the engine goes **rule by rule, in order**:
1. The rule's own actions.
2. Then the actions of its inner rules whose triggers match, depth-first, in order.
3. Then the next rule with the same trigger.

**Example**:
```
Rule 1 (button -2)          Rule 2 (button -2)
├─ Action A                 └─ Action F
├─ Inner Rule 1.1 (match)
│  └─ Action C
└─ Inner Rule 1.2 (match)
   └─ Action D

Execution order: A → C → D → F
```

So when one button both **scores** and **collects** cards, put the scoring rule **first** (or put scoring
in the inner rules of the first rule): scoring formulas such as `cards(27)` are worked out when their action
runs, and must run before the collect empties those cells.

### State Checking
- Inner rules under a button or Game Start are checked against the state **at the moment of the press**,
  before any action runs. Their "on change" setting doesn't block them there (nothing has changed yet).
- After every action, all rules are checked again against the state before and after that action.

### Trigger Evaluation
- Triggers check after every action (manual, automated, or player card move)
- All rules evaluate; all matching rules execute

### Duplicate Actions
Actions listed in a rule or button **all run**, even identical ones (e.g. two "+1 Score" for two different
reasons both count). Only actions fired automatically by state checks are not queued twice while one is
already waiting (protection against loops).

---

## Common Design Patterns

### Pattern: Accessing the Nth Card from a Deck

Since you cannot directly specify "move the 11th card," use this workaround:

**Problem**: Move card at position N from deck to reveal position

**Solution**:
1. Move (N-1) cards from deck to temporary position
2. Move 1 card from deck to reveal position (this is the Nth card)
3. Move all cards from temporary position back to deck

**Example**: Access the 11th card
```json
{
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 2, "value": "1"},
        {"id": 0, "value": "10"}
      ]
    },
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 2, "value": "31"},
        {"id": 0, "value": "1"}
      ]
    },
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "1"},
        {"id": 2, "value": "0"},
        {"id": 0, "value": "0"}
      ]
    }
  ]
}
```

This pattern is useful for magic tricks, specific card reveals, or any scenario requiring precise card positioning.

---

### Pattern: Controlled Re-Dealing vs Auto Re-Dealing

**Auto Re-Deal Pattern** (immediately re-deals after collection):
```json
{
  "triggers": [{"id": -1, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 7, "value": "10,17,24,31"},
        {"id": 2, "value": "0"}
      ]
    },
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "10,17,24,31"}
      ]
    }
  ]
}
```
**Issue**: Cannot stop the cycle after X iterations

**Controlled Re-Deal Pattern** (separate manual triggers for collect and deal):
```json
// Manual Trigger -1: Collect only
{
  "triggers": [{"id": -1, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 7, "value": "10,17,24,31"},
        {"id": 2, "value": "0"}
      ]
    }
  ]
}

// Manual Trigger -2: Deal only
{
  "triggers": [{"id": -2, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "10,17,24,31"}
      ]
    }
  ]
}
```
**Benefit**: User controls when to deal, allowing for X rounds before final reveal

**Best Practice**: Use auto re-deal for continuous gameplay, use controlled re-deal when you need to break the cycle (magic tricks, limited rounds, conditional progression).

---

### Pattern: Grid Layout Spacing

**Compact Layout** (no gaps):
```
7×7 grid for 21 cards in 3 columns
 0  1  2  3  4  5  6
 7 [8][9][10]11 12 13
14[15][16][17]18 19 20
21[22][23][24]25 26 27
...
```
Columns: 8,15,22... | 9,16,23... | 10,17,24...

**Spaced Layout** (with gaps, recommended):
```
7×9 grid for 21 cards in 3 columns
 0  1  2  3  4  5  6
 7 [8] 9[10]11[12]13
14[15]16[17]18[19]20
21[22]23[24]25[26]27
...
```
Columns: 8,15,22... | 10,17,24... | 12,19,26...

**Key Points**:
- Both approaches work functionally
- Spaced layouts are visually cleaner and easier to read
- Spacing is aesthetic preference, not technical requirement
- **CRITICAL**: Ensure grid visibility matches actual card positions in your rules
- Symmetry is more important than spacing for multi-player games

---

### Pattern: GameStart vs Manual "Start" Trigger

**Using GameStart (id: 0)**:
```json
{
  "triggers": [{"id": 0, "parameters": []}],
  "actions": [
    {"id": 3, "parameters": [{"id": 5, "value": "0"}]},
    {"id": 2, "parameters": [...]}
  ]
}
```
- Automatically executes when game begins
- Good for games that should start immediately
- Cannot control timing

**Using Manual Trigger** (e.g., "Deal" button):
```json
// In manualTriggers array:
{
  "id": -5,
  "name": "Deal",
  "description": "Start the game",
  "visibleTo": [-1]
}

// In rules array:
{
  "triggers": [{"id": -5, "parameters": []}],
  "actions": [
    {"id": 3, "parameters": [{"id": 5, "value": "0"}]},
    {"id": 2, "parameters": [...]}
  ]
}
```
- User controls when game starts
- Better for magic tricks, demonstrations, or when setup is needed
- More explicit control flow

**Best Practice**: Use GameStart for traditional games (War, Blackjack), use manual triggers for controlled experiences (magic tricks, tutorials).

---

### Pattern: Round-Robin Dealing

To deal cards evenly across multiple positions in order:

**Format**: `"pos1,pos2,pos3,pos1,pos2,pos3,..."`

**Example**: Deal 21 cards to 3 columns (7 cards each)
```json
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},
    {"id": 8, "value": "8,10,12,15,17,19,22,24,26,29,31,33,36,38,40,43,45,47,50,52,54"}
  ]
}
```

This deals:
- Card 1 → pos 8 (col1), Card 2 → pos 10 (col2), Card 3 → pos 12 (col3)
- Card 4 → pos 15 (col1), Card 5 → pos 17 (col2), Card 6 → pos 19 (col3)
- ...and so on

**Order matters**: Cards are moved from source deck in order to destinations in order.

---

### Pattern: Collection Order for Middle Placement

When you need to place a selected group in the middle of a collection:

**Scenario**: 3 columns, user selects one, that column must end up in the middle.

**Solutions**:
- **Column 1 selected**: Collect Col2, Col3, Col1 → puts Col1 in middle
- **Column 2 selected**: Collect Col1, Col3, Col2 → puts Col2 in middle
- **Column 3 selected**: Collect Col1, Col2, Col3 → puts Col3 in middle

**Example** (Column 1 selected):
```json
{
  "id": 2,
  "parameters": [
    {"id": 7, "value": "10,17,24,31,38,45,52,12,19,26,33,40,47,54,8,15,22,29,36,43,50"},
    {"id": 2, "value": "0"}
  ]
}
```

The order lists: Col2 positions, then Col3 positions, then Col1 positions.

**Application**: Used in the 21 Card Trick and similar mathematical card tricks where position determines outcome.

---

### Anti-Pattern 11: Inefficient Grid Layout

**❌ WRONG**: Wasting space with unnecessary rows/columns
```json
{
  "width": 7,
  "height": 7,  // 49 cells total
  "grid": {
    "0": {"id": 0, "visibility": 3, "visibleTo": []},  // Deck (top-left corner)
    // Dealer hand at row 2
    "16": {"id": 16, "visibility": 3, "visibleTo": []},  // Hole card
    "17": {"id": 17, "visibility": 2, "visibleTo": []},
    "18": {"id": 18, "visibility": 2, "visibleTo": []},
    // Player hand at row 6 (different columns than dealer)
    "44": {"id": 44, "visibility": 2, "visibleTo": []},
    "45": {"id": 45, "visibility": 2, "visibleTo": []},
    "46": {"id": 46, "visibility": 2, "visibleTo": []}
    // 2 full unused rows top/bottom
    // 1 unused column on left
    // No vertical symmetry between dealer/player
  }
}
```
**Why it fails**:
- Wasted space (25+ unused cells)
- No visual symmetry (confusing for players)
- Dealer and player on different columns (asymmetric)

**✅ CORRECT**: Efficient, symmetric layout
```json
{
  "width": 7,
  "height": 5,  // 35 cells total (30% smaller)
  "grid": {
    "0": {"id": 0, "visibility": 3, "visibleTo": []},  // Deck
    // Dealer hand at row 1, columns 2-5
    "9": {"id": 9, "visibility": 3, "visibleTo": []},   // Hole card
    "10": {"id": 10, "visibility": 2, "visibleTo": []},
    "11": {"id": 11, "visibility": 2, "visibleTo": []},
    "12": {"id": 12, "visibility": 2, "visibleTo": []},
    // Player hand at row 3, columns 1-5 (symmetric!)
    "22": {"id": 22, "visibility": 2, "visibleTo": []},
    "23": {"id": 23, "visibility": 2, "visibleTo": []},
    "24": {"id": 24, "visibility": 2, "visibleTo": []},
    "25": {"id": 25, "visibility": 2, "visibleTo": []},
    "26": {"id": 26, "visibility": 2, "visibleTo": []}
  }
}
```
**Why it works**:
- Minimal unused space
- Vertical symmetry (player mirrors dealer)
- Clean spacing between hands
- Grid size matches actual needs

---

## Anti-Patterns (Common Mistakes)

This section shows **what NOT to do** and **why it fails**. Learning from mistakes is crucial for LLM reliability.

### Anti-Pattern 1: Grid Visibility Mismatch

**❌ WRONG**: Grid visibility doesn't match rule positions
```json
{
  "grid": {
    "1": {"id": 1, "visibility": 2, "visibleTo": []},  // Position 1 visible
    "2": {"id": 2, "visibility": 2, "visibleTo": []},  // Position 2 visible
    "3": {"id": 3, "visibility": 2, "visibleTo": []}   // Position 3 visible
  },
  "rules": [{
    "triggers": [{"id": -1, "parameters": []}],
    "actions": [{
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "8,10,12"}  // Dealing to positions 8,10,12 but they're HIDDEN!
      ]
    }]
  }]
}
```
**Why it fails**: Cards are dealt to positions 8,10,12 which are hidden, while positions 1,2,3 are visible but empty.

**✅ CORRECT**: Grid visibility matches rule positions
```json
{
  "grid": {
    "8": {"id": 8, "visibility": 2, "visibleTo": []},   // Position 8 visible
    "10": {"id": 10, "visibility": 2, "visibleTo": []}, // Position 10 visible
    "12": {"id": 12, "visibility": 2, "visibleTo": []}  // Position 12 visible
  },
  "rules": [{
    "actions": [{
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "8,10,12"}  // Matches grid visibility!
      ]
    }]
  }]
}
```

---

### Anti-Pattern 2: Auto-Redeal Without Exit

**❌ WRONG**: Cannot stop the cycle
```json
{
  "triggers": [{"id": -1, "parameters": []}],  // User selects column
  "actions": [
    {
      "id": 2,  // Collect cards
      "parameters": [
        {"id": 7, "value": "8,15,22,10,17,24,12,19,26"},
        {"id": 2, "value": "0"}
      ]
    },
    {
      "id": 2,  // Re-deal immediately
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "8,10,12,15,17,19,22,24,26"}
      ]
    }
  ]
}
```
**Why it fails**: After user selects a column 3 times, cards are automatically re-dealt. No way to reveal the final card.

**✅ CORRECT**: Separate triggers for control
```json
{
  "triggers": [{"id": -1, "parameters": []}],  // User selects column
  "actions": [
    {
      "id": 2,  // Collect only
      "parameters": [
        {"id": 7, "value": "8,15,22,10,17,24,12,19,26"},
        {"id": 2, "value": "0"}
      ]
    }
  ]
},
{
  "triggers": [{"id": -5, "parameters": []}],  // Separate "Deal" button
  "actions": [
    {
      "id": 2,  // Deal when user clicks
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "8,10,12,15,17,19,22,24,26"}
      ]
    }
  ]
}
```
**Why it works**: User can select column 3 times, then click "Reveal" instead of "Deal" for 4th action.

---

### Anti-Pattern 3: Wrong Parameter Mutual Exclusivity

**❌ WRONG**: Using mutually exclusive parameters together
```json
{
  "id": 2,  // MoveCard
  "parameters": [
    {"id": 1, "value": "0"},       // FromPosition
    {"id": 7, "value": "5,10,15"}, // FromPositions (CONFLICT!)
    {"id": 2, "value": "20"}       // ToPosition
  ]
}
```
**Why it fails**: `FromPosition` and `FromPositions` are mutually exclusive. Engine doesn't know which to use.

**✅ CORRECT**: Use only one source parameter
```json
{
  "id": 2,
  "parameters": [
    {"id": 7, "value": "5,10,15"}, // FromPositions (plural)
    {"id": 2, "value": "20"}        // ToPosition (singular) - many to one
  ]
}
```

---

### Anti-Pattern 4: Missing CardCount for "Move All"

**❌ WRONG**: Trying to move all cards without specifying
```json
{
  "id": 2,
  "parameters": [
    {"id": 7, "value": "1,2,3,4,5"},
    {"id": 2, "value": "0"}
    // Missing CardCount parameter!
  ]
}
```
**Why it fails**: Default CardCount is 1, so only 1 card (the top one) moves from each position.

**✅ CORRECT**: Explicitly set CardCount to 0
```json
{
  "id": 2,
  "parameters": [
    {"id": 7, "value": "1,2,3,4,5"},
    {"id": 2, "value": "0"},
    {"id": 0, "value": "0"}  // CardCount = 0 means "move all"
  ]
}
```

---

### Anti-Pattern 5: Invalid FromPositions + ToPositions Combo

**❌ WRONG**: Many-to-many not supported
```json
{
  "id": 2,
  "parameters": [
    {"id": 7, "value": "1,5,10"},   // FromPositions (3 sources)
    {"id": 8, "value": "20,25,30"}  // ToPositions (3 destinations)
  ]
}
```
**Why it fails**: Engine doesn't support many-to-many distribution. Unclear how to map cards.

**✅ CORRECT**: Use many-to-one or one-to-many
```json
// Many-to-one (collect cards)
{
  "id": 2,
  "parameters": [
    {"id": 7, "value": "1,5,10"},  // FromPositions
    {"id": 2, "value": "0"}         // ToPosition (singular)
  ]
}

// One-to-many (distribute cards)
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},           // FromPosition (singular)
    {"id": 8, "value": "20,25,30"}     // ToPositions (plural)
  ]
}
```

---

### Anti-Pattern 6: Mixing Visibility Parameters

**❌ WRONG**: Using both Visibility and VisibleTo
```json
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},
    {"id": 2, "value": "10"},
    {"id": 4, "value": "2"},        // Visibility = Visible to all
    {"id": 11, "value": "-1,-3"}    // VisibleTo = Specific players (CONFLICT!)
  ]
}
```
**Why it fails**: Contradictory instructions - visible to all vs. specific players.

**✅ CORRECT**: Use only one visibility control
```json
// Option 1: Use VisibleTo for specific players
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},
    {"id": 2, "value": "10"},
    {"id": 11, "value": "-1,-3"}  // Only VisibleTo
  ]
}

// Option 2: Use Visibility mode
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},
    {"id": 2, "value": "10"},
    {"id": 4, "value": "1"}  // Cell visibility (recommended default)
  ]
}
```

---

### Anti-Pattern 7: Wrong Filter Syntax

**❌ WRONG**: Missing commas or wrong structure
```json
{
  "id": 2,  // DeckCardCount
  "parameters": [
    {"id": 3, "value": "1,5,10"},
    {"id": 12, "value": "(0,0,2)"}  // Missing leading/trailing commas!
  ]
}
```
**Why it fails**: Filter format must be `(,ref,op,val,)` with leading and trailing commas.

**✅ CORRECT**: Proper filter format
```json
{
  "id": 2,
  "parameters": [
    {"id": 3, "value": "1,5,10"},
    {"id": 12, "value": "(,0,0,2,)"}  // Correct: (,ref,op,val,)
  ]
}
```

---

### Anti-Pattern 8: Non-existent Player IDs

**❌ WRONG**: Referencing undefined players
```json
{
  "players": [
    {"id": -1, "role": "Player 1", "perspective": 1},
    {"id": -2, "role": "Player 2", "perspective": 4}
  ],
  "rules": [{
    "actions": [{
      "id": 7,  // Add To Variable (Score)
      "parameters": [
        {"id": 12, "value": "1"},
        {"id": 10, "value": "-1,-2,-3,-4"}  // Players -3 and -4 don't exist!
      ]
    }]
  }]
}
```
**Why it fails**: Players -3 and -4 are not defined in the players array.

**✅ CORRECT**: Only reference defined players
```json
{
  "players": [
    {"id": -1, "role": "Player 1", "perspective": 1},
    {"id": -2, "role": "Player 2", "perspective": 4}
  ],
  "rules": [{
    "actions": [{
      "id": 7,  // Add To Variable (Score)
      "parameters": [
        {"id": 12, "value": "1"},
        {"id": 10, "value": "-1,-2"}  // Only defined players
      ]
    }]
  }]
}
```

---

### Anti-Pattern 9: Incorrect Round-Robin Order

**❌ WRONG**: Random position order
```json
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},
    {"id": 8, "value": "8,12,10,15,19,17"}  // Wrong order!
  ]
}
```
**Why it fails**: Cards don't distribute evenly. You want: col1, col2, col3, col1, col2, col3...

**✅ CORRECT**: Proper round-robin sequence
```json
{
  "id": 2,
  "parameters": [
    {"id": 1, "value": "0"},
    {"id": 8, "value": "8,10,12,15,17,19"}  // Correct: repeating col1,col2,col3 pattern
  ]
}
```
**Pattern**: `col1_row1, col2_row1, col3_row1, col1_row2, col2_row2, col3_row2, ...`

---

### Anti-Pattern 10: Infinite Loop

**❌ WRONG**: Trigger causes action that triggers itself
```json
{
  "triggers": [{
    "id": 1,  // CardMoved
    "parameters": [
      {"id": 1, "value": "0"},  // From position 0
      {"id": 2, "value": "10"}  // To position 10
    ]
  }],
  "actions": [{
    "id": 2,  // MoveCard
    "parameters": [
      {"id": 1, "value": "10"}, // From position 10
      {"id": 2, "value": "0"}   // Back to position 0 (INFINITE LOOP!)
    ]
  }]
}
```
**Why it fails**: Moving card from 0→10 triggers action that moves 10→0, which triggers 0→10 again...

**✅ CORRECT**: Use different positions or add conditions
```json
{
  "triggers": [{
    "id": 1,
    "parameters": [
      {"id": 1, "value": "0"},
      {"id": 2, "value": "10"}
    ]
  }],
  "actions": [{
    "id": 2,
    "parameters": [
      {"id": 1, "value": "10"},
      {"id": 2, "value": "20"}  // Different destination, breaks loop
    ]
  }]
}
```

---

## Decision Trees

Decision trees help LLMs choose the right pattern for a given scenario.

### Decision Tree 1: Grid Layout Design

```
Start: How many players?
│
├─ 1 player
│  └─ Need columns? 
│     ├─ Yes → Use 7×N grid (N = enough height for columns)
│     └─ No → Use minimal grid for needed positions
│
├─ 2 players
│  └─ Facing each other?
│     ├─ Yes → 7×7, perspectives Bottom(1) + Top(2), symmetric layout
│     └─ No (side by side) → 9×5, perspectives Bottom(1) + Bottom(1)
│
├─ 3 players
│  └─ 7×7, perspectives Bottom(1) + Right(4) + Top(2), triangular layout
│
├─ 4 players
│  └─ 7×7, perspectives Bottom(1) + Right(4) + Top(2) + Left(3)
│     Center = shared, edges = private
│
└─ 5-6 players
   └─ 9×9 grid, distribute perspectives evenly
      Prioritize symmetry over spacing
```

### Decision Tree 2: Trigger Selection

```
What should trigger the rule?
│
├─ Game beginning
│  └─ Use GameStart (id: 0) for auto-start
│     OR Manual trigger (id: -X) for controlled start
│
├─ Player moves card manually
│  └─ Use CardMoved (id: 1)
│     Specify FromPosition, ToPosition, CardCount
│
├─ Deck count reaches threshold
│  └─ Use DeckCardCount (id: 2)
│     Need specific cards? → Add Filter parameter
│     Multiple positions? → Set PositionsRelation
│
├─ Score / variable condition
│  ├─ One variable compared to a value → Variable (id: 7)
│  └─ Anything combined (max, sums, differences, cards(n)) → Condition (id: 8)
│
├─ Player clicks button
│  └─ Manual trigger (id: -1, -2, -3...)
│     Define in manualTriggers array
│
└─ Custom formula
   └─ Use Formula (id: 4)
      Write formula in Condition parameter
```

### Decision Tree 3: Card Movement Pattern

```
How should cards move?
│
├─ One position → One position
│  └─ FromPosition (id:1) → ToPosition (id:2)
│     Example: {"id":1,"value":"0"}, {"id":2,"value":"10"}
│
├─ One position → Multiple positions (distribute)
│  └─ FromPosition (id:1) → ToPositions (id:8)
│     Example: {"id":1,"value":"0"}, {"id":8,"value":"10,20,30"}
│
├─ Multiple positions → One position (collect)
│  └─ FromPositions (id:7) → ToPosition (id:2)
│     Example: {"id":7,"value":"10,20,30"}, {"id":2,"value":"0"}
│
├─ Multiple positions → Multiple positions
│  └─ ❌ NOT SUPPORTED
│     Split into multiple actions:
│     1. Collect all to temp position
│     2. Distribute from temp to final positions
│
└─ Move ALL cards?
   └─ Add CardCount (id:0) = "0"
      Example: {"id":0,"value":"0"}
```

### Decision Tree 4: Visibility Strategy

```
What visibility do moved cards need?
│
├─ Should adopt destination cell's visibility
│  └─ ✅ RECOMMENDED: Visibility (id:4) = "1" (Cell)
│     Let grid visibility settings control it
│
├─ Should stay same as before move
│  └─ Visibility (id:4) = "0" (Keep)
│
├─ Should be visible to all
│  └─ Visibility (id:4) = "2" (Visible)
│
├─ Should be hidden from all
│  └─ Visibility (id:4) = "3" (Hidden)
│
├─ Should be seen only by the player who clicked (peek, private draw)
│  └─ Visibility (id:4) = "4" (Private)
│
└─ Should be visible to specific players
   └─ VisibleTo (id:11) = "-1,-3"
      ⚠️ Don't mix with Visibility parameter
```

### Decision Tree 5: Re-deal Control

```
After collecting cards, should they auto-redeal?
│
├─ Yes, always redeal immediately
│  └─ Combine collect + deal in same action sequence
│     {triggers: [...], actions: [collectAction, dealAction]}
│
└─ No, need control (stop after X rounds)
   └─ Separate triggers:
      Trigger -1: Collect only
      Trigger -2: Deal only
      User controls when to deal vs. when to reveal/end
```

### Decision Tree 6: Accessing Specific Card Position

```
Need to access the Nth card in a deck?
│
├─ N = 1 (first card)
│  └─ Direct move: FromPosition="0", ToPosition="X", CardCount="1"
│
├─ N = all cards
│  └─ Direct move: FromPosition="0", ToPosition="X", CardCount="0"
│
└─ N = specific position (e.g., 11th card)
   └─ Use temporary position pattern:
      Action 1: Move (N-1) cards to temp position
      Action 2: Move 1 card to target (this is the Nth card)
      Action 3: Move all from temp back to original
```

---


## Game Feasibility Analysis

### What the engine does and doesn't do (v0.27)

**Automatic** (build these with rules, never leave them to players):
- Turn order, phases, rounds, dealers, "winner leads" (variables, Advance Variable, `availableWhen`).
- Comparing and adding up cards: card variables with `[X:cell]` and `total()` (War battles, Blackjack totals and busts, trick penalties, card values).
- Counting cards, ranks and suits at cells (`cards()`, `rank()`, `suit()`), scores, win checks, game over (Phase + Show Message).
- Who may move which cards and when (move permissions).

**Left to players** (say so in one line under "How to play"):
- Rules about the card a player is about to play (follow suit, match the discard's suit or rank, build down in alternating colours): permissions can't look at the card being moved yet.
- Choosing something when pressing a button (which player to ask in Go Fish, which suit an 8 names in Crazy Eights).
- Moving several cards at once by hand (a run in Solitaire, a meld in Rummy): use a button or move them one by one.

Every classic card game is buildable; the items above are played on trust. Hearts, Spades, Euchre, Crazy Eights, Rummy and Solitaire are all fine.

---

## Complete Example: Chkobba

### Game Overview
- 4 players in 2 teams (Top/Bottom vs Left/Right)
- 40-card deck (A-7, J, Q, K in 4 suits)
- Players capture cards from center
- Scoring: majority cards, majority diamonds, 7 of diamonds, majority sevens

### Grid Layout (7×7)
```
Position Map:
 0  1  2  3  4  5  6
 7  8  9 10 11 12 13
14 15 16 17 18 19 20
21 22 23 24 25 26 27
28 29 30 31 32 33 34
35 36 37 38 39 40 41
42 43 44 45 46 47 48

Visibility:
- Center (16,17,18,23,24,25,30,31,32): All players
- Player 1 (Bottom): 44,45,46
- Player 2 (Right): 20,27,34
- Player 3 (Top): 2,3,4
- Player 4 (Left): 14,21,28
- Position 0: Deck (hidden)
- Rest: Hidden
```

### Players
```json
"players": [
  {"id": -1, "role": "Player 1", "perspective": 1},
  {"id": -2, "role": "Player 2", "perspective": 4},
  {"id": -3, "role": "Player 3", "perspective": 2},
  {"id": -4, "role": "Player 4", "perspective": 3}
]
```

### Manual Triggers
```json
"manualTriggers": [
  {
    "id": -1,
    "name": "Collect Cards",
    "description": "Collects all cards and calculates scores",
    "visibleTo": [-1]
  },
  {
    "id": -2,
    "name": "Reset Scores",
    "visibleTo": [-1]
  }
]
```

### Rule 1: Game Start - Shuffle & Deal
```json
{
  "triggers": [{"id": 0, "parameters": []}],
  "actions": [
    {
      "id": 3,
      "parameters": [{"id": 5, "value": "0"}]
    },
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "18,16,30,32"}
      ]
    }
  ],
  "rules": []
}
```

### Rule 2: Deck Empty Check
```json
{
  "triggers": [
    {
      "id": 2,
      "parameters": [
        {"id": 3, "value": "3,4,28,2,20,27,34,46,45,44,21,14"},
        {"id": 7, "value": "0"}
      ]
    }
  ],
  "actions": [],
  "rules": [
    {
      "triggers": [
        {
          "id": 2,
          "parameters": [
            {"id": 3, "value": "0"},
            {"id": 6, "value": "0"}
          ]
        }
      ],
      "actions": [
        {
          "id": 2,
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 8, "value": "3,4,28,34,2,27,20,45,46,44,21,14"}
          ]
        }
      ],
      "rules": []
    }
  ]
}
```

### Rule 3: Reset Scores
(The game declares the Score variable: `"variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0", "options": [], "visibility": {"audiences": [0], "playerIds": [], "teamIds": []}}]` and `"modules": ["variables"]`.)
```json
{
  "triggers": [{"id": -2, "parameters": []}],
  "actions": [
    {
      "id": 6,
      "parameters": [
        {"id": 12, "value": "1"},
        {"id": 9, "value": "0"}
      ]
    }
  ],
  "rules": []
}
```

### Rule 4: Collect Cards & Score (Simplified)
Team 1 positions: 1,5,47,43
Team 2 positions: 7,13,41,35

```json
{
  "triggers": [{"id": -1, "parameters": []}],
  "actions": [
    // Collect all cards
    {
      "id": 2,
      "parameters": [
        {"id": 7, "value": "42,43,44,45,46,47,48,41,40,39,38,37,36,35,28,29,30,31,32,33,34,27,26,25,24,23,22,21,14,15,16,17,18,19,20,13,12,11,10,9,8,7,1,2,3,4,5,6"},
        {"id": 2, "value": "0"},
        {"id": 0, "value": "0"}
      ]
    },
    // Shuffle
    {"id": 3, "parameters": [{"id": 5, "value": "0"}]},
    // Deal again
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "16,18,32,30"}
      ]
    }
  ],
  "rules": [
    // Team 1: Check 20+ cards
    {
      "triggers": [
        {
          "id": 2,
          "parameters": [
            {"id": 3, "value": "1,5,47,43"},
            {"id": 6, "value": "20"}
          ]
        }
      ],
      "actions": [
        {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1,-3"}]}
      ],
      "rules": []
    },
    // Team 1: Check 5+ Diamonds
    {
      "triggers": [
        {
          "id": 2,
          "parameters": [
            {"id": 3, "value": "1,5,47,43"},
            {"id": 12, "value": "(,0,0,2,)"},
            {"id": 6, "value": "5"}
          ]
        }
      ],
      "actions": [
        {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1,-3"}]}
      ],
      "rules": []
    },
    // Team 1: Check 7 of Diamonds
    {
      "triggers": [
        {
          "id": 2,
          "parameters": [
            {"id": 3, "value": "1,5,47,43"},
            {"id": 12, "value": "(,0,0,2,0,1,0,7,)"},
            {"id": 7, "value": "1"}
          ]
        }
      ],
      "actions": [
        {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1,-3"}]}
      ],
      "rules": []
    },
    // Team 1: Check 3+ Sevens
    {
      "triggers": [
        {
          "id": 2,
          "parameters": [
            {"id": 12, "value": "(,1,0,7,)"},
            {"id": 6, "value": "2"},
            {"id": 3, "value": "1,5,47,43"}
          ]
        }
      ],
      "actions": [
        {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1,-3"}]}
      ],
      "rules": []
    },
    // Team 1: Check 2 Sevens + 3 Sixes
    {
      "triggers": [
        {
          "id": 2,
          "parameters": [
            {"id": 3, "value": "5,1,47,43"},
            {"id": 5, "value": "2"},
            {"id": 12, "value": "(,1,0,7,)"}
          ]
        }
      ],
      "actions": [],
      "rules": [
        {
          "triggers": [
            {
              "id": 2,
              "parameters": [
                {"id": 3, "value": "43,47,5,1"},
                {"id": 12, "value": "(,1,0,6,)"},
                {"id": 6, "value": "2"}
              ]
            }
          ],
          "actions": [
            {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1,-3"}]}
          ],
          "rules": []
        }
      ]
    }
    // ... (Repeat for Team 2 with positions 7,13,41,35 and players -2,-4)
  ]
}
```

---

## Complete Example: 21 Card Trick

### Overview
The 21 Card Trick is a classic mathematical card trick where:
1. 21 cards are dealt into 3 columns of 7 cards each
2. Player thinks of a card and tells which column it's in
3. Cards are collected with the selected column in the middle, then re-dealt
4. After 3 rounds, the player's card is guaranteed to be at position 11
5. The magician reveals the card

**Mathematical principle**: By repeatedly placing the selected column in the middle and re-dealing, the card converges to the center position through a binary search-like process.

### Grid Layout (7×9)
```
 0  1  2  3  4  5  6
 7 [8] 9[10]11[12]13      ← Column positions: 8, 10, 12
14[15]16[17]18[19]20
21[22]23[24]25[26]27
28[29]30[31]32[33]34      ← Position 31: Reveal position
35[36]37[38]39[40]41
42[43]44[45]46[47]48
49[50]51[52]53[54]55
56 57 58 59 60 61 62

Position 0: Hidden deck
Columns (all visible):
- Column 1: 8, 15, 22, 29, 36, 43, 50
- Column 2: 10, 17, 24, 31, 38, 45, 52
- Column 3: 12, 19, 26, 33, 40, 47, 54
Position 1: Temporary holding area (hidden)
Position 31: Reveal position (visible)
Rest: Hidden
```

**Note**: The spaced layout (7×9 instead of minimal 7×7) provides visual clarity. Columns could be adjacent (8,9,10 / 15,16,17 / etc.) and still function correctly.

### Starting Deck
```json
"startingDeck": [
  {"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1},
  {"value": 4, "suit": 1}, {"value": 5, "suit": 1}, {"value": 6, "suit": 1},
  {"value": 7, "suit": 1}, {"value": 1, "suit": 2}, {"value": 2, "suit": 2},
  {"value": 3, "suit": 2}, {"value": 4, "suit": 2}, {"value": 5, "suit": 2},
  {"value": 6, "suit": 2}, {"value": 7, "suit": 2}, {"value": 1, "suit": 3},
  {"value": 2, "suit": 3}, {"value": 3, "suit": 3}, {"value": 4, "suit": 3},
  {"value": 5, "suit": 3}, {"value": 6, "suit": 3}, {"value": 7, "suit": 3}
]
```
21 unique cards (Ace through 7 in 3 suits).

### Players
```json
"players": [
  {
    "id": -1,
    "role": "Player",
    "description": "The person performing the trick",
    "perspective": 1
  }
]
```
Single player magic trick.

### Manual Triggers
```json
"manualTriggers": [
  {
    "id": -5,
    "name": "Deal",
    "description": "Deal the cards to start the trick",
    "visibleTo": [-1]
  },
  {
    "id": -1,
    "name": "Column 1 (Left)",
    "description": "My card is in the LEFT column",
    "visibleTo": [-1]
  },
  {
    "id": -2,
    "name": "Column 2 (Middle)",
    "description": "My card is in the MIDDLE column",
    "visibleTo": [-1]
  },
  {
    "id": -3,
    "name": "Column 3 (Right)",
    "description": "My card is in the RIGHT column",
    "visibleTo": [-1]
  },
  {
    "id": -4,
    "name": "Reveal My Card!",
    "description": "After 3 rounds, click to reveal your card",
    "visibleTo": [-1]
  }
]
```

### Rule 1: Initial Deal (Manual Trigger -5)
```json
{
  "triggers": [{"id": -5, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "8,10,12,15,17,19,22,24,26,29,31,33,36,38,40,43,45,47,50,52,54"}
      ]
    }
  ],
  "rules": []
}
```
**Action**: Round-robin deal 21 cards from deck to the 3 columns.
- Card 1 → pos 8 (col1), Card 2 → pos 10 (col2), Card 3 → pos 12 (col3)
- Card 4 → pos 15 (col1), Card 5 → pos 17 (col2), Card 6 → pos 19 (col3)
- ...continues until all 21 cards are dealt (7 per column)

**Note**: Uses manual trigger instead of GameStart to give user control over when to begin.

### Rule 2: Column 1 Selected (Manual Trigger -1)
```json
{
  "triggers": [{"id": -1, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 7, "value": "10,17,24,31,38,45,52,12,19,26,33,40,47,54,8,15,22,29,36,43,50"},
        {"id": 2, "value": "0"}
      ]
    }
  ],
  "rules": []
}
```
**Action**: Collect cards with Column 1 in the middle:
- First collect Column 2: 10,17,24,31,38,45,52
- Then collect Column 3: 12,19,26,33,40,47,54
- Finally collect Column 1: 8,15,22,29,36,43,50

Cards go back to deck in this order, positioning Column 1 cards in the middle of the stack.

**Note**: No automatic re-deal. User must press "Deal" again or another column button for next round.

### Rule 3: Column 2 Selected (Manual Trigger -2)
```json
{
  "triggers": [{"id": -2, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 7, "value": "8,15,22,29,36,43,50,12,19,26,33,40,47,54,10,17,24,31,38,45,52"},
        {"id": 2, "value": "0"}
      ]
    }
  ],
  "rules": []
}
```
**Action**: Collect cards with Column 2 in the middle:
- Column 1, Column 3, Column 2

### Rule 4: Column 3 Selected (Manual Trigger -3)
```json
{
  "triggers": [{"id": -3, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 7, "value": "8,15,22,29,36,43,50,10,17,24,31,38,45,52,12,19,26,33,40,47,54"},
        {"id": 2, "value": "0"}
      ]
    }
  ],
  "rules": []
}
```
**Action**: Collect cards with Column 3 in the middle:
- Column 1, Column 2, Column 3

### Rule 5: Reveal Card (Manual Trigger -4)
```json
{
  "triggers": [{"id": -4, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 2, "value": "1"},
        {"id": 0, "value": "10"}
      ]
    },
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "31"}
      ]
    },
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "1"},
        {"id": 2, "value": "0"},
        {"id": 0, "value": "0"}
      ]
    }
  ],
  "rules": []
}
```
**Actions** (using the "Nth card access" pattern):
1. Move first 10 cards from deck (position 0) to temporary position 1
2. Move 1 card from deck to reveal position 31 (this is the 11th card - the player's card!)
3. Move all cards from temporary position 1 back to deck

**Result**: The 11th card from the deck is now visible at position 31.

### Rule 6: Game Start - Collect and Shuffle
```json
{
  "triggers": [{"id": 0, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 7, "value": "8,15,22,36,29,43,50,10,17,24,31,38,45,52,12,19,26,33,40,47,54"},
        {"id": 2, "value": "0"}
      ]
    },
    {
      "id": 3,
      "parameters": [{"id": 5, "value": "0"}]
    }
  ],
  "rules": []
}
```
**Actions**:
1. Collect any remaining cards from the grid back to deck
2. Shuffle the deck

**Purpose**: Reset the trick for a new round.

### How to Play
1. **Start**: GameStart automatically collects/shuffles. Click "Deal" to begin.
2. **Round 1**: Player thinks of a card, clicks which column it's in
3. **Re-deal**: Click "Deal" again
4. **Round 2**: Player clicks which column their card is in
5. **Re-deal**: Click "Deal" again
6. **Round 3**: Player clicks which column their card is in
7. **Reveal**: Click "Reveal My Card!" - the card appears at position 31

### Key Design Decisions

**Why separate Deal trigger instead of auto re-deal?**
- If column selection triggers automatically re-dealt, there would be no way to stop after 3 rounds
- Controlled re-dealing allows the user to proceed at their own pace
- After 3 column selections, user knows to click "Reveal" instead of dealing again

**Why use position 31 for reveal?**
- It's in the center of the grid, making it visually prominent
- The position is normally hidden, so the reveal is dramatic

**Why 7×9 grid instead of 7×7?**
- Aesthetic preference: spacing between columns looks cleaner
- Could use 7×7 with columns at positions 8,9,10 / 15,16,17 / etc. and it would work identically
- Symmetry is more important than spacing for UX

**Complete Grid Visibility**:
```json
"grid": {
  "0": {"id": 0, "visibility": 3, "visibleTo": []},  // Hidden deck
  "1": {"id": 1, "visibility": 3, "visibleTo": []},  // Hidden temp
  "8": {"id": 8, "visibility": 2, "visibleTo": []},  // Visible col1
  "10": {"id": 10, "visibility": 2, "visibleTo": []},  // Visible col2
  "12": {"id": 12, "visibility": 2, "visibleTo": []},  // Visible col3
  // ... (repeat for all column positions)
  "31": {"id": 31, "visibility": 2, "visibleTo": []},  // Visible reveal
  // ... (all other positions hidden)
}
```

---

## More Examples by Game Type

Learning from diverse examples significantly improves LLM pattern recognition. Each game type has common structural patterns.

### Example Type 1: Simple Draw Game (War)

**Characteristics**: 2 players, automatic gameplay, simple scoring

**Minimal Configuration**:
```json
{
  "width": 5,
  "height": 3,
  "startingDeck": [/* 52 standard cards */],
  "players": [
    {"id": -1, "role": "Player 1", "perspective": 1},
    {"id": -2, "role": "Player 2", "perspective": 2}
  ],
  "grid": {
    "0": {"id": 0, "visibility": 3, "visibleTo": []},     // Deck (hidden)
    "1": {"id": 1, "visibility": 4, "visibleTo": [-1]},   // P1 hand (private)
    "2": {"id": 2, "visibility": 4, "visibleTo": [-2]},   // P2 hand (private)
    "6": {"id": 6, "visibility": 2, "visibleTo": []},     // P1 play area (visible)
    "8": {"id": 8, "visibility": 2, "visibleTo": []}      // P2 play area (visible)
  },
  "manualTriggers": [
    {"id": -1, "name": "Draw Cards", "visibleTo": [-1, -2]}
  ],
  "rules": [
    {
      "triggers": [{"id": 0, "parameters": []}],  // GameStart
      "actions": [
        {"id": 3, "parameters": [{"id": 5, "value": "0"}]},  // Shuffle
        {
          "id": 2,  // Deal all cards alternating to P1, P2
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 8, "value": "1,2"},
            {"id": 0, "value": "0"}
          ]
        }
      ]
    },
    {
      "triggers": [{"id": -1, "parameters": []}],  // Draw Cards button
      "actions": [
        {
          "id": 2,  // P1 plays card
          "parameters": [
            {"id": 1, "value": "1"},
            {"id": 2, "value": "6"},
            {"id": 0, "value": "1"}
          ]
        },
        {
          "id": 2,  // P2 plays card
          "parameters": [
            {"id": 1, "value": "2"},
            {"id": 2, "value": "8"},
            {"id": 0, "value": "1"}
          ]
        }
      ],
      "rules": [
        {
          "triggers": [
            {
              "id": 4,  // Formula: P1's card > P2's card
              "parameters": [
                {"id": 13, "value": "root.positions.at(6).cards.at(0).rank.biggerThan(root.positions.at(8).cards.at(0).rank)"}
              ]
            }
          ],
          "actions": [
            {
              "id": 2,  // P1 takes both cards
              "parameters": [
                {"id": 7, "value": "6,8"},
                {"id": 2, "value": "1"},
                {"id": 0, "value": "0"}
              ]
            },
            {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1"}]}  // +1 point to P1
          ]
        }
      ]
    }
  ]
}
```

**Key Patterns**:
- Private hands using `visibility: 4, visibleTo: [player_id]`
- Shared play area with `visibility: 2`
- Formula trigger for comparing card values
- Inner rules for conditional actions (winner takes cards)

---

### Example Type 2: Turn-Based Game (Blackjack - Simplified)

**Characteristics**: Multiple phases, player decisions, dealer automation, scoring thresholds

**Key Structure**:
```json
{
  "width": 7,
  "height": 5,
  "players": [
    {"id": -1, "role": "Player", "perspective": 1},
    {"id": -2, "role": "Dealer", "perspective": 2}
  ],
  "manualTriggers": [
    {"id": -1, "name": "Hit", "description": "Draw another card", "visibleTo": [-1]},
    {"id": -2, "name": "Stand", "description": "End turn", "visibleTo": [-1]},
    {"id": -3, "name": "Deal", "description": "Start new hand", "visibleTo": [-1, -2]}
  ],
  "rules": [
    {
      "triggers": [{"id": -3, "parameters": []}],  // Deal button
      "actions": [
        {
          "id": 2,  // Deal 2 cards to player
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 2, "value": "22"},
            {"id": 0, "value": "2"}
          ]
        },
        {
          "id": 2,  // Deal 2 cards to dealer (1 hidden)
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 2, "value": "16"},
            {"id": 0, "value": "2"}
          ]
        }
      ]
    },
    {
      "triggers": [{"id": -1, "parameters": []}],  // Hit button
      "actions": [
        {
          "id": 2,  // Deal 1 card to player
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 2, "value": "22"},
            {"id": 0, "value": "1"}
          ]
        }
      ]
    }
    // Add: Bust detection (score > 21), dealer automation, win conditions
  ]
}
```

**Key Patterns**:
- Multiple manual triggers for player actions (Hit, Stand, Deal)
- Phase-based gameplay (deal phase, player phase, dealer phase)
- Score threshold checking (bust at 21, dealer draws until 17)
- Conditional card visibility (dealer's hole card)

---

### Example Type 3: Trick-Taking Game (Hearts - Simplified)

**Characteristics**: 4 players, trick collection, scoring by suit, round-based

**Key Structure**:
```json
{
  "width": 7,
  "height": 7,
  "players": [
    {"id": -1, "role": "Player 1", "perspective": 1},
    {"id": -2, "role": "Player 2", "perspective": 4},
    {"id": -3, "role": "Player 3", "perspective": 2},
    {"id": -4, "role": "Player 4", "perspective": 3}
  ],
  "grid": {
    "0": {"id": 0, "visibility": 3, "visibleTo": []},     // Deck
    "44": {"id": 44, "visibility": 4, "visibleTo": [-1]}, // P1 hand
    "20": {"id": 20, "visibility": 4, "visibleTo": [-2]}, // P2 hand
    "2": {"id": 2, "visibility": 4, "visibleTo": [-3]},   // P3 hand
    "14": {"id": 14, "visibility": 4, "visibleTo": [-4]}, // P4 hand
    "23": {"id": 23, "visibility": 2, "visibleTo": []},   // P1 play
    "24": {"id": 24, "visibility": 2, "visibleTo": []},   // P2 play
    "25": {"id": 25, "visibility": 2, "visibleTo": []},   // P3 play
    "31": {"id": 31, "visibility": 2, "visibleTo": []}    // P4 play
  },
  "manualTriggers": [
    {"id": -1, "name": "Collect Trick", "visibleTo": [-1, -2, -3, -4]}
  ],
  "rules": [
    {
      "triggers": [{"id": 0, "parameters": []}],  // GameStart
      "actions": [
        {"id": 3, "parameters": [{"id": 5, "value": "0"}]},  // Shuffle
        {
          "id": 2,  // Deal 13 cards to each player
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 8, "value": "44,20,2,14"},
            {"id": 0, "value": "0"}
          ]
        }
      ]
    },
    {
      "triggers": [{"id": -1, "parameters": []}],  // Collect Trick
      "actions": [
        // Determine winner (highest card of led suit)
        // Collect all cards from play area
        // Add points for hearts collected
      ]
    }
  ]
}
```

**Key Patterns**:
- 4-player symmetric layout with private hands at edges
- Central play area visible to all
- Trick collection mechanics (collect multiple positions to winner's pile)
- Scoring based on suit filters (hearts = penalty points)
- Turn rotation (next player leads)

---

### Example Type 4: Solitaire/Puzzle Game (Klondike Pattern)

**Characteristics**: Single player, multiple zones, specific placement rules

**Key Structure**:
```json
{
  "width": 9,
  "height": 7,
  "players": [
    {"id": -1, "role": "Player", "perspective": 1}
  ],
  "grid": {
    "0": {"id": 0, "visibility": 3, "visibleTo": []},     // Stock (face down)
    "1": {"id": 1, "visibility": 2, "visibleTo": []},     // Waste (face up)
    "4": {"id": 4, "visibility": 2, "visibleTo": []},     // Foundation 1 (Hearts)
    "5": {"id": 5, "visibility": 2, "visibleTo": []},     // Foundation 2 (Diamonds)
    "6": {"id": 6, "visibility": 2, "visibleTo": []},     // Foundation 3 (Clubs)
    "7": {"id": 7, "visibility": 2, "visibleTo": []},     // Foundation 4 (Spades)
    "18": {"id": 18, "visibility": 2, "visibleTo": []},   // Tableau 1
    "19": {"id": 19, "visibility": 2, "visibleTo": []}    // Tableau 2
    // ... more tableau columns
  },
  "manualTriggers": [
    {"id": -1, "name": "Draw Card", "description": "Draw from stock", "visibleTo": [-1]},
    {"id": -2, "name": "Reset Stock", "description": "Flip waste back to stock", "visibleTo": [-1]}
  ],
  "rules": [
    {
      "triggers": [{"id": 0, "parameters": []}],  // GameStart
      "actions": [
        {"id": 3, "parameters": [{"id": 5, "value": "0"}]},  // Shuffle
        {
          "id": 2,  // Deal 1 card to tableau 1
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 2, "value": "18"},
            {"id": 0, "value": "1"}
          ]
        },
        {
          "id": 2,  // Deal 2 cards to tableau 2 (1 face down, 1 face up)
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 2, "value": "19"},
            {"id": 0, "value": "2"}
          ]
        }
        // Continue dealing pattern: 3 to tab3, 4 to tab4, etc.
      ]
    },
    {
      "triggers": [{"id": -1, "parameters": []}],  // Draw Card
      "actions": [
        {
          "id": 2,
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 2, "value": "1"},
            {"id": 0, "value": "1"},
            {"id": 4, "value": "2"}  // Visible
          ]
        }
      ],
      "rules": [
        {
          "triggers": [
            {
              "id": 2,  // DeckCardCount: Stock empty
              "parameters": [
                {"id": 3, "value": "0"},
                {"id": 7, "value": "0"}
              ]
            }
          ],
          "actions": [
            // Auto-reset: Move waste back to stock if stock is empty
            {
              "id": 2,
              "parameters": [
                {"id": 1, "value": "1"},
                {"id": 2, "value": "0"},
                {"id": 0, "value": "0"},
                {"id": 4, "value": "3"}  // Hidden
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

**Key Patterns**:
- Multiple zone types (stock, waste, foundations, tableau)
- Different visibility for different zones
- Incremental dealing pattern (1, 2, 3, 4, 5, 6, 7 cards to tableau columns)
- Auto-reset mechanisms (empty stock triggers waste flip)
- Placement rules enforced through filters

---

### Example Type 5: Team Game (Euchre Pattern)

**Characteristics**: 4 players in 2 teams, partnerships, team scoring

**Key Structure**:
```json
{
  "width": 7,
  "height": 7,
  "players": [
    {"id": -1, "role": "Player 1 (Team A)", "perspective": 1},
    {"id": -2, "role": "Player 2 (Team B)", "perspective": 4},
    {"id": -3, "role": "Player 3 (Team A)", "perspective": 2},
    {"id": -4, "role": "Player 4 (Team B)", "perspective": 3}
  ],
  "rules": [
    {
      "triggers": [
        {
          "id": 2,  // DeckCardCount: Team A collected 3+ tricks
          "parameters": [
            {"id": 3, "value": "1,5,47,43"},  // Team A trick pile
            {"id": 6, "value": "3"}
          ]
        }
      ],
      "actions": [
        {
          "id": 7,  // Add To Variable: team variable "Points" (id 2) of team 1
          "parameters": [
            {"id": 12, "value": "2"},
            {"id": 13, "value": "1"},
            {"id": 9, "value": "1"}
          ]
        }
      ]
    }
  ]
}
```

**Key Patterns**:
- Use the teams module: "teams": [{"id": 1, "name": "Team A"}, {"id": 2, "name": "Team B"}] and a teamId per player
- Keep team points in a team variable (scope 2); partners share it
- Shared collection areas for team tricks
- Symmetric positioning (partners across from each other)

---

### Example Type 6: Memory/Matching Game

**Characteristics**: Card flipping, matching pairs, memory-based

**Key Structure**:
```json
{
  "width": 7,
  "height": 5,
  "players": [
    {"id": -1, "role": "Player", "perspective": 1}
  ],
  "grid": {
    "0": {"id": 0, "visibility": 3, "visibleTo": []},  // Deck (hidden)
    // 16 positions for cards (4x4 grid)
    "8": {"id": 8, "visibility": 3, "visibleTo": []},   // All face down initially
    "9": {"id": 9, "visibility": 3, "visibleTo": []},
    // ... etc
    "50": {"id": 50, "visibility": 3, "visibleTo": []}, // Selected card 1 area
    "51": {"id": 51, "visibility": 3, "visibleTo": []}  // Selected card 2 area
  },
  "manualTriggers": [
    {"id": -1, "name": "Flip Card", "description": "Click to flip", "visibleTo": [-1]},
    {"id": -2, "name": "Check Match", "description": "Check if cards match", "visibleTo": [-1]}
  ],
  "rules": [
    {
      "triggers": [{"id": 0, "parameters": []}],  // GameStart
      "actions": [
        {"id": 3, "parameters": [{"id": 5, "value": "0"}]},  // Shuffle
        {
          "id": 2,  // Deal 16 cards (8 pairs) to grid
          "parameters": [
            {"id": 1, "value": "0"},
            {"id": 8, "value": "8,9,10,11,15,16,17,18,22,23,24,25,29,30,31,32"},
            {"id": 0, "value": "1"}
          ]
        }
      ]
    },
    {
      "triggers": [{"id": -2, "parameters": []}],  // Check Match
      "actions": [],
      "rules": [
        {
          "triggers": [
            {
              "id": 4,  // Formula: Cards match
              "parameters": [
                {"id": 13, "value": "root.positions.at(50).cards.at(0).rank.equals(root.positions.at(51).cards.at(0).rank)"}
              ]
            }
          ],
          "actions": [
            {
              "id": 2,  // Remove matched cards (or collect to score pile)
              "parameters": [
                {"id": 7, "value": "50,51"},
                {"id": 2, "value": "60"},  // Matched pile
                {"id": 0, "value": "0"}
              ]
            },
            {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1"}]}  // +1 point
          ]
        }
      ]
    }
  ]
}
```

**Key Patterns**:
- Initially all cards hidden (`visibility: 3`)
- Temporary "flip" positions for comparison
- Formula trigger to check if values match
- Remove/collect matched pairs
- Reset non-matching cards to hidden

---

## Configuration Validation Checklist

Before finalizing any game configuration, verify these items:


### Pre-Implementation Feasibility Check ⭐ NEW

**Run this FIRST to avoid wasting time on impossible games:**

- [ ] Turn order is fixed OR simultaneous (not outcome-dependent)
- [ ] No suit-following mechanics (or suits can be handled separately)
- [ ] Winners can be determined by position/formula (no player tracking)
- [ ] No state memory required (everything visible on grid)
- [ ] Card count per hand is reasonable for grid size
- [ ] Grid efficiency will be >30% with proposed layout

**If ANY checkbox fails, reconsider or simplify the game before implementing.**

### Grid Validation
- [ ] **Grid dimensions**: width × height = total cells available
- [ ] **Position IDs**: All referenced positions exist (0 to width×height-1)
- [ ] **Visibility consistency**: Positions used in rules have appropriate visibility in grid
- [ ] **Symmetric layout**: If multiplayer, grid is reasonably symmetric
- [ ] **Hidden deck**: Position 0 (or main deck position) is `visibility: 3`

### Player Validation
- [ ] **Player IDs**: All negative, unique, starting from -1
- [ ] **Perspective distribution**: Evenly distributed for fairness
- [ ] **Referenced players**: All player IDs in rules exist in players array
- [ ] **Team consistency**: Partner IDs are logical (e.g., -1 & -3, -2 & -4)

### Manual Trigger Validation
- [ ] **Trigger IDs**: All negative, unique, starting from -1
- [ ] **Naming**: Descriptive, action-oriented names
- [ ] **Visibility**: Set to appropriate players (not all triggers visible to all)
- [ ] **Referenced in rules**: All manual triggers have corresponding rule entries
- [ ] **Only buttons that are needed**: no button for a single-card move a player can do by hand; no "one button per slot" lists; about 3–8 buttons total, never more than 20 manual triggers; situational buttons hidden with "whenUnavailable": 1
- [ ] **Per-player buttons**: a button that acts on one player's cells is `visibleTo` that player only

### Rule Validation
- [ ] **Trigger IDs**: All valid (TriggerEnum values or manual trigger IDs)
- [ ] **Action IDs**: All valid (ActionEnum values)
- [ ] **Parameter IDs**: Match parameter enums for respective triggers/actions
- [ ] **Position references**: All FromPosition/ToPosition values exist in grid
- [ ] **Player references**: All player IDs exist
- [ ] **Mutual exclusivity**: No conflicting parameters (e.g., FromPosition + FromPositions)
- [ ] **Filter syntax**: Filters follow `(,ref,op,val,)` format
- [ ] **Infinite loop check**: No trigger-action cycles

### Action Parameter Validation
- [ ] **CardCount usage**: `0` for "move all" (single destination only), `1` (or omit) for single card
- [ ] **Deal math**: CardCount × number of `ToPositions` = cards dealt; check it leaves the draw pile what the game needs
- [ ] **Order of actions**: a swap empties the target before filling it; a move after another move sees the new top card
- [ ] **Simulate one full round**: walk through the deal and every button once, tracking which cards are in which cell
- [ ] **Deck position**: `"startingPosition"` is the draw pile cell (not an unused cell)
- [ ] **Text matches JSON**: every cell named in the "How to play" text (draw pile, discard, hands, helper cells) is the cell the rules use
- [ ] **Visibility**: Only one of `Visibility` OR `VisibleTo`, not both
- [ ] **Position combos**: Only valid combinations:
  - FromPosition → ToPosition ✅
  - FromPosition → ToPositions ✅
  - FromPositions → ToPosition ✅
  - FromPositions → ToPositions ❌ (not supported)

### Deck Validation
- [ ] **Card count**: startingDeck has expected number of cards
- [ ] **Unique cards**: For standard games, no duplicate card values/suits
- [ ] **Suit values**: All suits are valid (1-5: Hearts, Diamonds, Clubs, Spades, Other)
- [ ] **Face values**: Valid range (1-14: Ace through King, 14=Joker)

### Logic Validation
- [ ] **GameStart setup**: Deck is shuffled and cards are dealt appropriately
- [ ] **Win conditions**: Score triggers or conditions are properly configured
- [ ] **Phase flow**: Manual triggers control game phases logically
- [ ] **Edge cases**: Empty deck handling, zero score, etc.

### Testing Checklist
- [ ] **Load test**: Configuration loads without errors
- [ ] **Visual test**: Cards appear in expected positions
- [ ] **Trigger test**: Each manual trigger performs expected action
- [ ] **Rule test**: Automated rules fire at expected times
- [ ] **Scoring test**: Points are awarded correctly
- [ ] **Edge case test**: Empty decks, max scores, simultaneous triggers

---

## Best Practices

### Grid Design
1. **Use symmetry**: Easier for players to understand (prioritize over spacing)
2. **Vertical symmetry for 2-player**: Player and opponent hands should mirror vertically on same columns
3. **Minimize unused space**: Don't waste rows/columns - grid doesn't have to be square
4. **Center = shared area**: Use visibility "All"
5. **Edges = private areas**: Use visibility "Specific"
6. **Hidden areas**: Use for discard piles, hidden decks
7. **Perspective assignment**: Distribute evenly (Bottom, Right, Top, Left for 4 players)
8. **Spacing is aesthetic**: Gaps between functional areas look cleaner but aren't required
9. **Any cell holds unlimited cards**: Each cell can hold a full deck (only top card visible)
10. **Position 0 is special**: startingDeck spawns here by default
11. **Spread cards for visibility**: Use multiple cells when players need to see all cards simultaneously
12. **CRITICAL**: Ensure grid visibility matches the actual positions used in your rules

**Card Stacking Rules:**
- Any grid cell can hold unlimited cards (not just position 0)
- Only the **top card** in each stack is visible to players
- startingDeck initializes at position 0 by default
- Move cards from position 0 to spread them across the grid

**When to spread vs stack:**
- **Stack in one cell**: Deck piles, discard piles (only top card matters)
- **Spread across cells**: Player hands, community cards (need to see all cards)

**Example - Efficient 2-Player Layout (7×5):**
```
 0  1  2  3  4  5  6
 7 [8][9][10][11][12] 13   ← Dealer (pos 8 hole card, 9-12 visible)
14 15 16 17 18 19 20        ← Spacing
21[22][23][24][25][26] 27   ← Player (5 cards spread)  
28 29 30 31 32 33 34

Positions: 0=deck (holds 52 cards, only top visible)
          8=dealer hole (1 card, hidden)
          9-12=dealer visible (1 card each for UX)
          22-26=player visible (1 card each for UX)
Symmetry: Column 1 (8↔22), Columns 2-5 (9-12 ↔ 23-26)
Efficiency: Only 35 cells instead of 49 (7×7)
```

**Bad Layout Indicators:**
- Multiple unused rows at top/bottom
- Full unused columns on sides
- Player/dealer not symmetric
- Grid larger than needed (7×7 when 5×5 works)

### Visibility
1. **Default to Cell visibility** when moving cards
2. **Only override** when you need special behavior
3. **Don't mix** `Visibility` and `VisibleTo` parameters
4. **Grid visibility** should handle most cases
5. **Verify positions**: Make sure visible cells in grid match positions in your dealing/collection rules

### Rules
1. **GameStart vs Manual Start**: Use GameStart for automatic game initialization, use manual triggers when you need control over timing
2. **Use inner rules** for AND logic
3. **Empty actions allowed**: Rules CAN have no actions IF they have inner rules (branching logic)
4. **Empty actions forbidden**: Rules CANNOT have no actions AND no inner rules
5. **Keep rules simple**: One clear purpose per rule
6. **Test incrementally**: Add rules one at a time
7. **Avoid infinite loops**: A Continuous trigger (Deck Card Count's default, or `"triggerBehavior": "1"`) fires after every action while it is true, so its actions must make it false (move the counted cards away, change the variable it checks). Otherwise use On Change (`"0"`). The engine stops a chain after 1000 actions and the game check warns about such rules
8. **Controlled cycles**: If you need to stop a cycle after X iterations, separate collection and dealing into different manual triggers
9. **Inner rules check original state**: Inner rules evaluate against the state BEFORE parent actions executed

### Manual Triggers
1. **Use for player-initiated actions**: "Draw Card", "End Turn", "Collect", "Deal"
2. **Visibility**: Set to players who should see/use it
3. **Descriptive names**: "Collect Cards and Score" not "Click Here"
4. **Control flow**: Use separate triggers for actions that need to be controlled independently (e.g., "Collect" and "Deal" separately instead of combined)

### Card Counts
1. **CardCount = 0** means move ALL cards
2. **CardCount = 1** is default
3. **Use 0 for dealing/collecting** entire decks
4. **Accessing Nth card**: Use the temporary position pattern (move N-1 cards to temp, move 1 card to target, move temp back)

### Scoring
1. **Scores are a "Score" player variable** (id 1 by convention)
2. **Add To Variable** for points, **Set Variable** (no Players = everyone) for resets
3. **Condition** trigger for win checks (`max([Score]) >= 21`); OnChange for events, Continuous for conditions

### Positions
1. **Document your grid layout** (which cells = what)
2. **Group related cells**: Use consistent numbering patterns
3. **Remember**: Cell IDs never change across perspectives
4. **Verify references**: Double-check that rule positions match grid visibility settings
5. **Round-robin dealing**: Order matters - list destination positions in the sequence you want cards dealt

### Testing Strategy
1. Create simple version first (2 players, basic rules)
2. Test each rule individually
3. Add complexity gradually (more players, more rules)
4. Test edge cases (empty decks, max scores, etc.)
5. **Verify grid positions**: Load the game and confirm visible cells match your expectations

### Backend State Batching (CRITICAL UX Understanding)
**How CGE executes actions:**
1. When trigger(s) fire, all resulting actions are added to execution queue
2. Backend processes queue (FIFO - First In, First Out):
- Pop action from front of queue
- Execute the action
- If this action triggers other rules → append their actions to back of queue
- Repeat until queue is completely empty
3. Only after queue is empty → send final game state to frontend
4. Frontend receives and displays the final state

**What this means:**
- Users see ONLY the final state after all cascading actions complete
- Users NEVER see intermediate states during queue processing
- All actions execute "instantly" from user perspective
- Visual feedback requires separating actions into different manual triggers

**Example - What Users DON'T See:**
```
User clicks "Dealer Hit"
Queue: [Draw card to dealer]
→ Execute: Draw card
→ This triggers bust check formula
→ Queue: [Determine winner, Move all cards, Add points]
→ Execute all remaining actions
→ Queue now empty
→ Send final state to frontend

User sees: Cards already in winner area, score already updated
User never saw: The actual card that caused the bust, or the moment of determination
```

**Why This Matters for Design:**
- Never chain critical visual steps in one rule
- Separate phases into different manual triggers so users can see each step
- Let users SEE cards/state changes before consequences happen
- Each manual trigger click = one "frame" of visual feedback

**Bad Pattern - User sees nothing:**
```json
{
  "triggers": [{"id": -1}],  // "Hit"
  "actions": ["Draw card"],
  "rules": [
    {
      "triggers": [{"formula": "sum > 21"}],
      "actions": ["Declare winner", "Move all cards", "Add points"]
    }
  ]
}
```
Result: User clicks Hit, instantly sees "Dealer Wins!" screen without seeing what card caused the bust.

**Good Pattern - User sees each step:**
```json
// Trigger 1: Just draw
{
  "triggers": [{"id": -1}],  // "Hit"  
  "actions": ["Draw card"]
}

// Trigger 2: Separate check (different button)
{
  "triggers": [{"id": -2}],  // "Stand/Check"
  "actions": [],
  "rules": [
    {
      "triggers": [{"formula": "sum > 21"}],
      "actions": ["Declare winner", "Move cards"]
    }
  ]
}
```
Result: User clicks Hit (sees new card appear), THEN clicks Stand (sees result determination).

**Application in Blackjack:**
- Hit (Player) → Just draws card, NO checks
- Stand → Checks player bust, reveals dealer card
- Hit (Dealer) → Draws if <17, OR determines winner if ≥17
- Each button click = one visual "frame" the user can observe

---

## Quick Reference Card Values

```
Value  | Card
-------|------
1      | Ace
2-7    | Number cards
11     | Jack
12     | Queen
13     | King
14     | Joker
```

---

## Common Patterns

### Pattern: Deal Cards at Game Start
```json
{
  "triggers": [{"id": 0, "parameters": []}],
  "actions": [
    {"id": 3, "parameters": [{"id": 5, "value": "0"}]},
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 8, "value": "10,20,30,40"}
      ]
    }
  ],
  "rules": []
}
```

### Pattern: Empty Deck Check
```json
{
  "triggers": [
    {
      "id": 2,
      "parameters": [
        {"id": 3, "value": "0"},
        {"id": 7, "value": "0"}
      ]
    }
  ],
  "actions": [/* Reshuffle or end game */],
  "rules": []
}
```

### Pattern: Score on Condition
```json
{
  "triggers": [
    {
      "id": 2,
      "parameters": [
        {"id": 3, "value": "10,11,12"},
        {"id": 12, "value": "(,0,0,1,)"},  // Hearts
        {"id": 6, "value": "5"}  // >= 5
      ]
    }
  ],
  "actions": [
    {"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 10, "value": "-1"}]}
  ],
  "rules": []
}
```

### Pattern: Manual Action Button
```json
// In manualTriggers array:
{
  "id": -1,
  "name": "Draw Card",
  "description": "Draw one card from deck",
  "visibleTo": [-1, -2]
}

// In rules array:
{
  "triggers": [{"id": -1, "parameters": []}],
  "actions": [
    {
      "id": 2,
      "parameters": [
        {"id": 1, "value": "0"},
        {"id": 2, "value": "10"},
        {"id": 0, "value": "1"}
      ]
    }
  ],
  "rules": []
}
```

---

## Troubleshooting

### Issue: Rules not triggering
- Check trigger parameters match actual game state
- Verify position IDs are correct
- Check filter syntax
- Ensure trigger IDs are valid

### Issue: Cards not moving
- Verify FromPosition/ToPosition exist in grid
- Check CardCount (0 = all, not none)
- Verify visibility settings allow seeing cards
- Check that source position has cards

### Issue: Cards appearing in wrong places
- **CRITICAL**: Verify grid visibility positions match rule positions
- Common mistake: Setting positions 1,2,3 as visible in grid but dealing to positions 8,10,12 in rules
- Double-check: Load game and confirm visible cells are where you expect them

### Issue: Scoring not working
- Verify player IDs match players array
- Check comparison operators (>=, =, etc.)
- Ensure TriggerBehavior is appropriate
- Test with simpler conditions first

### Issue: Grid looks wrong
- Remember: Perspectives only rotate visually
- Cell IDs never change
- Check grid dimensions (width × height)
- Verify visibility settings

---

## Version Notes

This reference is for CGE v0.25+ with multiplayer support.

Key features:
- Arbitrary number of players (up to 6); at most 20 manual triggers
- Players decoupled from users
- Perspective system for grid rotation
- Team-based gameplay support
- Comprehensive trigger/action system
- Filter-based card selection

---

## LLM Generation Guidelines

**For AI systems generating CGE configurations from natural language descriptions:**

### Critical Success Factors

1. **Examples are NON-NEGOTIABLE**
- LLMs learn patterns from examples, not abstract rules
- Each game type needs at least one complete, working example
- Without examples, output quality drops dramatically (~70% accuracy → ~30%)
- Anti-patterns are as valuable as patterns for learning

2. **Schema + Context = Reliability**
- Pure schema (enums, IDs) without context = brittle generation
- Pure context without schema = inconsistent structure
- Combination of both = robust, reliable output

3. **Validate Early, Validate Often**
- Run through validation checklist before outputting configuration
- Check grid visibility matches rule positions (most common error)
- Verify all referenced IDs exist
- Test for infinite loops

### Generation Strategy

#### Step 1: Understand Game Type
```
User input → Classify game type → Load relevant examples
↓
Simple draw game → War example
Turn-based → Blackjack example  
Trick-taking → Hearts example
Team game → Euchre example
Solitaire → Klondike example
Magic trick → 21 Card Trick example
```

#### Step 2: Design Grid First
```
Determine player count → Choose grid size → Map positions
↓
1 player: 7×N (as needed)
2 players: 7×7 (symmetric)
3 players: 7×7 (triangular)
4 players: 7×7 (square)
5-6 players: 9×9

Then assign perspectives evenly:
2P: Bottom(1), Top(2)
3P: Bottom(1), Right(4), Top(2)
4P: Bottom(1), Right(4), Top(2), Left(3)
```

#### Step 3: Map Functional Zones
```
For each zone (deck, hands, play areas, etc.):
1. Assign position IDs
2. Set visibility (All/None/Specific)
3. Document in comments
4. Verify symmetry if multiplayer
```

#### Step 4: Build Rules Incrementally
```
Start with GameStart:
- Shuffle deck
- Deal initial cards

Add manual triggers for each player action:
- Draw card
- Play card
- End turn
- Collect/Score

Add automated triggers:
- Empty deck checks
- Score thresholds
- Win conditions

Use inner rules for AND logic:
- IF trigger THEN actions
  - IF condition THEN more actions
```

#### Step 5: Validate Against Checklist
```
Run through entire validation checklist:
✓ Grid positions
✓ Player IDs
✓ Manual trigger IDs
✓ Rule references
✓ Parameter combinations
✓ No infinite loops
```

### Common Generation Mistakes

1. **Forgetting to set grid visibility for rule positions** (30% of errors)
- Always verify: positions in rules exist with correct visibility in grid

2. **Using wrong parameter combinations** (20% of errors)
- Check mutual exclusivity (FromPosition vs FromPositions)
- Don't mix Visibility and VisibleTo

3. **Missing CardCount=0 for "move all"** (15% of errors)
- Default is 1 card, not all cards

4. **Referencing non-existent player IDs** (10% of errors)
- Cross-reference all player IDs in rules with players array

5. **Wrong filter syntax** (10% of errors)
- Must be `(,ref,op,val,)` with leading/trailing commas

6. **Creating infinite loops** (5% of errors)
- Check if trigger causes action that triggers itself

7. **Wrong round-robin order** (5% of errors)
- Pattern must be col1,col2,col3,col1,col2,col3...

8. **Grid size too small** (3% of errors)
- width × height must accommodate all needed positions

9. **Perspective imbalance** (2% of errors)
- Distribute perspectives evenly for fairness

### Reliability Optimization

**To maximize generation accuracy:**

1. **Load all relevant examples before generating**
- Don't just scan - actually read complete examples
- Pay attention to comments in JSON (they explain WHY)

2. **Use decision trees for branching logic**
- "Which trigger?" → Use decision tree
- "How to move cards?" → Use decision tree
- "What visibility?" → Use decision tree

3. **Reference anti-patterns to avoid mistakes**
- Before finalizing, check against all 10 anti-patterns
- Common mistakes are VERY common - expect to make them

4. **Validate incrementally**
- Don't wait until the end to validate
- Check each section as you build it

5. **Comment your generated JSON**
- Add inline comments explaining position IDs
- Document why specific values were chosen
- Makes debugging easier

### Output Format

When generating configurations, use this format with inline comments:

```json
{
  "rules": [
    {
      "triggers": [
        {
          "id": 0,  // GameStart
          "parameters": []
        }
      ],
      "actions": [
        {
          "id": 3,  // ShuffleDeck
          "parameters": [
            {"id": 5, "value": "0"}  // At position 0 (deck)
          ]
        },
        {
          "id": 2,  // MoveCard  
          "parameters": [
            {"id": 1, "value": "0"},  // From deck
            {"id": 8, "value": "10,20,30,40"}  // To P1,P2,P3,P4 hands (one-to-many)
            // CardCount omitted (defaults to 1)
          ]
        }
      ],
      "rules": []
    }
  ],
  "width": 7,
  "height": 7,
  "startingDeck": [/* ... */],
  "manualTriggers": [/* ... */],
  "players": [/* ... */],
  "grid": {
    "0": {"id": 0, "visibility": 3, "visibleTo": []},  // Hidden deck
    "10": {"id": 10, "visibility": 4, "visibleTo": [-1]},  // P1 hand (private)
    "20": {"id": 20, "visibility": 4, "visibleTo": [-2]},  // P2 hand (private)
    // ... etc
  }
}
```

### Formula Serialization

Formulas use a **method-chaining syntax** that gets serialized into a compact format.

**Visual representation (human-readable):**
```
root.positions.at(22).cards.at(0).rank.add(root.positions.at(23).cards.at(0).rank).biggerThan(21)
```

**Serialized format (stored in JSON):**
```
{;0;2;(;22;);1;2;(;0;);4;11;(;{;0;2;(;23;);1;2;(;0;);4;};);6;(;21;);}
```

**Breakdown:**
1. `{;` - Start chain
2. `0;` - Method ID 0 (GetPositions)
3. `2;` - Method ID 2 (At)
4. `(;22;)` - Parameter: position 22
5. `1;` - Method ID 1 (GetCards)
6. `2;` - Method ID 2 (At)
7. `(;0;)` - Parameter: card index 0
8. `4;` - Method ID 4 (GetRank)
9. `11;` - Method ID 11 (Add)
10. `(;{;0;2;(;23;);1;2;(;0;);4;};)` - Parameter: nested chain (position 23 rank)
11. `6;` - Method ID 6 (BiggerThan)
12. `(;21;)` - Parameter: value 21
13. `;}` - End chain

**Method IDs Reference:**
```
GetPositions = 0
GetCards = 1
At = 2
GetSuit = 3
GetRank = 4
Equals = 5
BiggerThan = 6
SmallerThan = 7
BiggerOrEqual = 8
SmallerOrEqual = 9
Different = 10
Add = 11
Subtract = 12
Multiply = 13
Divide = 14
```

**Pattern:**
- Methods: `;methodId;`
- Parameters (simple): `(;value;)`
- Parameters (nested chain): `(;{;chain;};)`
- Chains always wrapped in `{;...;}`

**Available Operations:**
- Access: `root.positions.at(N).cards.at(N).rank` or `.suit`
- Arithmetic: `.add(N)`, `.subtract(N)`, `.multiply(N)`, `.divide(N)`
- Comparison: `.equals(N)`, `.biggerThan(N)`, `.smallerThan(N)`, `.biggerOrEqual(N)`, `.smallerOrEqual(N)`, `.different(N)`
- Nested: Any parameter can be a full chain starting with `root`

**Limitations:**
- No loops/iterations
- No summing all cards in a position at once (must add card-by-card)
- No conditional branching within formulas
- Returns Boolean (for triggers) or Number (for calculations)

**Common Formula Patterns:**

**Check if card sum > threshold:**
```
root.positions.at(22).cards.at(0).rank
  .add(root.positions.at(23).cards.at(0).rank)
  .biggerThan(21)
```

**Compare two positions:**
```
root.positions.at(22).cards.at(0).rank
  .biggerThan(root.positions.at(16).cards.at(0).rank)
```

**Check specific card value:**
```
root.positions.at(10).cards.at(0).rank.equals(7)
```

**Arithmetic before comparison:**
```
root.positions.at(5).cards.at(0).rank
  .add(root.positions.at(6).cards.at(0).rank)
  .multiply(2)
  .biggerThan(20)
```

When generating formulas:
1. Start with `{;0;` (root.positions)
2. Build the chain method by method
3. Use nested chains `{;...;}` for parameters that need calculations
4. End with `;}`
5. Store complete string in Condition parameter (id: 13)

### Testing Generated Configurations

After generation, mentally simulate:

1. **GameStart**: Do cards get shuffled and dealt correctly?
2. **Player action**: Does clicking trigger do what's expected?
3. **Automated rules**: Do they fire at the right time?
4. **Edge cases**: What happens with empty deck, max score, etc.?
5. **Visibility**: Can players see what they should see?

If any answer is "no" or "unsure", revisit that section.

---

**END OF REFERENCE**

When creating games:
1. Define players and perspectives
2. Design grid layout with visibility
3. Create starting deck
4. Write rules (triggers → actions)
5. Add manual triggers for player actions
6. Test and iterate

Good luck creating amazing card games! 🎴
