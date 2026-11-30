# Current UI
## Home (from v0.23)
![Home Light](https://github.com/user-attachments/assets/ff33df53-2cd4-4304-98f7-7d53c104277f)
![Home Dark](https://github.com/user-attachments/assets/8028852b-c805-4f55-90dd-a2530961b0d0)
## Create Game (from v0.27)
![Create Game Light](screenshots/v0.27/create-game-light.png)
![Create Game Dark](screenshots/v0.27/create-game-dark.png)
## Game Features (from v0.27)
![Game Features Light](screenshots/v0.27/game-features-light.png)
![Game Features Dark](screenshots/v0.27/game-features-dark.png)
## Move Permissions (from v0.27)
![Move Permissions Light](screenshots/v0.27/move-permissions-light.png)
![Move Permissions Dark](screenshots/v0.27/move-permissions-dark.png)
## Game Variables (from v0.28)
![Game Variables Light](screenshots/v0.28/game-variables-light.png)
![Game Variables Dark](screenshots/v0.28/game-variables-dark.png)
## Game Check (from v0.26)
![Game Check Light](screenshots/v0.26/game-check-light.png)
![Game Check Dark](screenshots/v0.26/game-check-dark.png)
## Create with AI (from v0.26)
![Create with AI Light](screenshots/v0.26/create-with-ai-light.png)
![Create with AI Dark](screenshots/v0.26/create-with-ai-dark.png)
## Play Game (from v0.27)
![Play Game Light](screenshots/v0.27/play-game-light.png)
![Play Game Dark](screenshots/v0.27/play-game-dark.png)

## Game Messages (from v0.28)
![Game Messages Light](screenshots/v0.28/play-game-message-light.png)
![Game Messages Dark](screenshots/v0.28/play-game-message-dark.png)
## Bot Panel (from v0.27)
![Bot Panel Light](screenshots/v0.27/bot-panel-light.png)
![Bot Panel Dark](screenshots/v0.27/bot-panel-dark.png)
## Add Manual Triggers (from v0.28)
![Add Manual Triggers Light](screenshots/v0.28/add-manual-triggers-light.png)
![Add Manual Triggers Dark](screenshots/v0.28/add-manual-triggers-dark.png)
## Edit Players (from v0.23)
![Edit Players Light](https://github.com/user-attachments/assets/cddc457a-d5e1-4330-b976-fa639f7aad6f)
![Edit Players Dark](https://github.com/user-attachments/assets/9c9cbe92-be1d-4a93-8b5b-d83177f96a0d)
## Assign Players (from v0.27)
![Assign Players Light](screenshots/v0.27/assign-players-light.png)
![Assign Players Dark](screenshots/v0.27/assign-players-dark.png)
## Import Game Setup (from v0.23)
![Import Game Setup Light](https://github.com/user-attachments/assets/7c47949c-5f0a-456e-87c2-a0a944906613)
![Import Game Setup Dark](https://github.com/user-attachments/assets/acbf30dd-acc8-4344-9679-f716021ad4e9)
## Positions Selector (from v0.23)
![Positions Selector Light](https://github.com/user-attachments/assets/5707029b-13bb-42ca-9c33-d4767757ac27)
![Positions Selector Dark](https://github.com/user-attachments/assets/8f64d4b0-6fbf-4d82-b89f-401d7b03451c)
## Card Filter (from v0.23)
![Card Filter Light](https://github.com/user-attachments/assets/36257791-04a2-4602-b8dc-933b5b818767)
![Card Filter Dark](https://github.com/user-attachments/assets/6c376f9e-8843-4b70-b5e2-9f56c6c3309d)
## Formula Builder (from v0.23)
![Formula Builder Light](https://github.com/user-attachments/assets/a332cb1b-d6ff-435d-9b3a-80d097b94595)
![Formula Builder Dark](https://github.com/user-attachments/assets/f0d2d6b4-6d33-4945-a328-eb44c404cc15)
## Guide (from v0.23)
![Guide Light](https://github.com/user-attachments/assets/df17826f-783d-468d-9b73-d3fd5e0784d3)
![Guide Dark](https://github.com/user-attachments/assets/3b734d28-6448-4c69-97a7-c8beceeadf42)

# Card Game Engine (CGE) Guide

Welcome to the **Card Game Engine (CGE)**! This guide will help you navigate the process of creating and playing custom multiplayer card games with ease.

---

## Getting Started

### Creating a Room

1. **Create a Room**: Click on the `Create Room` button.
2. **Note the Room ID**: Your unique Room ID will appear at the top of the screen.
3. **Invite Friends**: Share the Room ID with friends to have them join the room.

### Setting Up Players

#### Understanding Players vs Users

In CGE, **players** and **users** are separate concepts:

- **Players**: Game positions created by the room creator (e.g., "Dealer", "Player 1", "North", "South"). These are permanent parts of your game setup.
- **Users**: People who connect to your room (shown as User 1, User 2, etc.). They can be assigned to players or remain as spectators.

#### Defining Players

1. **Edit Players**: Click the `Edit Players` button during game setup.
2. **Add Players**: Click `Add Player` to create a new player.
3. **Configure Each Player**:

- **Name/Role**: Enter a name or role identifier (defaults to "Player 1", "Player 2", etc.). This can describe the role (e.g., "Dealer", "Attacker") or just be a player number.
- **Description**: Add an optional description of the player.
- **Perspective**: Choose the viewing angle for this player:
    - **Top**: Views the grid from the top
    - **Bottom**: Views the grid from the bottom
    - **Left**: Views the grid from the left side
    - **Right**: Views the grid from the right side

4. **Maximum Players**: You can create up to 6 players.

#### Teams (optional)

Turn on **Teams** in `Features` to group players into teams that play as one side (e.g. 2 vs 2).

- In `Players`, click `Add Team`, name it, and pick each player's team in the **Team** column.
- Players with no team play on their own (the engine gives them a one-person team).
- Teams show as chips in the builder and as a badge under each player during play.

### Choosing Game Features

Click `Features` to switch on only what your game uses. Rule dropdowns then show only the triggers and actions of the features that are on.

- **Teams**: players grouped into teams.
- **Variables**: values the rules change and react to (on by default: scores are variables).
- **Move Permissions**: who may move cards by hand, from and to which cells, and when (e.g. only on your turn).
- A feature your game already uses stays on and is locked until you stop using it.

### Setting Up the Game Board

#### Select Cards

- **Choose Suits**: In the top-right corner, check the boxes for the suits you want (Hearts, Diamonds, Clubs, Spades).
- **Add Card Values**: Click on the card values (Ace, Two, Three, etc.) to include them in your deck.
- **View Selected Cards**: Selected cards will appear in a line at the top.
- **Remove Cards**: Click on any card in the top line to remove it from your deck.

#### Define the Grid

- **Set Grid Size**: Adjust the `Width` and `Height` controls to set your desired grid size (e.g., 9x5).
- **Grid Reference**: Each cell in the grid is numbered, making it easier to reference in your game rules.

#### Set Cell Visibility

Define which players can see each cell by default:

1. **Visibility Options**: You'll see a list of buttons representing:

- **All Players (Green)**: Cell is visible to all players
- **No Players (Red)**: Cell is hidden from all players
- **Individual Players**: Each player you created (shown with unique gradient colors)

2. **Apply Visibility to Cells**:

- Click on a visibility option button to select it
- Click on grid cells to apply that visibility setting
- Cells use gradient conic coloring to show which players can see them

3. **Multi-Player Visibility**:

- You can make a cell visible to multiple specific players
- Select a player option button (it stays selected)
- Click on cells to toggle that player's visibility:
    - If the player isn't in the cell's visibility list, clicking adds them (their color appears in the gradient)
    - If the player is already in the cell's visibility list, clicking removes them (their color disappears from the gradient)
- The cell's color displays a gradient combining all assigned player colors

4. **Modifying Visibility**:

- To remove a player from "All Players" visibility: Select that specific player and click the green cell. It will now be visible to all players *except* that one.

5. **Team Visibility**: When the game has teams, each team gets a button too. Clicking a cell with a team button makes it visible to everyone on that team (click again to remove the team).

#### Label Cells

Give cells short names like "Draw pile", "Table" or "South hand":

1. Click `Label cells` under the visibility buttons.
2. Type the label, then click the cells it applies to (an empty label removes it).

Labels show in the grid preview and on empty cells during play.

#### Where the Deck Starts

Click `Deck starts here`, then click the cell where the starting deck is placed when the game is created, usually the draw pile. The preview marks it with an orange "Deck" badge (cell 0 by default).

#### Cells Not Used

Click `Not used`, then click the cells your game doesn't need (click again to use a cell again). They are crossed out in the preview, left blank on the board during play, and cards can never be moved there by hand.

### Move Permissions

Turn on **Move Permissions** in `Features`, then click `Permissions` to decide who may move cards by hand. Buttons and rules can always move cards.

1. **Default**: choose what happens when no line matches a move: `Allow every move` or `Deny every move`.
2. **Lines**: click `Add Line`. Each line reads as a sentence, e.g. "Deny Bob taking from Hand B when [Current] <> me":
    - **Effect**: Allow or Deny.
    - **Players / Teams**: who the line is about (nobody picked = everyone).
    - **Moving**: taking a card from the cells, putting a card onto them, or both.
    - **Cells**: click the button to pick cells on the board (none picked = every cell).
    - **Only when** (optional): a formula; `me` is the player moving.
    - **Visibility choices** (Allow lines that cover putting cards down): the visibility options a player gets there. Only `Cell` means no choice is asked: the card takes the cell's visibility.
3. **Order matters**: when several lines match a move, the **lowest** one wins. Drag lines to reorder them.

**Turns come from permissions**: a player whose moves are all denied is waiting. For example, start from `Deny every move` and allow each player to take from their hand and put onto the table only when `[Current] = me`; your rules decide when the turn passes (e.g. an "End turn" button).

When this feature is on, spectators can't move cards.

### Game Variables

Turn on **Variables** in `Features`, then click `Variables` to define values your rules can change and react to: rounds, phases, whose turn it is, bids, scores.

- **Name**: what players see and what formulas use, e.g. `[Round]`.
- **Type**: Number, Yes / No, Choice (an ordered list such as Deal, Bid, Play; drag to reorder), Player, or Player list (e.g. a turn order).
- **Belongs to**: one value for the Game, one per player, one per team, or one per card (`Each card`).
- **Starting value**: every variable goes back to it when the game starts.
- **Who can see it**: Everyone, its owner (the player, or the team's members), the owner's team, specific players or teams. Pick nothing to hide it (only rules use it).

**Each card**: a variable that belongs to `Each card` has one fixed value per card, e.g. Blackjack points or Hearts penalties. Its value is a value or a formula about the card, using the built-in card values `[Rank]`, `[Suit]`, `[Color]` and `[Name]` (e.g. `min([Rank], 10)`). Add **Exceptions** to give some cards another value ("Cards where [Rank] = Ace get 14"); the first exception that matches wins. A card variable can use other card variables (`[Points] * 2`), as long as they don't use each other in a loop. The **Card Values** table at the bottom of the dialog lists every card of the deck with each card variable's value and updates as you edit. Type a value in a box to give that one card its own value: it is pinned (📌) and formulas no longer change it, so even two copies of the same card can differ. Clear the box, or click the pin, to let the formula decide again. Card values never change during the game, and players don't see them; rules read them.

New games start with a **Score** variable (a number per player, visible to everyone). Rename it, change it or delete it like any other variable.

### Checking Your Game

Click `Check` to check the game against the engine's rules (no AI involved). It lists:

- **Errors**: things that won't work (a cell outside the board, a player that doesn't exist, a formula with an unknown variable, more than 20 buttons).
- **Warnings**: things that are probably wrong:
    - a player with no cell only they can see, a hand hidden from its own owner, a board that isn't symmetric
    - a button with no rule, or a button that resets or decides the game but anyone can press at any time
    - a game without move permissions
    - a win check that does nothing
    - Game Start or a button inside an inner rule
    - card variable mistakes
- **Tips**: tidier ways to write the same thing (values that only repeat a default).

### Adding Manual Triggers

Manual triggers allow you to create custom buttons that can trigger actions during the game.

1. **Add Manual Trigger**: Click on the `Add Manual Trigger` button in the top-left bar.
2. **Configure Manual Trigger**:

- **Name**: Enter a name for the manual trigger button.
- **Description**: Provide a brief description of what the trigger does.
- **Visible To**: Multi-select which players can see and use the trigger. You can select multiple players, making the trigger visible only to those players.
- **Available When** (optional): a formula that must be true for the button to work, e.g. `[Current] = me` (only on your turn) or `[Phase] = Bid`. A button with an Available When formula also gets an **Otherwise** choice: **Greyed out** (as before, the button stays visible but can't be used) or **Hidden** (the button only appears while it can be used, e.g. "Play again" only at game over). While the formula is false the server refuses the button.

3. **Managing Manual Triggers**:

- **Duplicate**: Click the copy icon next to any manual trigger to create a duplicate with the same settings.
- **Delete**: Click the delete icon to remove a manual trigger.

4. **Limit**: You can add up to 20 manual triggers.

### Using Manual Triggers in Rules

- Each manual trigger you create will appear as a trigger option in your rules, with its name followed by "(Manual)".
- You can select these manual triggers when setting up your game rules, allowing assigned players to trigger specific actions by clicking the manual trigger buttons during gameplay.

### Importing a Game

Click `Import` and paste a game setup (JSON). Tick **Remove values that only repeat a default** if you want parameters such as "Card Count 1" left out; it is off by default, so imports load exactly as written. The choice is remembered and also applies to games loaded from the AI chat.

### Creating a Game with AI

Instead of building everything by hand, you can describe a game and let an AI build the setup for you.

1. **Open the Chat**: Click the `Create with AI` button in the top bar of the game setup screen.
2. **Describe Your Game**: Write the game's rules in your own words (players, dealing, turns, scoring, who sees which cards). You can also click one of the example prompts.
3. **Answer Questions**: How much the AI asks is set with `Questions` under the message box (you can change it at any time):
    - **Just build it**: no questions; the AI picks the usual rules and lists the choices it made.
    - **Ask a little** (default): at most 3 short questions, only when something important is unclear.
    - **Ask about every choice**: the AI asks about every point the game could be built differently (e.g. start the next hand automatically or with a button).

    Reply, or click `Generate now` to let it use the defaults.
4. **Read the Result**: The AI replies with:
    - **Cells**: what each grid cell is used for and who can see it
    - **How to Play**: which cards to move by hand and what each button does
    - **A Game Card**: a summary of the generated setup (players, rules, cards, manual triggers, grid size)
    - **Checks**: the same checks as the `Check` button. Click `Ask the AI to fix these` to send them back to the AI (only when you choose to)
5. **Load the Game**: Click `Load into game builder` on the game card. The players, grid, cell visibility, deck, manual triggers and rules are filled in, and you can edit everything by hand as usual.
6. **Refine**: Keep chatting to change the game ("make the deck 32 cards", "add a reset scores button"). Every reply contains the complete updated setup.

- **Choosing the AI**: Pick the AI provider from the `AI` list under the message box.
- **Conversation**: The conversation stays while the app is open, even if you close the chat. Click `New chat` to start over.
- **If Loading Fails**: The app shows what is wrong; click `Ask the AI to fix it` to send the error back to the AI.
- **Copy JSON**: Use the copy icon on the game card to copy the generated setup and later paste it with the `Import` button.
- **Hand Moves First**: Generated games use card moves by hand where possible, and manual triggers only for bulk moves (dealing, collecting), checks and scores.
- **Explained Setups**: Generated games label their cells and give every rule a short description of what it is for.

---

## Creating Game Rules

### Overview

Rules in CGE consist of **Triggers**, **Actions**, and optional **Inner Rules**. You can create multiple rules to design complex game logic that works with any number of players.

### Adding a Rule

- Click **Add Rule** to begin creating a new rule.
- **Description** (optional): write what the rule is for in the note at the top of the rule.

### Managing Rules

Each rule can be managed using the buttons that appear when you hover over it:

- **Duplicate**: Click the copy icon to create an exact duplicate of the rule, including all its triggers, actions, and inner rules.
- **Delete**: Click the close/delete icon to remove the rule.
- **Reorder**: Click and drag the drag handle (≡) to reorder rules. You can move rules up or down, and even nest them as inner rules within other rules.

### Managing Triggers and Actions

Within each rule, triggers and actions can also be managed:

- **Add**: Click **+ Trigger** or **+ Action** to add new triggers or actions to the rule.
- **Duplicate**: Hover over a trigger or action and click the copy icon to duplicate it with all its parameters.
- **Delete**: Hover over a trigger or action and click the close icon to remove it.
- **Reorder**: Drag and drop triggers and actions to reorder them within the rule or move them between different rules.

### Setting Up Triggers

- **Available Triggers**:
    - **Game Start**: Triggered when the game begins.
    - **Card Moved**: Triggered when a card is moved.
    - **Deck Card Count**: Triggered based on the number of cards in specific positions.
    - **Variable**: Triggered when a variable meets a comparison (=, <>, <, >).
    - **Condition**: Triggered when a formula is true, e.g. `max([Score]) >= 21`.
    - **Formula Trigger**: Triggers when a card-chain condition evaluates to true.
    - **Manual Triggers**: Any manual triggers you've added will appear here (e.g., "Draw Card (Manual)").

### Adding Actions

- **Available Actions**:
    - **Shuffle Deck**: Shuffle cards in specific positions.
    - **Move Cards**: Move cards from one position to another.
    - **Set Variable**: Set a variable to a value or a formula.
    - **Add To Variable**: Add an amount to a number variable (e.g. points to a Score).
    - **Advance Variable**: Move to the next player, the next phase, or +1.
    - **Change Player List**: Reverse, rotate or shuffle a player list, or remove/add a player.

### Using Inner Rules

- **Add Inner Rules**: Click **Add Inner Rule** within an existing rule.
- **Create Complex Logic**: Inner rules allow you to implement "AND" logic within a parent rule, combining multiple conditions.
- **Checked when the outer rule fires**: inner rules are checked against the game as it is when their outer rule fires, so they work as branches ("if slot 11 is empty, deal there").
- **Important Note**: Inner rules evaluate based on the initial state of the game when the parent rule is triggered. Actions executed by the parent rule do not affect the inner rules during that execution cycle.
- **What can start them**: inner rules don't have their own triggers; Game Start and buttons can't start an inner rule.
- **Order**: When a button (or Game Start) fires, rules run one by one: a rule's own actions, then the actions of its inner rules that match, then the next rule. So put scoring before collecting cards.

---

## Detailed Trigger Explanations

### Game Start

- **No Parameters**: This trigger activates when the game begins.

### Card Moved

- **Parameters**:
    - **From Position**: Specify where the card was moved from.
    - **To Position**: Specify where the card was moved to.
    - **Card Count**: Specify how many cards were moved.

### Deck Card Count

- **Parameters**:
    - **Positions**: Select the positions (e.g., specific grid cells or decks) to monitor.
    - **Card Filter**: (Optional) Apply a filter to count only specific cards within the selected positions. Click the button in the field to open a user-friendly interface for creating the filter. The filter can also test card variables, e.g. `[Penalty] > 0` or `[Color] = Red`.
    - **Comparison**: Choose a comparison operator and provide a value:
        - **Equal To**: Trigger when the count is equal to the specified value.
        - **Not Equal To**: Trigger when the count is not equal to the specified value.
        - **Greater Than**: Trigger when the count is greater than the specified value.
        - **Less Than**: Trigger when the count is less than the specified value.
    - **Positions Relation**: Useful when selecting multiple positions to help the system decide when to trigger:
        - **Sum**: Combine the counts from all selected positions.
        - **Any**: The trigger activates if any one of the selected positions meets the condition.
        - **All**: The trigger activates only if all selected positions meet the condition.
    - **Trigger Behavior**: **Continuous** (the default: after every action while the count matches) or **On Change** (once, when the count starts to match). Use On Change when the rule's actions don't move the counted cards away, e.g. "whoever holds the 2 of Clubs leads"; a Continuous rule like that would keep firing, and the game check warns about it.

### Variable

- **Parameters**:
    - **Variable**: The variable to watch.
    - **For player / For team** (optional): Whose value to check for player or team variables (default: any).
    - **Comparison**: Equal To, Not Equal To, Less Than, Greater Than. Values can be formulas. Choices compare by their order, so "Greater Than Bid" means "past bidding".
    - **Trigger Behavior**: **On Change** (when the value changes and meets the condition) or **Continuous** (while it meets it).

### Condition

- **Parameters**:
    - **Condition**: A formula that must be true, e.g. `max([Score]) >= 21`, `[Score:Alice] - [Score:Bob] > 10`, `[Phase] = Play and cards(4) = 0`.
    - **Trigger Behavior**: **On Change** (when it becomes true) or **Continuous** (while it is true).

### Formula Trigger

- **Parameter:**
    - **Condition**: A formula-like expression that must evaluate to `true` for the trigger to activate.
    - **Example:** `root.positions.at(9).cards.at(0).rank.biggerThan(root.positions.at(14).cards.at(0).rank)`
    - **Usage:** This trigger allows highly customizable conditions to determine when a rule should be activated.

### Formulas

Formulas are used in Condition triggers, variable values and comparisons, and buttons' "Available When":

- **Variables**: `[Round]`; a player's or team's value: `[Score:Alice]`, `[Score:North-South]`; the acting player's: `[Score:me]`; the value of whoever a Player variable holds: `[Score:Current]`.
- **Cards**: `cards(16)` = number of cards at cell 16; `rank(16, 7)` = how many 7s; `suit(16, Diamonds)` = how many diamonds.
- **Card values**: `[Points:17]` = the value of the top card at cell 17 (0 when the cell is empty); `total([Points], 9, 10, 11)` = the values of every card at those cells added up. For example, War compares `[Strength:17] > [Strength:7]`, and Blackjack busts when `total([Points], 15, 16, 17, 18, 19) > 21`.
- **Maths and logic**: `+ - * /`, `= <> < > <= >=`, `and`, `or`, `not`, parentheses.
- **Across players or teams**: `max([Score])`, `min`, `sum`, `avg`, `count`; `abs(x)`.
- `me` is the player who pressed the button or moved the card.

### Manual Triggers

- **Parameters**:
    - **Trigger Name**: Select the manual trigger you've created (e.g., "Draw Card (Manual)").
    - **Description**: These triggers activate when the corresponding manual trigger button is clicked during gameplay by a user assigned to a player that can see the trigger.

---

## Detailed Action Explanations

### Shuffle Deck

- **Parameter**:
    - **At Positions**: Specify positions to shuffle.

### Move Cards

- **Parameters**:
    - **From Position/Positions**: Specify where to move cards from.
    - **To Position/Positions**: Specify where to move cards to.
    - **Card Count**: Indicate how many cards to move (0 for all).
    - **Visibility**:
        - **Keep**: The card retains its current visibility state.
        - **Cell**: The card adopts the visibility setting of the destination cell.
        - **Visible to All (Green)**: The card is visible to all players, regardless of cell visibility.
        - **Only the Mover**: The card is visible only to the player who moved it.
        - **Mover's Team**: The card is visible to the mover and their team.
        - **Hidden (Red)**: The card is hidden from all players.
    - **Visible To / Visible To Teams**: Instead of Visibility, name exactly which players or teams see the cards.
    - Leave Visibility out to use **Cell**: the card simply takes the destination cell's visibility.

### Set Variable

- **Parameters**:
    - **Variable**: The variable to set.
    - **For players / For teams** (optional): Whose value to set (default: everyone's). `Me` is the player who pressed the button. Picking a player for a team variable means their team.
    - **Value**: A value matching the variable's type, or a formula such as `[Round] + 1`.

### Add To Variable

- **Parameters**:
    - **Variable**: A number variable (e.g. Score).
    - **For players / For teams** (optional): Whose value to change (default: everyone's).
    - **Amount**: How much to add (default 1; can be negative or a formula like `[Bid] * 10`).

### Advance Variable

- **Parameters**:
    - **Variable**: A Player variable (next player), a Choice variable (next phase) or a Number (+1).
    - **Steps** (optional): How far to move (default 1; 2 skips one, -1 goes back).
    - **Order** (optional): A Player list variable to follow, e.g. Turn order (default: the seating order).

### Change Player List

- **Parameters**:
    - **Variable**: A Player list variable.
    - **Change**: Reverse, Remove player, Add player, Rotate, or Shuffle.
    - **Player**: For remove/add: a player, `me`, or a Player variable like `[Current]`.

### Show Message

- **Parameters**:
    - **Message text**: what players see. Parts in {braces} are formulas, e.g. `{Current} wins with {[Score:Current]} points`.
    - **Title** (optional): a heading above the message.
    - **Style**: **Toast** (small, fades away), **Banner** (stays at the top of the board), or **Big title** (centred, stays until closed).
    - **To players / To teams / To player (formula)** (optional): who sees the message: players (or `me`), teams, or a player from a formula like `[Current]`. Nobody chosen = everyone.

---

## Tips for Creating Rules

- **Start Simple**: Begin with basic rules and gradually add complexity.
- **Use Inner Rules**: Apply inner rules for conditions requiring "AND" logic.
- **Test Thoroughly**: Regularly test your rules to ensure they work as intended with different numbers of players.
- **Understand Logic**: Remember, multiple triggers within a rule work as "OR" logic, while inner rules enable "AND" logic.
- **Avoid Infinite Loops**: Be cautious when creating rules that could trigger each other indefinitely. Currently, the system does not prevent infinite loops automatically.
- **Duplicate Actions**: Actions listed in your rules all run, even identical ones (e.g. two "+1 Score" for two reasons). Only actions fired automatically by state checks are not queued twice.
- **Check Often**: Click `Check` to catch mistakes before playing.

---

## Assigning Users to Players

### Before Starting the Game

1. **Navigate to Play**: Once your game setup is complete, click `Navigate To Play`.
2. **Open Assignment Dialog**: In the play area, click the `Assign Players` button.
3. **View Connected Users**: You'll see a list of all users connected to the room (shown as User 1, User 2, etc.).
4. **Assign Users to Players**:

- Each user can be assigned to one of your defined players
- Select a player from the dropdown next to each user
- Or leave them unassigned to remain as spectators

5. **Flexible Assignment**:

- Only the room creator can assign users to players
- Assignments can be changed at any time, even during gameplay
- If a user leaves, they'll be automatically unassigned
- You can assign a different user to that player and continue the game
- The game is tied to players, not to specific users

### Understanding Spectators

- **Default State**: All users start as spectators until assigned to a player
- **Spectator View**: Spectators watch the game; they can move cards by hand only in games without Move Permissions
- **Becoming a Player**: A spectator becomes an active player once assigned to a player by the room creator

---

### Testing with Bots

The room creator can let bots play seats to test a game alone (bots don't count toward the room's 10 people):

1. In `Assign Players`, switch on `Bot` for a seat (or click `Bots` in the play area, pick a seat and click `Add bot`).
2. Each bot picks a **random** legal move or one of its player's available buttons, and the panel shows it as **Next**.
3. Choose how it acts:
    - **Manual**: it acts only when you click `Approve`.
    - **Auto**: it acts by itself after its delay (in seconds).
    - **Paused**: it does nothing.
4. `New picks` makes every bot choose again. A bot with nothing to do (e.g. not its turn) waits.
5. Auto bots pause by themselves after 200 moves in a row without a person playing.

A seat can have a person **and** a bot. The person sees that seat and can play it themselves at any time; the bot plays it too. Click `Bot move` to see what your seat's bot would do, highlighted on the board, then `Approve` to let it do it.

---

## Starting the Game

1. **Start Game**: Click the `Start Game` button to begin playing.
2. **No Assignment Required**: The game can start even if not all players are assigned to users. Unassigned players simply won't have anyone controlling them until someone is assigned.
3. **Player Perspectives**: Each assigned user will see the grid rotated according to their player's perspective setting.

---

## During Gameplay

### Viewing the Interface

- **Players Panel**: On the right side:
    - Game and team variables you may see (e.g. Round, Phase, Current, team scores) at the top
    - Each assigned player with their user's name, their team badge, and the player variables you may see (e.g. Score, your own Bid)
- **Manual Triggers**: Displayed on the top bar (right side) after the game starts. Only manual triggers visible to your assigned player will be shown; buttons that aren't available right now (e.g. not your turn) are greyed out.
- **Spectator Count**: The number of spectators is displayed in the interface.

### Viewing Decks

- Players can see the top card of each deck (based on visibility settings for their player).

### Moving Cards

1. **Select a Card**: Click on the position where the card is located (you move the top card). In games with Move Permissions, only cards you may take can be picked up, and the cells you can't put the card on are greyed out.
2. **Choose Visibility**: On the left middle side of the screen, you will see the visibility options (hidden when the game only allows `Cell`, since there is nothing to choose):

- **Cell (Blue)**: The card will take the same visibility as the destination cell defined in the game setup. This is the default and most commonly used option.
- **Keep (Gray)**: The card will keep its current visibility state.
- **Visible to All (Green)**: The card will be visible to all players, regardless of cell visibility.
- **Private (Yellow)**: The card will be visible only to your player (the player you're assigned to).
- **Team (Blue)**: The card will be visible to you and your team (team games only).
- **Hidden (Red)**: The card will be hidden from all players.

3. **Set Visibility**:

- **Select Visibility**: Before moving the card, select the desired visibility option from the list on the left middle side of the screen.
- **Visual Indicator**: When you select a card, it will have a shadow indicating the selected visibility option.
- **Move the Card**: Click on the destination to move the card there with the selected visibility.

4. **Use Manual Triggers**: Click on manual trigger buttons (if visible to your player) to perform custom actions you've defined.
5. **Hint**: Click `Hint` to see one thing you can do now (a move or a button), highlighted for a few seconds.

---

## Ending the Game

- **Usual ending**: a Condition rule (e.g. a player has no cards left) sets a **Phase** variable to Over and shows a **Big title** message ("Player 1 wins!"). A "Play again" button, available when `[Phase] = Over` and hidden otherwise, then deals a new game.
- **Leave Room**: Use the `Leave Room` button to exit when finished.
- **Unassignment**: When you leave, you'll be unassigned from your player automatically.

---

## Notes

1. **Constraints on Moves**: Without Move Permissions, anyone can move any card by hand at any time and players rely on agreeing on the rules. Turn on Move Permissions to have the game check every hand move (buttons are limited with "Available When").
2. **Inner Rules Evaluation**: Inner rules trigger based on the initial state of the parent rule, meaning they do not consider any actions executed by the parent action during that execution cycle.
3. **Be Careful with Infinite Loops**: The system does not prevent infinite loops automatically. Ensure your rules do not create unintended loops.
4. **Duplicate Actions Execution**: Actions listed in your rules all run, even identical ones; only automatic re-triggers are not queued twice.
5. **Game Continuity**: The game is tied to players, not users. If a user disconnects, another user can be assigned to that player, and the game continues seamlessly.

---

## Additional Notes

- **Game Customization**: CGE offers extensive customization for multiplayer games but does not enforce specific game rules. Players must adhere to agreed-upon rules to ensure fair play.
- **Flexible Player Count**: You can create games for any number of players (up to 6), making CGE suitable for various card game types.
- **Feedback and Suggestions**: If you have ideas for new features or improvements, consider reaching out to the CGE development team.

---

Enjoy building and playing your custom multiplayer games with CGE!
# v0.28 UI :
## Game Variables
![Game Variables Light](screenshots/v0.28/game-variables-light.png)
![Game Variables Dark](screenshots/v0.28/game-variables-dark.png)
## Add Manual Triggers
![Add Manual Triggers Light](screenshots/v0.28/add-manual-triggers-light.png)
![Add Manual Triggers Dark](screenshots/v0.28/add-manual-triggers-dark.png)
## Game Messages
![Game Messages Light](screenshots/v0.28/play-game-message-light.png)
![Game Messages Dark](screenshots/v0.28/play-game-message-dark.png)

# v0.27 UI :
## Create Game
![Create Game Light](screenshots/v0.27/create-game-light.png)
![Create Game Dark](screenshots/v0.27/create-game-dark.png)
## Game Features
![Game Features Light](screenshots/v0.27/game-features-light.png)
![Game Features Dark](screenshots/v0.27/game-features-dark.png)
## Move Permissions
![Move Permissions Light](screenshots/v0.27/move-permissions-light.png)
![Move Permissions Dark](screenshots/v0.27/move-permissions-dark.png)
## Assign Players
![Assign Players Light](screenshots/v0.27/assign-players-light.png)
![Assign Players Dark](screenshots/v0.27/assign-players-dark.png)
## Play Game
![Play Game Light](screenshots/v0.27/play-game-light.png)
![Play Game Dark](screenshots/v0.27/play-game-dark.png)
## Bot Panel
![Bot Panel Light](screenshots/v0.27/bot-panel-light.png)
![Bot Panel Dark](screenshots/v0.27/bot-panel-dark.png)

# v0.26 UI :
## Create Game
![Create Game Light](screenshots/v0.26/create-game-light.png)
![Create Game Dark](screenshots/v0.26/create-game-dark.png)
## Game Features
![Game Features Light](screenshots/v0.26/features-light.png)
![Game Features Dark](screenshots/v0.26/features-dark.png)
## Game Variables
![Game Variables Light](screenshots/v0.26/variables-light.png)
![Game Variables Dark](screenshots/v0.26/variables-dark.png)
## Game Check
![Game Check Light](screenshots/v0.26/game-check-light.png)
![Game Check Dark](screenshots/v0.26/game-check-dark.png)
## Create with AI
![Create with AI Light](screenshots/v0.26/create-with-ai-light.png)
![Create with AI Dark](screenshots/v0.26/create-with-ai-dark.png)
## Play Game
![Play Game Light](screenshots/v0.26/play-game-light.png)
![Play Game Dark](screenshots/v0.26/play-game-dark.png)

# v0.25 UI :
## Create Game
![Create Game Light](screenshots/v0.25/create-game-light.png)
![Create Game Dark](screenshots/v0.25/create-game-dark.png)
## Create with AI
![Create with AI Light](screenshots/v0.25/create-with-ai-light.png)
![Create with AI Dark](screenshots/v0.25/create-with-ai-dark.png)

# v0.24 UI :
## Create Game
![Create Game Light](https://github.com/user-attachments/assets/9162610e-545f-4ec3-805e-7500570c9bd6)
![Create Game Dark](https://github.com/user-attachments/assets/429c7ad0-2353-4027-b8ae-47acb75019d8)

# v0.23 UI :
## Home
![Home Light](https://github.com/user-attachments/assets/ff33df53-2cd4-4304-98f7-7d53c104277f)
![Home Dark](https://github.com/user-attachments/assets/8028852b-c805-4f55-90dd-a2530961b0d0)
## Create Game
![Create Game Light](https://github.com/user-attachments/assets/ebb28183-57e3-4557-ad67-5214ee0de6fb)
![Create Game Dark](https://github.com/user-attachments/assets/e0b973ea-438c-4d1a-8917-15e929278c84)
## Play Game
![Play Game Light](https://github.com/user-attachments/assets/a72fb8cc-ec1b-4d5d-be1f-b7bc0c7ef099)
![Play Game Dark](https://github.com/user-attachments/assets/b9d2afa6-0488-47ea-a5cf-6379dd82fd67)
## Add Manual Triggers
![Add Manual Triggers Light](https://github.com/user-attachments/assets/e1135745-3ebf-432f-9655-48861d6f8751)
![Add Manual Triggers Dark](https://github.com/user-attachments/assets/dcee1d1e-014e-45f3-80f5-40a0d70ad251)
## Edit Players
![Edit Players Light](https://github.com/user-attachments/assets/cddc457a-d5e1-4330-b976-fa639f7aad6f)
![Edit Players Dark](https://github.com/user-attachments/assets/9c9cbe92-be1d-4a93-8b5b-d83177f96a0d)
## Assign Players
![Assign Players Light](https://github.com/user-attachments/assets/be1a6a0a-e796-4ca2-be96-48989ff20973)
![Assign Players Dark](https://github.com/user-attachments/assets/48112715-6b12-46a9-986b-c9216f9cf2ca)
## Import Game Setup
![Import Game Setup Light](https://github.com/user-attachments/assets/7c47949c-5f0a-456e-87c2-a0a944906613)
![Import Game Setup Dark](https://github.com/user-attachments/assets/acbf30dd-acc8-4344-9679-f716021ad4e9)
## Positions Selector
![Positions Selector Light](https://github.com/user-attachments/assets/5707029b-13bb-42ca-9c33-d4767757ac27)
![Positions Selector Dark](https://github.com/user-attachments/assets/8f64d4b0-6fbf-4d82-b89f-401d7b03451c)
## Card Filter
![Card Filter Light](https://github.com/user-attachments/assets/36257791-04a2-4602-b8dc-933b5b818767)
![Card Filter Dark](https://github.com/user-attachments/assets/6c376f9e-8843-4b70-b5e2-9f56c6c3309d)
## Formula Builder
![Formula Builder Light](https://github.com/user-attachments/assets/a332cb1b-d6ff-435d-9b3a-80d097b94595)
![Formula Builder Dark](https://github.com/user-attachments/assets/f0d2d6b4-6d33-4945-a328-eb44c404cc15)
## Guide
![Guide Light](https://github.com/user-attachments/assets/df17826f-783d-468d-9b73-d3fd5e0784d3)
![Guide Dark](https://github.com/user-attachments/assets/3b734d28-6448-4c69-97a7-c8beceeadf42)

# v0.22 UI :
## Assign Players
![image](https://github.com/user-attachments/assets/0033a935-e0f6-4810-a04c-6ff49e5c3e40)
## Edit Players
![image](https://github.com/user-attachments/assets/8b57f8ea-2606-4b2f-9767-c7eee86e92b3)

# v0.21 UI :
## Formula Builder
![image](https://github.com/user-attachments/assets/5c24ba6f-9038-4e0f-bd8c-96cf2d5f9ea7)
# v0.20 UI :
## Card Filter
![image](https://github.com/user-attachments/assets/3bc6cca0-3f40-4b57-bc7a-a6570797e627)
## Guide
![image](https://github.com/user-attachments/assets/c0dc75b2-a859-4ced-88ed-648477a41e79)

# v0.19 UI :
## Play Game
![image](https://github.com/user-attachments/assets/8718d4f3-dc93-456b-84f8-c1b3b7f845e7)

# v0.18 UI :
## Home
![image](https://github.com/user-attachments/assets/5d9e8e9f-5759-4601-8345-6153051b53ae)
## Create Game
![image](https://github.com/user-attachments/assets/c941d57a-9c68-473d-8b02-fb5c2eef98c2)
## Play Game
![image](https://github.com/user-attachments/assets/3496f48f-2730-403d-b027-22a2d836b3f9)

# v0.17 UI :
## Positions Selector
![image](https://github.com/user-attachments/assets/cdaecddf-d298-4324-87f3-8215538a482e)

# v0.16 UI :
## Import Game Setup
![image](https://github.com/user-attachments/assets/f6285799-2301-416b-b24e-ea6838302a1f)

# v0.15 UI :
## Create Game
![image](https://github.com/user-attachments/assets/826d9c90-84a9-4973-9cb0-b38174926cce)
## Play Game
![image](https://github.com/user-attachments/assets/980616ff-3164-4f76-ad22-74922a8e0508)
## Add Manual Triggers
![image](https://github.com/user-attachments/assets/053fcb2e-1ffa-4b87-9912-954014f79cd8)

# v0.13 UI :
## Create Game
![image](https://github.com/user-attachments/assets/f5eeb945-ede7-4db8-b3b9-0286e92a6658)

# v0.12 UI :
## Create Game
![image](https://github.com/YoussefM890/Card-Game-Engine/assets/72497217/aa4b06a0-1c89-4ad7-bf0a-080412fe5d21)
## Play Game
![image](https://github.com/YoussefM890/Card-Game-Engine/assets/72497217/eccb4ac0-14e4-4008-8dcd-815d54ab3df3)


# v0.11 UI :
## Create Game
![image](https://github.com/YoussefM890/Card-Game-Engine/assets/72497217/14a3eaf7-a6c9-4224-8a1c-eebf0fd23a47)

# v0.10 UI :
## Create Game
![image](https://github.com/YoussefM890/Card-Game-Engine/assets/72497217/71aa5d25-a41f-4df9-8b27-e325094665f7)

# v0.9 UI :
## Create Game
![v0 9 1](https://github.com/YoussefM890/Card-Game-Engine/assets/72497217/b6125286-a3da-4cca-9f10-6cee858a3563)
## Play Game
![image](https://github.com/YoussefM890/Card-Game-Engine/assets/72497217/84b8bc1c-bacf-4e1e-abcb-a6d257220fe5)