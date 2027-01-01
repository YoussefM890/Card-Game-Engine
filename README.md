# Card Game Engine (CGE)

Build your own card games: set the table, write the rules (or ask the AI), then play them with friends or bots. Or start from a ready-made game.

**[Play it online →](https://card-game-engine-production-117ef6fd.up.railway.app)** (no install: make a room and send your friends the invite link)

**[See how CGE got here →](UI-HISTORY.md)** (every version's screens, from v0.12 to today)

![Frostfire Duel: cards attack, lose health and burn, then an ice spell freezes one](screenshots/v0.60/effects.png)

# Current UI
## Themes: Felt Lounge, Arcade Night, Paper (from v0.29)
![Themes](screenshots/v0.29/themes.png)
## Home: Learn with Sam, a tutorial in 15 chapters, above the ready-made games (from v0.63)
![Home](screenshots/v0.63/home.png)
## Learn with Sam: he lights up what comes next in the real builder, and checks the work (from v0.63)
![Learn with Sam](screenshots/v0.63/sam-builder.png)
## Learn with Sam: each chapter ends with a match against him (from v0.63)
![Learn with Sam](screenshots/v0.63/sam-table.png)
## Play table: Chess, a board made of cards; the picked piece shows where it can go (from v0.61)
![Play table: Chess](screenshots/v0.61/play-chess.png)
## On a phone: home, lobby, play table and Ask AI (from v0.42)
<p>
  <img src="screenshots/v0.42/phone-home.png" width="24%" alt="Home on a phone">
  <img src="screenshots/v0.42/phone-lobby.png" width="24%" alt="Lobby on a phone">
  <img src="screenshots/v0.42/phone-play.png" width="24%" alt="Play table on a phone">
  <img src="screenshots/v0.42/phone-ask-ai.png" width="24%" alt="Ask AI on a phone">
</p>

## On a phone on its side: the play table and its panels (from v0.42)
<p>
  <img src="screenshots/v0.42/phone-side-play.png" width="49%" alt="Play table on a phone on its side">
  <img src="screenshots/v0.42/phone-side-panel.png" width="49%" alt="The panels on a phone on its side">
</p>

## Home: My games (from v0.34)
![My games](screenshots/v0.34/my-games.png)
## Invite link (from v0.34)
![Invite link](screenshots/v0.34/join.png)
## Builder: a short menu, and everything else as a feature to switch on (from v0.63)
![Builder](screenshots/v0.63/features.png)
## Builder: Rules (from v0.37)
![Builder: Rules](screenshots/v0.37/builder-rules.png)
## Builder: the side panel beside the rules follows the box you write in; the Map walks the formula at the caret (from v0.53)
![Builder: side panel](screenshots/v0.53/rules-side-panel.png)
## Builder: Change Visibility, one box for who sees the cards (from v0.63)
![Builder](screenshots/v0.63/visible-to.png)
## Builder: Move permissions, the board lights up the cells a line is about (from v0.63)
![Builder](screenshots/v0.63/permissions-board.png)
## Builder: Game map, every thing of the game and how a formula gets from one to another (from v0.53)
![Builder: Game map](screenshots/v0.53/game-map.png)
## Builder: a rule's DO is one list, run top to bottom; a "for each row" block names its row and picks rows with where (from v0.52)
![Builder: for each row block](screenshots/v0.52/rule-for-each-block.png)
## Builder: inner rules in the list, with Otherwise for either/or (from v0.52)
![Builder: otherwise](screenshots/v0.52/rule-otherwise.png)
## Builder: a rule knows what started it: "Whenever it changes" and changed, the card whose value changed (from v0.51)
![Builder: what happened](screenshots/v0.51/rule-what-happened.png)
## Builder: Formula words, every word of the formulas in one list (from v0.51)
![Builder: Formula words](screenshots/v0.51/formula-words.png)
## Builder: Checks, a loop the engine ran into is an error; a guess can be marked safe (from v0.53)
![Builder: Checks](screenshots/v0.53/checks-loop-error.png)
## Builder: every list of variables says whose each one is (from v0.51)
![Builder: whose a variable is](screenshots/v0.51/variable-whose.png)
## Builder: formulas say whose a name is, and a list offers what fits as you type (from v0.50)
![Builder: the list as you type](screenshots/v0.50/formula-list.png)
## Builder: a players, sides or cells box picked or written as a formula (from v0.50)
![Builder: pick or formula](screenshots/v0.50/pick-or-formula.png)
## Builder: a variable's "Shown as", what players see (from v0.50)
![Builder: Shown as](screenshots/v0.50/shown-as.png)
## Builder: where a name is used, go there and back (from v0.48)
![Builder: used in](screenshots/v0.48/used-in.png)
## Builder: make a missing name where you type it (from v0.49)
![Builder: a missing name](screenshots/v0.49/missing-name-bar.png)
## Play table: Old Maid, the player before you offers a card face down (from v0.46)
![Play table: Old Maid](screenshots/v0.46/old-maid-offer.png)
## Builder: Functions, each formula says what it gives (from v0.47)
![Builder: Functions](screenshots/v0.47/functions.png)
## Builder: Tables, with a Variable column whose cells name variables (from v0.53)
![Builder: Tables](screenshots/v0.53/tables-variable-column.png)
## Builder: a rule written once, for each row of a table (from v0.45)
![Builder: a rule for each row](screenshots/v0.45/builder-rule-each-row.png)
## Builder: variants of a game, each edited like the game itself (from v0.43)
![Builder: variants](screenshots/v0.43/builder-variants.png)
## Builder: This variant, what differs from the game (from v0.43)
![Builder: This variant](screenshots/v0.43/builder-this-variant.png)
## Builder: Board, click a cell to change it, drag it to move it; the gaps between the cells go down to 0, as on a chess board (from v0.61)
![Builder: Board](screenshots/v0.61/board-gaps.png)
## Builder: How to play, the rules in your words for the players (from v0.54)
![Builder: How to play](screenshots/v0.54/how-to-play-page.png)
## Builder: Player actions, each with the keys that do it on a computer; here four arrows steer with one action (from v0.62)
![Builder: Player actions](screenshots/v0.62/action-keys.png)
## Play table: a game with keys, each shown in the cell it taps (from v0.62)
![Play table: keys](screenshots/v0.62/play-keys.png)
## Play table: values on the cards change as each step plays (from v0.55)
![Play table: values on the cards](screenshots/v0.55/values-change.png)
## Play table: a card held or pointed at, shown big with its values (from v0.55)
![Play table: a card shown big](screenshots/v0.55/card-zoom.png)
## Builder: Deck, in four parts; the same cards are shown once, with their number (from v0.61)
![Builder: Deck](screenshots/v0.61/deck-groups.png)
## Builder: Deck, On the card: what a value shows, its look, its place and how a change is seen (from v0.55)
![Builder: On the card](screenshots/v0.55/deck-on-the-card.png)
## Builder: Deck, the library of looks, each playing on your own card (from v0.55)
![Builder: the library of looks](screenshots/v0.55/deck-look-library.png)
## Builder: Decks (from v0.37)
![Builder: Decks](screenshots/v0.37/builder-decks.png)
## Builder: Look & sound, for each thing the cards do its animation and its sound (from v0.61)
![Builder: Look & sound](screenshots/v0.61/look-and-sound.png)
## Builder: Import / export (from v0.55)
![Builder: Import / export](screenshots/v0.55/import-sample.png)
## Ask AI: was this answer helpful? (from v0.63)
![Ask AI](screenshots/v0.63/ai-thumbs.png)
## Ask AI: it asks only what your rules leave open; click an answer or type your own (from v0.54)
![Ask AI: questions](screenshots/v0.54/ask-ai-questions.png)
## Ask AI: the board comes first; build with it, have it changed or edit it yourself (from v0.54)
![Ask AI: the board](screenshots/v0.54/ask-ai-board.png)
## Ask AI: a new game with its How to play (from v0.54)
![Ask AI: a new game](screenshots/v0.54/ask-ai-game.png)
## Ask AI: another way to play your game, written by the AI and proved by bots (from v0.44)
![Ask AI: a way to play](screenshots/v0.44/ask-ai-way-to-play.png)
## Ask AI: Use your own AI (from v0.34)
![Ask AI: Use your own AI](screenshots/v0.34/ask-ai-own.png)
## Builder: Variables, one row each, options asked at the start first (from v0.42)
![Builder: Variables](screenshots/v0.42/builder-variables.png)
## Builder: Test and Simulate, Vary the options (from v0.41)
![Builder: Test](screenshots/v0.41/builder-test.png)
## Lobby: the seats, each bot with a level of its own (from v0.61)
![Lobby](screenshots/v0.61/lobby-bot-levels.png)
## Lobby: the host picks the variant (from v0.43)
![Lobby: variants](screenshots/v0.43/lobby-variants.png)
## Lobby: the host chooses the options (from v0.41)
![Lobby: options](screenshots/v0.41/lobby-options.png)
## Play table: How to play, behind the book button (from v0.54)
![Play table: How to play](screenshots/v0.54/how-to-play-table.png)
## Play table: seat plates, cards you can play rise (from v0.42)
![Play table](screenshots/v0.42/play-table.png)
## Play table: a speech bubble at a player's seat (from v0.42)
![Play table: a speech bubble](screenshots/v0.42/play-speech-bubble.png)
## Play table: a round's scores wait for everyone (from v0.42)
![Play table: round scores](screenshots/v0.42/play-round-scores.png)
## Play table: a clock for each turn (from v0.60)
![Play table: a timer](screenshots/v0.61/play-timer.png)
## Play table: a vote, with a time limit (from v0.60)
![Play table: a vote](screenshots/v0.61/play-vote.png)
## Play table: a question for a player (from v0.41)
![Play table: a question](screenshots/v0.41/ask-question.png)
## Play table: full screen, Players and Variables on the table (from v0.40)
![Play table: full screen](screenshots/v0.40/play-full-screen.png)
## Play table: each player chooses which variables to see (from v0.44)
![Play table: choosing variables](screenshots/v0.44/play-variables-choose.png)
## Play table: side panel, text size and screen choices (from v0.42)
![Play table: the corner menu](screenshots/v0.42/play-options-menu.png)
## Play table: notes about the game for its host (from v0.43)
![Play table: game notes](screenshots/v0.43/play-game-notes.png)
## Play table: picking cards for a capture (from v0.38)
![Play table: picking](screenshots/v0.38/play-picking.png)
## Your own look: cards, table, motion & sound (from v0.37)
![Your own look](screenshots/v0.37/look-and-feel.png)
## The owner's page: the Library, changed while the app runs (from v0.62)
![The owner's page: Library](screenshots/v0.62/manage-library.png)
## The owner's page: how many people play what, over time; the numbers here are made up (from v0.62)
![The owner's page: Over time](screenshots/v0.62/manage-over-time.png)
## Debugger (from v0.31)
![Debugger](screenshots/v0.31/play-debugger.png)
## Bot panel (from v0.29)
![Bot panel](screenshots/v0.29/bot-panel.png)
## Show in guide: a right click on anything opens the guide at the right part (from v0.63)
![Show in guide](screenshots/v0.63/show-in-guide.png)

# Card Game Engine (CGE) Guide

Welcome to the **Card Game Engine (CGE)**! This guide will help you navigate the process of creating and playing custom multiplayer card games with ease.

---

## Getting Started

### The Home Page

- **Your name**: type the name the others will see. It is remembered in this browser.
- **Create a new game**: opens a room with an empty game in the builder.
- **Join**: paste a room ID or an invite link and click `Join`.
- **Search games**: one search for My games and the ready-made games. It looks in names and descriptions (and the tags of ready-made games); capitals, accents and the order of the words make no difference. The buttons beside it (`2 players`, `4 players`...) choose from both lists too; the tags above the ready-made games choose from those alone.
- **Learn with Sam**: Sam shows you how to make a card game, in 15 short chapters. You build in the real builder, and he hands you its pieces one by one. For every chapter you finish you get a card, kept in this browser. The maker of the app sees the name you give Sam and how far you come (see `What we keep`). It needs a computer.
- **Ready-made games**: a library of games that are ready to play (War, Blackjack, Hearts, Spades, Crazy Eights, Go Fish and more). Hearts, Spades, Old Maid, Blackjack and Crown & Sabotage hold each hand as a fan where you pick any card, and sort hands after the deal. Hearts starts each round with a pass of 3 cards: put 3 cards in your pass spot, and when everyone has, they all change hands together (left, right, across, no pass, then again). It also has the Queen of Spades (13 points), the 2 of Clubs leading and shooting the moon. In Old Maid the player before you offers you one card face down that only they can see; you take it or any card from their hand, throw pairs at any time, and lose a life when the Queen stays with you (3 players, or 4 as a way to play). Blackjack shows each hand as a row, with the dealer's first card face down. Rummy 51 (four players, two decks and four jokers) gives each seat its own meld spots in front of it, fills the table and lets you drag your hand into your own order; it is made for a phone held on its side. Search by name, or filter by number of players and kind of game. `Play` opens a room with the game ready to invite friends; `Start from this` opens a copy in the builder to change it your way. Each one says which version of the app it was last changed in (`v0.60`), with a check when it works with this one; a game that may not work any more says so and is darker, and you can still open it.
- **My games**: every game you `Save & play` is kept in this browser: the last 20, plus any you pin. Each has `Play` and `Edit`, and the `⋮` menu has `Pin (keep for good)`, `Rename`, `Download` and `Delete`. A downloaded game can be read back with `Import / export`.
- **Game pictures**: when you play a game from My games, the table is pictured after the first deal, twice more during the game and at the end. The game's card shows these pictures and flips through them when you hover it. A game never played shows a drawing of its board.
- **Install app**: an `Install app` button shows at the top of this page and, in a room on a phone, in the `⋮` menu, wherever the browser can install (Chrome, Edge) and on an iPhone or iPad. It puts CGE on the device with its own icon and opens it without the browser's bars. On an iPhone the button shows the steps: `Share`, then `Add to Home Screen`. Now and then the card at the end of a game offers it too; `Not now` puts that away. The app still needs the internet: games are played on the server.
- **Send a note**: when the person who runs this app has it switched on, you find it here, in the builder and at the table: write what is broken, missing or good. It doesn't say who you are unless you write it.
- **What we keep**: the link at the bottom of this page. It says what the server saves while the app is being tested (chats with the AI, the rules and look of games you make and play, your name and your chapters when you learn with Sam, counts and errors), for how long, and what stays in your browser.

### Show in Guide

You don't have to look for things in this guide: it can open at the part you need, and that part lights up.

- **The `?` beside a page's title** in the builder opens the part about that page.
- **A right click on anything**, in the builder and at the table, offers `Show in guide` with the name of the part it found. In a box you type in, on a link and on marked text the browser's own menu comes, so you can copy and paste; hold `Shift` to have the browser's menu anywhere.
- **F1** does the same with a key: for what is under the mouse, or for the box you are typing in.
- **In the guide**: the list button shows all its parts, the search finds a word anywhere in it, and the arrow goes back to what you read before. On a wide screen the guide stands beside the page, so you can read and work at the same time; the two arrows make it as wide as the screen.
- **On a phone** there is no right click: tap the `?` beside a page's title, or `⋮` at the top and then `Guide`. The guide takes the whole screen, its search finds the rest, and the phone's Back button closes it.
- **While Sam teaches you** (Learn with Sam, chapters 1 to 14) the guide stays closed: it speaks of things he hasn't given you yet. It is there again in his last chapter, where you make a game of your own.

### Inviting Friends

1. **Copy the invite link**: in a room, click the `Invite` chip in the top bar. It copies a link to the room.
2. **Send it**: friends who open the link pick a name and are in the room. They can also paste the link (or the room ID) into `Join` on the home page.
3. **Your name in the room**: click the name chip next to `Invite` to change the name the others see.

The room ID shows only its last four characters on screen; the eye button next to the chip shows the whole ID.

### If Your Connection Drops

If your connection drops or you reload the page, you get your seat back as soon as you're connected again (the host gets the builder back too). A bar says the connection is lost and that your seat is kept; the others see you as "reconnecting…". After 2 minutes away, your seat is freed. A room closes when the host leaves or the last person leaves.

### The Builder

The game builder has a menu on the left with pages, instead of a row of buttons and pop-up dialogs. The pages are grouped:

- **Set the table**: `Board`, `Deck`, `Players`.
- **Make the rules**: `Rules`, `Player actions` (buttons and card clicks).
- At the bottom: `How to play` (the game in your words, for the players), `Look & sound`, `Checks`, `Game map` (where each name leads, see "The Game Map: Where Each Name Leads"), `Import / export`, `More features`.

A new game has only these, so the menu stays short. The other pages come when your game needs them: `Variables`, `Tables`, `Functions`, `Move permissions`, `Timers`, `Bot goals` and `Test` are switched on in `More features` (see "Choosing Game Features"). A game that uses one already has its page.

A new game opens on `Board`, since every game starts with its table. When you go from `Play` back to `Build`, the builder opens the page you were on. On `Rules`, rules that already have steps start folded to one line; click a rule to open it.

**Apply** and **Discard changes**: pages that edit something (`Players & teams`, `Variables`, `Tables`, `Functions`, `Move permissions`, `Player actions`, `Timers`) keep what you change to themselves until you press `Apply`: then it goes into the game. `Discard changes` takes back everything since the last Apply. A dot beside the page in the menu says that something is waiting.

**A name that is cut off**: when a name or a description is longer than its box, rest the mouse on it and it shows whole.

The top bar holds:

- the game's name: click it to type a name;
- a check pill: `All good` or how many errors and warnings there are (`2 errors, 3 warnings`; on a narrow screen a red and an orange number); click it to open Checks;
- **Ask AI**: opens as a panel beside the page and can stay open while you work;
- **Library**: opens the ready-made games without leaving the room (see below);
- **Save & play**: sends the game to the table and opens Play.

**Library in a room**: the host can click `Library` in the top bar to pick another ready-made game. `Play` loads it and takes everyone to the lobby: friends stay in the room, and a game being played ends. `Edit` loads a copy into the builder.

The old "Submit" button is now **Save & play**, and the old "Play Game" / "Create Game" buttons are now a **Build / Play** switch in the top bar.

### Setting Up Players

#### Understanding Players vs Users

In CGE, **players** and **users** are separate concepts:

- **Players**: Game positions created by the room creator (e.g., "Dealer", "Player 1", "North", "South"). These are permanent parts of your game setup.
- **Users**: People who connect to your room (shown as User 1, User 2, etc.). They can be assigned to players or remain as spectators.

#### Defining Players

1. **Open Players**: Click `Players` in the builder menu (under "Set the table"). With **Teams** on it is called `Players & teams`.
2. **Add Players**: Click `Add Player` to create a new player.
3. **Configure Each Player**:

- **Name/Role**: Enter a name or role identifier (defaults to "Player 1", "Player 2", etc.). This can describe the role (e.g., "Dealer", "Attacker") or just be a player number.
- **Description**: Add an optional description of the player.
- **Perspective**: the side of the table this player sits at. On their own screen the whole board turns, so that this side is at the bottom, nearest to them, as if they sat there. It is one and the same board for everybody, only seen from another side: cells, rules and who sees which card don't change.
    - **Bottom**: they see the board as you draw it on the `Board` page. A new player gets this.
    - **Top**: they sit across: the top row of your board is at the bottom of their screen.
    - **Left**: they sit on the left: the left column of your board is at the bottom of their screen.
    - **Right**: they sit on the right: the right column is at the bottom of their screen.
    - **Example**: a game for two. You draw Anna's hand along the bottom row and Ben's hand along the top row. Give Anna `Bottom` and Ben `Top`: now each of them has their own hand right in front of them, and the other's hand on the far side. With `Bottom` for both, Ben would play with his hand at the top of his screen.
    - With four players around the table, give each one the side their hand lies on. A board that everybody should see the same way (a quiz, one shared field) keeps `Bottom` for all.

- **Team** (only when **Teams** is on): the team this player is in, see below.
- **Delete**: the bin at the end of a row takes that player out. A game has at least one player.

4. **Maximum Players**: You can create up to 6 players.
5. **Apply**: Click `Apply` to put the changes into the game; `Discard changes` undoes changes made since the last Apply.

Under **More**, at the end of the page:

- **Players can undo**: an `Undo` button in the dock takes back your last move or button press, with everything the rules did because of it. The host can take back anyone's. What came by chance comes again after it: a shuffle gives the same order, `random(1, 6)` the same number, so nobody can undo until the cards are good. Off by default.
- **Players may choose their own seat**: who joins sits down by themselves, also on a seat a bot plays. The host can switch it for one table in the lobby. Off by default: the host seats the players.

#### Teams (optional)

Players who play together as one side, e.g. 2 vs 2. Not on the page? Switch on `Teams` in `More features`.

- In `Players & teams`, click `Add Team`, name it, and pick each player's team in the **Team** column.
- Players with no team play on their own (the engine gives them a one-person team).
- Teams show as chips in the builder and as a badge under each player during play.
- Click `Apply` when you're done.

### Choosing Game Features

A new game starts small: the builder shows only what every game needs. Click `More features` at the bottom of the menu and press `Switch on` for what your game needs. The builder then goes to the place where it lives and says what you find there. You can switch on more at any time.

- **Switch on** shows its page in the menu, or its part of a page, and its steps in the lists of the rules. The game itself doesn't change by it.
- **In use**: what your game already uses is on by itself, and the page says where. Click a place to go there. So a ready-made game or one the AI made has everything it needs.
- **Open** goes to where a feature lives. **Switch off** is offered only while nothing uses it, so nothing you made can be hidden.
- **More in Features**: the last entry of a list in a rule. What a step can do that isn't there yet, you switch on here, and you come back to your step.

**For your rules**

- **Variables**: things the game remembers: points, whose turn it is, the round. They get a page of their own. See "Game Variables".
- **Tables**: a list of things that belong together, such as each player with their hand and their pile. They get a page of their own. See "Tables".
- **Functions**: a long formula gets a name once, and many rules use the name. They get a page of their own. See "Your Own Functions".
- **Repeating in rules**: write a step once and let it happen for every player or every pile, or let steps happen at the same time. In a rule, below its steps: `+ For each row` and `+ At the same time`. See "Using Inner Rules".
- **Questions and votes**: a player chooses something, such as a colour or a bid, or everybody votes. In a rule: the steps `Ask` and `Call a Vote`.
- **Timers**: a clock for a turn, a round or the whole game, and what happens when the time is over. They get a page of their own. See "Timers".

**For the players**

- **Teams**: players who play together as one side, such as 2 against 2. They are on the page `Players`, which is then called `Players & teams`.
- **Move permissions**: who may move cards by hand, from where, to where and when. They get a page of their own. See "Move Permissions".
- **Keys**: keys of the keyboard that do a player action, such as Space to draw a card. They are at the end of each player action: `Add a key`.
- **Variants**: other ways to play the same game: with 3 players, with a smaller deck, with other rules. `+ Variant` then stands at the top of every page. See "Variants of a Game".

**For how it looks**

- **Values on cards**: give cards something of your own, such as power, a price or points, and show it on the card. On the page `Deck`: the parts `Values` and `On the card`.
- **Effects and own sounds**: choose how cards move and what one hears, and use your own sounds and music. On the page `Look & sound`, and on the steps of a rule. Without it, cards still fly and sound.

**For bots and testing**

- **Bot goals**: tell bots what is good for them, so they play better. They get a page of their own. See "What Counts for Bots".
- **Test**: bots play your game hundreds of times, and you see what goes wrong and who wins. It gets a page of its own. See "Testing with Simulate".

### What Counts for Bots

Medium and Hard bots think ahead: they try each move in pretend games and take the one that goes best. **What counts** tells them what "best" is while the end of the game is still far away. You find it on the page `Bot goals`, and on the page `Test` under `Who plays`. It changes nothing for people. Not in the menu? Switch on `Bot goals` in `More features`.

- **What counts**: a formula that says how good a player stands, the higher the better, with `me` for the player: `me.Score`, `0 - cards(me.Hand)`. When everyone wins or loses together, write it without `me`: `game.Level * 10 + game.Lives`. It helps Medium and Hard bots in a long game, where they can't see the end, and they need it in a game where several players act at the same time. Empty: they find out by themselves with practice games.
- **One line**: bots follow it exactly as you wrote it. Use this when you know what counts.
- **Several lines** (`Add a line`): write what matters, one thing on each line: `me.Score`, `me.Lives`, `abs(21 - me.Points)`. Bots play practice games and find out how much each line counts, and whether more or less is better. They always look at the cards in hand too, so no line is needed for those. Anything else you leave out is ignored, so write everything that matters: bots with half of it can play worse than bots with nothing written. The `End Game` steps must say who won.
- `Let bots practise now` shows what they found beside each line: an arrow (more or less is better) or a dash (almost no difference, or not sure), and a bar as long as the line counts next to the strongest one. Bots in a room go by exactly this. It takes a few seconds, and you can stop it.
- When practice can't tell, the box says why: no `End Game` says who won, too few practice games came to an end, nobody won any of them, or nothing in the lines told the winners from the others. Practice games are played at random, so in a game that random play never wins, write one line.
- Back to one line: followed exactly again.

### Setting Up the Game Board

#### The Board Page

Each cell has a number, its place on the board, and most have a name. The first tool, `Pick`, does nearly everything; the others do one thing to many cells at once.

- **Click a cell** to see and change everything about it: its name, who sees it, how its cards lie, its size, whether the deck starts there or the game doesn't use it.
- **Drag a cell** to move it. On a phone, tap it first, then drag it (or tap `Move` and then the place).
- **Drag a corner** of the picked cell to make it bigger or smaller (or use the − / + buttons of its `Size`).
- **Draw over empty squares** to pick several, then change them all together or `Merge into one cell`.
- **Undo and Redo** are the arrows above the board, or Ctrl+Z and Ctrl+Y.
- **Rows and columns**: with a cell picked, add a row above or below it or a column beside it, or remove its row or column. `Board size` adds and removes at the bottom and at the right.
- **Many cells at once**: choose `Who sees it`, `Name`, `Card layout`, `Not used` or `Merge`, then click cells or draw over them.

#### Who Sees It: Paint the Cells

Define which players can see each cell by default. A cell without a colour was never painted: everyone sees it. That is so whatever else the cell has (a label, merged squares, a card layout).

1. **Visibility Options**: with a cell picked, or with the tool `Who sees it` (to paint many cells), you'll see buttons for:

- **All Players (Green)**: Cell is visible to all players
- **No Players (Red)**: Cell is hidden from all players
- **Individual Players**: Each player you created (shown with unique gradient colors)

2. **Apply Visibility to Cells**:

- With a cell picked, click the buttons: each is switched on or off for it
- With the tool `Who sees it`, choose one, then click cells or draw over them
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
- To take a colour off: click the cell again with the same choice. `All Players` on a green cell, `No Players` on a red one, or the last player or team left on a cell: the cell has no colour again and everyone sees it.

5. **Team Visibility**: When the game has teams, each team gets a button too. Clicking a cell with a team button makes it visible to everyone on that team (click again to remove the team).

#### Name: Call a Cell Something

Give cells short names like "Draw pile", "Table" or "South hand": pick the cell and type in `Name`. To give many cells the same name, use the tool `Name`: type it, then click them (nothing typed: they lose theirs).

Names show in the grid preview (the name in the middle of the cell, its number small in a corner) and on the table during play: inside a cell while it is empty, next to it once it holds cards. Each player can change that for themselves (see "Your Own Look").

#### Where the Deck Starts

Pick the cell where the starting deck is placed when the game is created, usually the draw pile, and click `Deck starts here`. The preview marks it with an orange "Deck" badge (cell 0 by default).

#### Not Used: Squares the Game Doesn't Need

Click the tool `Not used`, then click the squares your game doesn't need or draw over them (click one again to use it again). They are crossed out in the preview, left blank on the board during play, and cards can never be moved there by hand.

#### Move Cells

A cell's number is its place on the board, and rules, buttons, permissions and tests name cells by number. When you move a cell, change its size, or add a row or a column, every place that names it gets the new number, so nothing has to be fixed by hand (a picked cell says in how many places it is used).

- **Squares only trade places**: the empty squares a cell lands on go to where it was. A square that was Not used stays Not used.
- **Where a cell is already**, the two change places. If they don't fit any other way, they also trade their sizes. After it, `Use ... instead` lets the first cell take the place and the name of the second: what named the second now means the first, and the second goes.
- **A cell made bigger over another one**, or merged with it, takes it in: what named the other now names the whole.
- **Made smaller**, the squares it leaves become like the board's other empty squares.
- **A row or column put through a merged cell** makes it bigger, one taken out makes it smaller. One with a cell a rule still names stays, and the page says which places name it.
- Now and then a formula works a cell number out (`10 + game.Seat`) or compares cells by order (`here < 12`). Those are listed under "Check these yourself" after the move.
- **In a game with variants**: a move made in `The game` is also made in every variant that uses the game's own board. A variant with a board of its own (another size, cells in other places) keeps its board exactly as it was. Either way no variant is left naming an old cell number.

#### Hands and Piles: Merge Cells and Card Layouts

A cell can be bigger than one square, show all of its cards, and let players take any of them. These are three separate settings; a cell you don't touch works as before (one square, a neat pile, only the top card can be taken).

- **Merge**: drag a corner of the picked cell over the squares it should cover (a hand along the bottom row, a discard pile in the middle), or use the tool `Merge` and draw over them (or click two corners). `Split`, or a click with the tool `Merge`, makes it single cells again: the first keeps the name.
- **Card layout**: with the cell picked, choose what its cards lie as and which cards players may take. Layouts only change how the cards look:
    - **Pile**: a neat pile, only the top card shows (the default)
    - **Scatter**: a messy pile, every card lands a little off and turned; the newest lies in the middle, on top, so everyone sees which card was played last (a discard pile). **The last card** can also lie **Anywhere** in the cell: then each new last card lands somewhere else, all of it inside the cell, at the same spot for everybody, and it stays there until another card becomes the last one. A bigger cell gives it more room. (For a target to hit, or cards thrown on the table.)
    - **Fan**: a hand held in an arc, facing the middle of the table
    - **Row**: a neat line along the longer side, overlapping when crowded (cards laid down, books); in a tall cell
      the cards lie sideways like a fan's
    - **Grid**: neat rows filling the cell (a market)
    - **Cascade**: a column stepping down (solitaire)
- **Players may take**: `The top card` (the default) or `Any card`. With any card, a player picks the card they want from the cell; move permissions still decide which ones are allowed, and the others are dimmed.
- **Players may reorder** (spread-out layouts): players drag a card of the cell to another place in it to put their cards in their own order (a hand). The new order is kept by the game and everyone sees it; no rule runs and it is not a move.
- **Outline when empty**: whether the empty cell shows its outline and name on the table. `Automatic` (the default) shows them where players take, put or pick cards themselves; a cell only the rules use (a discard pile they fill, a deck they deal from) stays blank until a card lands. Pick `Always` for an empty place players should know about (where the cards they pass will lie), `Never` to keep a cell blank.
- **Shown**: `Always` (the default), or `Only while something is true` with a formula: a place that is used now and then (a vault for one phase, the spell being played) is on the table only then, and its place stays empty meanwhile. `me` is the player who looks, so each player can see their own. Only looks: the cards in it and the moves allowed there stay as they are, so give a move onto it the same condition; a player who may put or must pick a card there sees it anyway.

A typical hand: merge a row of squares, give it `Fan` and `Any card`, and paint it visible to its player only. The other players see the backs of the cards, so they know how many are left.

#### Gaps Between the Cells

The box `Gaps between the cells` on the `Board` page says how far apart the cells stand, for the whole board. The board on the page follows as you slide.

- **Small**, **Medium** and **Big** put both sliders in place. `Medium` is the usual gap, the one a game has that says nothing.
- **Width** and **Height**: the gap between cells side by side, and the one between cells above each other. At `0` the cells touch: the squares of a chess board, a map or a snake's field become one picture. One slider at 0 alone makes rows or columns that hang together.
- Sides that touch are straight, and a cell a player may click or put a card on has its frame inside. On a small screen the gaps shrink with the cells.
- When the cells stand as close as `Small` or closer, there is no line for names between the rows: a cell shows its name while it is empty.
- With gaps smaller than `Medium`, what can touch stays together: cells set to `Pile` or `Scatter` beside each other. Hands, other cells that spread their cards and `Not used` squares use the rest of the table (see `Hands use the free space` below). Leave a row or a column of `Not used` squares between a board whose cells touch and the piles and buttons that are not part of it.
- On a board where no two piles lie side by side a small `Width` changes almost nothing, and the same goes for `Height`. The hint under the sliders says so.

#### While Playing: Table Size

The box `While playing` on the `Board` page decides how big the cards are. A game that leaves it alone looks as before.

- **Fill the table** (on for a new game): the board uses the table's whole width and height instead of card-shaped squares. Switch it off for a board of equal, card-shaped squares. It is where every player starts: each may switch it for their own screen while playing. Rows and columns get room from what they hold (your own hand more, rows of `Not used` squares less) and every card on the table has one size, as big as the tightest cell allows.
- **Hands use the free space** (on for a new game; with Fill the table and gaps smaller than `Medium`): cells that touch stay together, hands and `Not used` squares use the rest of the table, so a hand is as wide as with the usual gaps. Off: the whole board stays tight in the middle, hands too. Players may switch it for their own screen as well. It goes by how the board is set up, never by the cards lying there, so the board doesn't move while you play. With `Medium` or bigger gaps it changes nothing, because the hands already use that space; you can still set it ahead.
- **Bigger cards on each player's screen** (with Fill the table): `Only you` (the default: a cell only that player sees, such as their hand, gets bigger cards on their own screen), `You and your group` (also cells they see with other named players or their team, never cells everyone sees) or `None`.
- **Best on a phone held**: `Any way` (the default), `Upright` or `On its side`. A player holding their phone the other way sees a small hint to turn it; the game still plays. On an Android phone the hint is a button that turns the screen for them (see `Turn screen` under Full Screen and Panels).
- A row keeps the gap for cell names under it only where a name is drawn, so boards without names on every row get bigger cards by themselves.

#### The Deck Page

Everything about the game's cards is on the `Deck` page, and it is kept as you edit (there is no Apply). It has the parts `Cards` and `Pictures`, and two more while `Values on cards` is on in `More features`: `Values` and `On the card`.

**Decks**

A deck is a whole set of cards for any game: the cards, their choices (ranks, suits), card variables and pictures.

- `Decks` at the top of the page opens the gallery. **Ready-made**: `Standard 52`, `Standard 54` (with two Jokers), `40 cards` (Ace to 7, Jack, Queen, King), `32 cards` (7 to Ace) and the `Colour deck` (Mau's cards and pictures). **My decks**: the ones you saved.
- **Use this deck**: the game's cards become this deck. When the game already has cards you are asked first, and you see what the checker would newly say about your rules (a rule that reads a rank the new deck doesn't have, for example). Rules, the board and everything else stay.
- **Add its cards**: its cards join the cards the game already has. Choices and card variables of the same name are shared; new ones are added.
- **Save as deck** (or `Save this game's cards` in the gallery): keeps this game's cards as a deck of your own, on this browser, to use in another game. Saving under a name you already have updates that deck. A deck in My decks can be renamed, downloaded as a file (to keep, or to give to someone) and deleted.
- **Upload a deck**: a deck file, or a game file to take its cards from.

**The cards**

- **Add cards**: tick the suits you want under "Suit to add", then click a rank (Ace … King, Joker) to add one card of that rank in every ticked suit.
- **Remove all** takes every card out of the deck, after asking.
- **Nothing shuffles this deck yet** stands beside the number of cards when every game would start with the same cards. `Add a shuffle rule` makes the rule "Shuffle the deck" for you, which runs when the game starts. `Show it` opens that rule, `Undo` takes it away again. Meant like that (a fixed order, a puzzle)? Then leave it: it is only a tip.
- **Edit a card**: click a card in the deck. Its form opens beside the cards and stays in view while you scroll (on a narrow screen it opens right under the card's row). Give it its own name, another rank or suit, its own value of a card variable, another picture, or more copies of it. `Behind it` says what is behind this one card, and `Its name on the card` whether its name is written on it (both below). The mark in a card's corner removes it.
- **The same cards as one**: when a deck has a card more than once, `Group same cards` above the cards shows every different card once, with its number on a corner (×20); the line beside it says how many there are ("511 cards, 31 different"). In the form `How many` adds copies or takes some away, and what you change changes all of them. The mark in the corner removes them all, after asking. To change just one, click `Change only one` or untick the box: then every card stands by itself. Cards are the same when everything about them is: name, rank, suit, picture, own values and the rest. A card that has become the same as another one joins it when you close its form. The box only changes how you see the deck, never the game.

**Pictures**

A card's picture has nothing to do with its values. Standard cards (Ace to King, the Joker) come with their pictures; a card without a picture shows its name.

- **Add pictures**: SVG, PNG or JPG files, many at once. A file goes on the cards it names by itself. Every word of the file's name must be found on the card: in its name (that counts most) or in its other values (rank, suit, Color, a card value such as the Ability "Cavalry"), with at least one word in the name when the card has a name of its own. The card may have more words than the file: `recruit.svg` goes on a card named Recruit $1 ⚔1 ♥2, a lone `crimson.svg` on every Crimson card, while `crimson-1.svg` never goes on Crimson 7. The words may be in another order or joined differently (`7_Crimson.png`, `Queen-Spades.png` for Queen of Spades), but must be spelled the same (no plurals). A file named exactly like the card fits best; otherwise the one that says the most about the card, then the one that leaves fewer words of its name unsaid. Two that fit equally well go on no card: the note under the buttons names them, and you pick by hand. A file named `back` becomes the back of every card of the game. Photos are made smaller when you add them. `Match to cards by name` puts every picture on the cards named like it again.
- **From the app**: the card pictures that come with the app, in sets and groups (today the Colour deck's 55 and the Chkobba cards: 40 faces in a Tunisian look and their back). Click single pictures, `Select all` of a group or `Select the whole set`; they join your pictures like uploaded ones and take no room in the game.
- **Standard cards** (in a card's Picture box): also offers the picture of every standard card, so any card can show the Queen of Spades. Standard pictures follow each player's own face style; your own pictures look the same for everyone.
- **A card you add later** finds its picture by itself: the one the cards like it already show, else the picture that fits it best. So a new Crimson 7 isn't a blank card when Crimson 7 already has a picture.
- **One card**: click a card. Under `Picture` every picture it can show is drawn on the card: click one (`None` shows the name; type in `Find a picture` when there are many). Only this card changes (with its copies, while the same cards are grouped). `Upload its picture` adds a new file and puts it on every card of the same name.
- **A file called anything** (`IMG_2041.png`): put it on a card this way and it is called like that card from then on, so cards of that name added later get it too. It keeps its own name while cards with different names show it. Renaming a card or a choice (Crimson to Red) takes the picture's name along.
- **Fit, Fill or Stretch**: what happens when a picture doesn't have the card's shape (a card is 3 wide and 4 high). `Fit` shows the whole picture (what it leaves free shows what is behind the card), `Fill` covers the card and cuts off what sticks out, `Stretch` pulls the picture to the card's shape. The cards on the page show the result as you choose.
- **Behind the cards** (`Pictures` part, also for a game without pictures of its own): `Usual card` is the one every game has, `Card in a color` is the same card in a color you pick, and with `Nothing` the table shows through everything a card leaves open: the empty parts of a picture (a round coin, a shell, a figure standing on the table), or the space around a name or a rank and suit. Its letters then take the table's own ink, light on a dark table and dark on a light one, and hearts and diamonds get a light edge, so they can be read on every table. Names and ranks that lie on each other never show through each other, pictures lie on each other as things do (a shell on a shell), and you still click the whole card, not only its picture. On a neat pile the card under such a card shows through it, with the values drawn on it: a chess piece needs no picture of its square, it stands on the square's own card. A player sees that lower card only if they may see it face up, else its back. If only one picture of a pile should be seen, keep the others in another cell, or turn them face down with `The back of the cards` on `Nothing`. Pictures need empty parts for it (SVG, PNG and WebP can have them, JPG can't).
- **One card for itself**: click the card under `Cards`. `Behind it` starts with `As the game says`; pick `Usual card`, `Nothing` or `Card in a color` for this card only. So one ghost can float over the table in a game of usual cards, or one usual card can lie among coins.
- **The names on the cards** (same place): a card without a picture, or a rank and suit, shows its name. With `Not shown` the name is only for you: rules, messages and the lists here use it (the `Cards` part writes it under the card), and the card shows just its picture and its values. One card can have its own: `Its name on the card` in its form. A card with no picture, no value and no name is empty, and with `Nothing` behind it nobody finds it on the table: the page tells you, and so does `Checks`.
- **The back of the cards** (same place): `The app's` is the back picked on Look & sound, or a player's own. `Your picture` puts a picture of yours on every face-down card, and `Behind the back` says what is behind that: `As the cards`, or one of the same three. With `Nothing` a face-down card is not seen on the table at all, by anyone: right for a hidden trap, wrong for a pile to draw from. The back is always the same for the whole game, because a card with a back of its own would give away which card it is.
- The pictures are saved with the game in `My games`, and the other players get them when the game loads. A game's pictures may be 3 MB together.

**Values: what a card has**

Not on the page? Switch on `Values on cards` in `More features`.

Every card has a value for each card variable. Rules read them as `this.Rank`, `cell(16).top.Suit` or `cell(17).cards.sum(c => c.Points)`.

- **Rank, Suit and Color** come with every game. Rename them (`Rank` → `Number`, `Suit` → `Colour`), change their choices (add `Skip` or `Crimson`, rename, reorder, remove), or switch one off. Each Rank choice counts as a number in formulas and when sorting: make the Ace count 14 by changing its number. Removing a choice removes the cards that have it (you are asked first). The ↺ button ("Back to the standard Rank") undoes your changes.
- **Color** is Red for Hearts and Diamonds, Black for Clubs and Spades. `Change how it's worked out` turns that into a value and exceptions you can edit.
- **Your own card variables**: `Add a card variable` for anything else a card has, e.g. Blackjack points or Hearts penalties. It is a Number, a Yes / No or a Choice. Its value is a value or a formula about the card (`min(this.Rank, 10)`); add **Exceptions** to give some cards another value ("Cards where this.Rank = Ace get 14"), the first one that matches wins. A card variable can use other card variables (`this.Points * 2`), as long as they don't use each other in a loop. **Rules can change a card's value** during play (Set Variable and Add To Variable on the cards you name, e.g. "when a unit is deployed, it gets +1 Power"): the new value goes with the card wherever it moves. A card variable's formula fills in every card's value once, when the game starts, so nobody types them by hand; it is not worked out again, so a value worked out from another one (`this.Power * 2`) keeps its start value when a rule changes Power (change both, or write `this.Power * 2` where you read it). **Reset Card Variables** gives cards their own values back (a new round that deals the same cards again); a new game always starts with them.
- **Table of every card** lists every card with each card variable's value. Type in a box to give that one card its own value: it is pinned (📌) and the formula no longer changes it, so even two copies of the same card can differ. Clear the box, or click the pin, to let the formula decide again.
- **Players can see it**: when ticked, players read the value on the big card (see Looking at a Card Closely). `Show it on the card` draws it on the card itself. In a game that changed Rank, Suit or Color, those show too.

The sample game **Chkobba** (Import page, v0.37) uses the ready-made 40 cards and gives Rank its own numbers on the Deck page (Queen counts 8, Jack 9, King 10), so its formulas read `this.Rank`; it is played with the Chkobba cards, pictures that come with the app. The sample game **Mau** (Import page, v0.36) is played with cards of its own: four colours, numbers, Skip, Turn Around, Draw Two and Wild cards, each with its own picture.

#### On the Card: Show Values

Not on the page? Switch on `Values on cards` in `More features`.

A card can show its own values: health in a heart that empties, attack on a sword, a counter that fills. When a rule changes one, everybody sees it happen at that moment. Only looks: rules never read them, and whoever can't see a card's face can't see its values.

- **Add one**: `Deck` page, `On the card`, then click a card variable (or `A formula`). The **library** opens with every look playing on your own card; click one and it is finished: each look comes with a place, colors and a way to change that suit it. The first row has ready ones for health, attack, cost, points, counters and timers. A card holds 4 values at most.
- **Looks**: 56 of them, in four groups: numbers and badges (badge, edge tab, flap clock), bars and gauges (health bar, ring, hourglass, thermometer), counted pieces (hearts in a row, coins, dice) and the card itself (cracks, frost, closing doors, a line around the card). A look that counts pieces says how far it counts; above it stays full and adds a "+".
- **What it shows**: a card variable, or a formula about the card that may read the table too (`this.Attack + drummers(this)`): it is worked out again after every step. **Normal** is what it normally is (left blank: what the card started with), **Full at** and **Empty at** are the ends of a bar (left blank: the variable's Highest and Lowest, else Normal and 0). It can show always, only while it isn't normal, or on a condition.
- **Look**: colors, shape or icon (47 drawings, with a search), your own words for the look `A word`, and how the number is written.
- **Place**: drag it on the card, or pick a corner or a side. The icon and its number each have their own size, and the number sits on the icon, in its corner or beside it. In a hand only the left side of a card is free.
- **When it changes**: how the amount gets there (it counts, runs point by point, leaves a pale trail) and up to three effects for going down and three for going up (a floating number, a shake, claws, confetti). **More is good, bad or neither** decides the color of a change: a cost that goes up is red.
- **Try it**: the buttons under the card change the value so you see it happen, and the row below shows the card at every size and in a hand.
- **A state** (`Add`, then `A state: frozen, asleep, sideways…`): how the card is for as long as something is true: `Frozen`, `Poisoned`, `On fire`, `Asleep`, `Shield`, or `Lies sideways` (a card that was used this turn). Give it only a condition (`this.Frozen > 0`): it comes, stays with a quiet movement and goes by itself when a rule changes the variable. A card has 6 states at most, besides its 4 values.
- **On small cards** the first two values show; the others are seen on a big card (see Looking at a Card Closely).
- A value of a variable players may not see stays off the cards: the page and the checks say so. A slow device plays fewer effects by itself; with `Reduce motion` on, the number simply changes.

### Move Permissions

Click `Move permissions` in the builder menu to decide who may move cards by hand. Buttons and rules can always move cards. Click `Apply` to keep the changes. Not in the menu? Switch on `Move permissions` in `More features`.

1. **Default**: choose what happens when no line matches a move: `Allow every move` or `Deny every move`.
2. **Lines**: click `Add Line`. Each line reads as a sentence, e.g. "Deny Bob taking from Hand B when game.Current <> me":
    - **Effect**: Allow or Deny.
    - **Players / Teams**: who the line is about (nobody picked = everyone).
    - **Moving**: taking a card from the cells, putting a card onto them, or both.
    - **Cells**: click the button to pick cells on the board (none picked = every cell).
    - **Only when** (optional): a formula; `me` is the player moving, `here` the cell, and `this` the card being taken from the cell (the top card, or the card picked where players may take any card) or, for a cell cards are dropped on, the card already on top there (not the one moving: judge that one on its Taking from line, e.g. `this.Cost <= me.Balance`), so one line can cover a whole hand and still judge each card: `this.Suit = game.Lead_Suit` (follow suit), `cards(here) = 0` (only empty cells). The note under each line's Only when says which it is for that line.
    - **Visibility choices** (Allow lines that cover putting cards down): the visibility options a player gets there. Only `Cell` means no choice is asked: the card takes the cell's visibility. A new line starts with that; none picked lets the player choose, also face down.
    - **Note** (optional): a few words for yourself about what the line is for, such as "Only on your turn". Players never see it.
    - **When a card can't be played, say** (lines about taking cards, optional): a card a player may not play shakes when tapped; these words show above it, such as `Follow suit`. Parts in `{ }` are formulas: `Play {game.Lead_Suit}`. The words of the line that decided are shown.
3. **Order matters**: when several lines match a move, the **lowest** one wins. Drag lines to reorder them.
4. **What the lines add up to** is said under them as you change them, from the same checks as the Checks page: a player who may pick cards up but put them nowhere (with "Deny every move", a move needs a Taking from line **and** a Dropping onto line), may put cards down but pick none up, or may do nothing while others move cards. **Line N** shows the line it is about.

**The board beside the lines**: the side panel shows your board next to the lines, so you see which cells a line is about. The cells of the line your mouse is on light up, else those of the line you write in. A formula counts too: in a line for each row of a table `row.Hand` lights up every hand. A line for every cell lights them all. **Side panel** at the top of the page opens and closes it, and its chips show your tables and the Map, as beside the rules.

**Turns come from permissions**: a player whose moves are all denied is waiting. For example, start from `Deny every move` and allow each player to take from their hand and put onto the table only when `game.Current = me`; your rules decide when the turn passes (e.g. an "End turn" button).

When this feature is on, spectators can't move cards.

### Game Variables

Click `Variables` in the builder menu to define values your rules can change and react to: rounds, phases, whose turn it is, bids, scores. Click `Apply` to keep the changes. Not in the menu? Switch on `Variables` in `More features`.

- **Name**: the one word formulas use, e.g. `Round` (written `game.Round`). Letters, digits and `_` only: a space you type becomes `_`.
- **Shown as** (optional): what players see. Empty: the name with `_` shown as spaces (`Lead_Suit` is seen as "Lead Suit").
- **Type**: Number, Yes / No, Choice (an ordered list such as Deal, Bid, Play; drag to reorder), Player, Player list (e.g. a turn order), Cards or Cell.
    - **Cards**: a list of cards, in order. Each card remembers the cell it was taken from. It starts empty. Player actions fill it with the cards a player picks, and **Set Variable** can keep cards in it for later.
    - **Cell**: one cell of the board, or none. It can have a starting cell.
    - Cards and Cell variables are always one for the whole game (no value per player or per team). Players who may see one read only how many cards it holds ("2 cards"), never which.
- **Belongs to**: one value for the Game, one per player, or one per team. (Variables that belong to each card are made on the `Deck` page.)
- **Starting value** and **Starting cell** (for a Cell variable): every variable goes back to it when the game starts. The `ƒ` button in the box lets you write a formula instead (`random(1, 6)`, `players() * 10`, `game.players.random`): it is worked out once, when the game starts, for each player or team its own.
- **Who can see it**: Everyone, its owner (the player, or the team's members), the owner's team, specific players or teams. Pick nothing to hide it (only rules use it).
    - **Players** and **Teams**: the boxes that come beside it for specific ones: which players, which teams.
- **Ask when the game starts** (a game variable that is a Number, Yes / No, Choice or Player): it becomes an **option** the host chooses in the lobby before the game starts, e.g. how many lives, which goal, an easy or hard mode. Its starting value is the default. Options are listed first, under "Asked when the game starts".
    - A number can be limited: **Players choose from** a list (e.g. 8, 10, 15), or a **Lowest** and **Highest** (e.g. 1 to 5). A Player option may also be "a random seat".
    - Rules may still change an option's variable during play (lives that go down), but then it no longer shows what the host chose: keep a choice that must stay (a goal) and count in another variable.

New games start with a **Score** variable (a number per player, visible to everyone). Rename it, change it or delete it like any other variable.

### Tables

A table ties things together, so a rule can be written once for all of them. The usual one has a row for each seat: its player, hand, spot on the table and won pile. Click `Tables` in the builder menu, then `Apply` to keep the changes. Not in the menu? Switch on `Tables` in `More features`.

- **Add one**: `New table`, then `Seats: a row per player` (a first table made from the game's players) or `An empty table`.
- **Columns**: each has a name and a type: Number, Yes / No, Text, Player, Players, Team, Cell, Cells, or one of a Choice variable's choices (or a card's Rank or Suit), or Variable.
- **A Variable column** names a variable in each row (Damage: `Damage_Left`, `Damage_Middle`, `Damage_Right`), all of one kind the column says (a number of the game, a player's number...). Then one step changes each row's own: in a block for each row of Lanes as lane, **Add To Variable** with the formula switch on in its Variable box and `lane.Damage` adds to that lane's variable, instead of one inner rule per variable. In a formula `lane.Damage` reads the value; a player's or side's variable says whose: `lane.Hurt.of(lane.Player)`. Renaming a variable renames it in these cells too.
- **Cells**: a cell holds a fixed value picked from what the game has (a player, a team, a cell of the board), a variable (`game.Turn`), or a formula. Rules never write into a table: to change what a cell says, point it at a variable and let a rule change the variable.
- **A column worked out by a formula**: write the formula once on the column and every row gets it, e.g. a Power of `row.Spot.top.Rank + 20 * (row.Spot.top.Suit = game.Lead_Suit)`, where `row.Spot` is the row's own Spot. A row may still hold a value of its own.
- **Rows are found by this column** (a tick on one column, e.g. Player): the table's key. Then `me.Hand` is the hand of the row whose player is me.
- On a desktop a table is a grid (with a full screen button); on a phone each row is a card.

**For each row of** (on a rule, a player action, a permission line and a test, and as a block in a rule's DO list): pick a table and the part is written once and runs once for every row. Inside it `row.` before a column's name stands for that row's own: "When a card is moved from `row.Hand` to `row.Spot`" is one rule for every seat, and one permission line "Allow `row.Player` taking from `row.Hand`" covers every hand. A button made for each row of a table of bids becomes one button per bid ("Bid `row.Tricks`"). With `Finish first` on, the rows that fire together run as one group.

**Reading a table in a formula**:

- `me.Hand`, `South.Hand`, `game.Turn.Hand`: the row found by the table's key (a player, a Player variable).
- `tables.Seats.at(1).Hand`: the second row (rows count from 0, so `at(0)` is the first).
- `tables.Seats.find(Hand = this.cell).Player`: the row whose values you name (who holds this card); `find(Player = me, Lane = 2)` names several. It gives one row, or nothing; when more than one row matches, the host is told and the step doesn't run (use `where(Player = me)` for all of them). The Checks page warns while you build when the columns you name repeat in the table.
- `tables.Seats.Hand`: every row's, anywhere a list goes, e.g. `cards(tables.Seats.Hand)`, `max(tables.Seats.Power)`, Move Cards from `tables.Seats.Spot`.
- `row.next.Hand` inside a part written for each row: the next row's, going round (`row.previous`, `row.next(2)`).
- `row.Spot.top.Rank`, `row.Player.Score`: a card or player variable of what the row's cell or player names.

Lists can be worked out too: a permission line's players, teams and cells, where a player action picks from and who sees a button may hold `me.Hand` or `game.Dealer` beside fixed entries, and **Card Moved** takes several cells or a formula in From and To.

`players()` and `teams()` give how many players and sides the game has, in any formula; a choice of a Choice variable may count as a formula such as `100 / players()` instead of a fixed number.

The sample game **Old Maid with offers** (Import page, v0.46) is the Library's new Old Maid: an offer spot for each seat, a Seats table and a way to play for 4 players.

### Formulas: Dots and Lists

A formula reads like a sentence, one step at a time, and **what comes before the dot says whose it is**.

**Every word in one list: Formula words.** The builder's **Σ** button (at the top, or "Formula words" in the ⋮ menu
on a phone) opens every word formulas know (`game`, `me`, `moved`, `top`, `count`, `max(...)`...) with what it is,
where it can be written and an example; search it (the place too: typing `anywhere` finds the words that work everywhere), show one kind, or show one place (**Anywhere**, **In a rule**, **In a button**, **In a move permission**...). While you type, the foot of the list says
"More about ..." for the word you are on, and with the caret on such a word in a formula, "About ..." above the
field opens its row.

**How to write a name**

| You want | Write |
|---|---|
| a game variable | `game.Round` |
| your own (the player acting or looking) | `me.Score` |
| one player's or side's | `North.Score`, `game.Turn.Score` |
| every player's | `game.players.Score` (e.g. `max(game.players.Score)`) |
| the card being asked about | `this.Rank` |
| the top card of a cell | `cell(17).top.Points` |
| a picked card | `game.Played.first.Rank` |
| a table's column, in a part for each row | `row.Hand` (`row.next.Hand`: the next row) |
| a table's row by its place | `tables.Seats.at(0).Hand` (counted from 0) |
| every row's | `tables.Seats.Hand` |
| a value in a message | `{me.Score}` |

A plain word is a value: a choice, a player, a side, `yes` or `no` (`game.Phase = Bidding`).

**Names.** A name is one word of letters, digits and `_` (a space typed in a name field becomes `_`: `Lead_Suit`). It can't be one of the words formulas use: `game`, `me`, `this`, `row`, `tables`, `owner`, `here`, `moved`, `changed`, `and`, `or`, `not`, `true`, `false`, `yes`, `no`, `top`. A player's, side's or card's variable, or a column, can't be a list word either (`count`, `first`, `last`...). **Shown as** (optional, on the Variables and Deck pages) is what players see; empty, it is the name with `_` shown as spaces.

**Typing a formula.** As you type, a list under the field offers what fits: after `game.` the game's variables, after `me.` a player's, after `this.` a card's, each with a note. **Tab** or **Enter** takes the one you are on, the arrows move, **Esc** closes the list, and the rest of the first one shows in grey. When nothing can follow a dot, the list says why: `cards(lane.Facing).` is a number (how many cards), and a number has nothing after a dot; for the cards themselves write `lane.Facing.cards`.

Games written with `[ ]` before v0.50 are refused: Checks shows one error that says how to write names now.

- **What comes after a dot**: a cell has `.cards`, `.top` and `.count` (how many cards lie there: `me.Hand.count`); a card has `.rank`, `.suit`, `.color`, `.name` and your card variables (`.Points`); a player has its variables (`me.Score`), its table columns (`me.Hand`) and who sits after and before it, going round: `me.next` (with two players, the other one: `me.next.Score`), `me.previous`, `me.next(2)`. `cell(12).top.suit` is the suit of the top card of cell 12, `me.Hand.count` (or `me.Hand.cards.count`) how many cards are in your hand.
- **Lists**: every list (cards, players, cells) has the same words: `count`, `first`, `last`, `at(2)` (`at(0)` is the first, `at(-1)` the last), `has`, `sum`, `max`, `min`, `sort`, `reverse`, `take`, `skip`, `distinct`, `plus`, `without`, `random`. A list holds one kind of thing.
- **Asking about each item**: give the item a name and say what to ask, e.g. `me.Hand.cards.count(c => c.suit = Hearts)` (how many hearts), `.where(c => c.rank > 10)`, `.find(c => c.rank = 14)` (the one, or nothing), `.any(...)`, `.all(...)`, `.map(c => c.rank)`, `.sort(c => c.rank)`. To ask for items by their values, name them: `game.players.where(Score = 0)`, `tables.Lanes.find(Player = me, Lane = 2)`.
- **From a cell to other cells** (chess, checkers, a snake): the board itself knows which cells lie beside each other, so no table of squares is needed.
  - One cell: `here.up`, `here.up(3)` (three up), and `here.go(game.Direction)`, where the direction comes from a choice. Directions: `up`, `down`, `left`, `right`, `up_left`, `up_right`, `down_left`, `down_right`.
  - Every cell on the way, the nearest first: `here.path(up)`, `here.path(up, left)`, and several directions in one word: `straight` (4), `diagonal` (4), `around` (all 8).
  - How far, written last between the brackets: a number (`here.path(straight, 2)`), `until c => c.count > 0` (up to the first taken cell, that one too), `while c => c.count = 0` (only the free ones) or `edge`. Left out, `up` and `go` take one step and `path` goes to the edge of the board.
  - Past the edge there is no cell: `here.up.exists` is no. A cell knows its own `row` and `column`, counted from 1.
  - Where a rook may go: `here.path(straight, until c => c.count > 0)`. Four in a row through a cell: `here.path(left, right, while c => c.top.suit = this.suit).count >= 3`.
- **Chance**: `random(1, 6)` is a whole number from 1 to 6 (a die), `.random` one of a list: `game.players.random`, `tables.Spots.where(s => s.Cell.count = 0).random.Cell` (a free cell). `.random(3)` gives three different ones. You need no hidden, shuffled pile of cards for this; a real deck you still shuffle.
    - Write it in a **step's boxes**, a variable's **starting value** or a **timer's time**. There it is worked out once: each time the step runs something new comes, and in a **For each row** once for every row.
    - In a **condition** (a rule's When and If, Available when, a move permission, Which Cards, what a card shows, what counts for bots) it can't be: those are looked at again and again, and the answer would change each time. Let a step keep it, **Set Variable** `Roll` to `random(1, 6)`, and ask for `game.Roll`. The list as you type offers it only where it works, and the box tells you why where it doesn't.
    - Two boxes are two throws. To move by a throw and also show it, keep it in a variable first.
    - From an empty list nothing can be chosen: the step does nothing and the host is told why.
    - After **Undo** the same chance comes again (a shuffle's order too), so nobody can undo a move until the throw is better. Bots don't know what will come: they think with throws of their own.
- **`this`** is the card a condition is about: the card being moved in a permission's Only when (`this.suit = game.Lead_Suit`, follow suit), each card in Move Cards' Which Cards and in Sort Cards' Sort By.

### Your Own Functions

`Functions` in the builder menu. Not in the menu? Switch on `Functions` in `More features`.

A function is a question you ask in several places, written once and asked by its name in any formula, like `max()`: `isSet(me.Hand.cards)`. Each function has:

- **Name** (one word) and what it answers, in plain words;
- **Inputs**: what it is asked about, each with a name and a type (Number, Yes / No, Text, Player, Team, Cell, Card, a choice, or a list of any of them);
- **Parts worked out first** (optional): `plain = cards.where(c => c.rank <> Joker)`, read by the parts below it and the answer;
- **Answer**: a formula. You never pick what a function answers: the page writes it at the end of each formula (`→ Yes / No`) as you type, and marks a formula that can't work with **fix** and what is wrong under it.

A function changes nothing in the game. It may ask other functions and itself (with `if` to stop), and it reads its inputs and the game's variables, not `me`, `here` or `this`: hand those in (`isPlus(this)`). The Checks page tries every function on a few sample values and says if one fails or never stops. **isSet** and **points** under the list are examples to start from.

The sample game **Rummy 51 with its own functions** (Import page, v0.47) is the Library's Rummy 51 written with six functions: a tenth of its old size.

### Where a Name Is Used: Go There, Rename, Duplicate

Every named thing of the game (a variable and its choices, a function, a table and its columns, a player or side, a player action) shows where it is used.

- **Used in N**: the chip next to its name opens the list of places in plain words (`Rule 2 (Deal): Set Variable: value`). Click a line to go there.
- **Go to**: going to a place opens its page, unfolds its rule, scrolls to it and lights it up for a moment.
- **From a formula to a name**: names of the game are coloured in formulas by whose they are (also after a dot, like `this.Side`; your choices are grey), and the pointer turns into a hand over them. Put the caret on one and press **Go to <name>** under the field, or **Ctrl+click** or **middle click** it to go at once. A name picked from a list (a rule's variable, a choice, a player, "For each row of", "Visible to") has a small ↗ button, and Ctrl+click or a middle click on the box works too.
- **Back**: every jump is a step in the browser's history. The browser's Back, Alt+Left, the mouse's back button or a phone's back gesture return to where you were, without reloading the builder.
- **Removing** something that is used asks first and lists the places that use it.
- **Renaming** a variable, choice, function, table, column, player or side renames it in every formula and every variant. A word that may mean something else too (a choice `None` that is also a card Color) is renamed and listed as "to look at".
- **Duplicate** (Variables and Functions): the copy (`Bid 2`) is used nowhere yet.
- **One name, one thing**: a variable (of the game, a player, a side or the cards), a table, a column and a function never share a name, ignoring case, so a formula always means one thing. A name already taken is refused where you type it, saying what has it ("The player variable Score already has this name"), and Checks finds it in imported or AI-made games. Two tables may each have a column of one name (`tables.Seats.Team`, `tables.Sides.Team` say which), and choices may repeat across choice variables (within one variable each choice has its own name: the Variables page refuses a second `P1_Place`, ignoring case). A column may also have the name of a card's variable, because each is written so it says whose it is: `this.Side` for the card's, `me.Side` or `row.Side` for the column's. A game variable is written `game.Phase` and nothing else, so no column may take its name.

The sample game **Spades: where is each name used?** (Import page, v0.48) has names used in many places to try this on.

### Make a Missing Name Where You Type It

Write a formula with a name the game doesn't have yet (`me.Bonus > 2`): the name gets a dotted line and a short bar above the box says **Bonus is not in this game**, with what you can do:

- **Did you mean ...?** when a name of the game is close (`Biding` → `Bidding`): it fixes the word.
- **Create...** makes it right there in a small form, filled in from how you wrote it (`me.Bonus > 2` is a number each player has, starting at 0). Change what you like and press Create. A value in a table's row (`Create column of Seats...`) is offered too when it fits.
- **On its page** opens the page that makes it (Variables, Tables, Functions, Player actions) with it already added, and a **Back to Rule 6** button that brings you back to the same place in the box.
- **Create automatically** appears when the guess is sure: it makes the thing at once and marks it **made for you**. Checks lists each thing made for you until you look at it: **It's right** (or **Approve all**) on the Checks page, or change it on its page.
- **Undo** takes back what the bar just made or changed, while you are still in the box. × or Esc hides the bar for that name.
- Lists that pick a variable, a table or a player action end with **+ New ...**, which opens the same form and picks what you made.

Players and sides are never made this way (they need a seat and cards): the bar offers the Players page instead. A thing made while a variant is open is added to the whole game. On a phone the form opens from the bottom (upright) or from the side.

The sample game **Spades: make a missing name where you type it** (Import page, v0.49) starts with two things made for you and has a rule to type in.

### The Game Map: Where Each Name Leads

A formula walks from one thing of your game to the next with dots: `me.Hand.top.Rank` goes from a player to a cell, to a card, to its rank. The **Game map** page (after Checks) draws every thing of your game and how to get from one to another, always exactly the game you are making:

- **On top**, a small drawing: The game, Player, Side (when the game has sides), Cell and Card, with the rows of your tables below in a TABLES group. Each arrow is named with what you type after the dot (`Hand`, `top`; "+2" when there are more, all of them when you point at it). A dashed arrow is a way back (`card.cell`); ◆ marks a value read through a table keyed by players (Seats keyed by Player gives `me.Hand`). Click a box to jump to its part. On a phone held upright the drawing is a row of buttons instead.
- **Below**, one part per thing: **Reached from** (how a formula gets there, one line per starting point: "Start with: `owner`, `me`", "From the game: `.Turn`", "From a player: `.next`, `.previous`"), **Leads on** (each word and the thing it leads to: click it to jump there) and **Values** (where a formula ends: a number, yes/no, a choice). A word you made (a variable, a column, a table) is a **Go to** button that opens where it is made.

The Formula words window links to the Game map too.

**The Map beside the rules.** The side panel beside the rules shows one thing at a time: **Map**, **Board** or one of your tables, picked with the chips at its top. Click in a formula box and the panel shows what the box is about: a box of cells holding cell numbers (`11, 12`) or nothing yet shows the **Board** with those cells lit; a formula that reads a table (`row.Hand`, `lane.Facing`, `tables.Lanes...`) shows **that table** with the column lit; any other formula, and the caret just after a dot, shows the **Map** for that box: the words it can start with (`row`, `me`, `game`, `moved`...), then, as you pick, where each one leads, step by step (**Start › me › Hand › top**). Click a step on that bar to go back to it. A word with brackets (`find`, `where`) asks what goes inside them first. Picking a value ends the formula; **Put in the box** writes it where the caret was in the box, in place of what you were writing there (undo, colours and checks work as when you type it). When the box already holds a path at the caret (`row.Lane.`), the Map starts from there.

Pick a chip yourself and the panel keeps that view while you write ("You picked Board: it stays while you write"); **Follow the box again** gives the box back the choice. **Side panel** at the top of the Rules page hides or shows the panel. The same panel stands beside the lines of Move permissions: the cells of the line the mouse is on, or that you write in, light up on its Board. On a small window it folds into a tab in the corner; on a phone held upright it opens as a sheet from the bottom (it folds away once a formula is put in), and on its side it takes the right half of the screen.

### Checking Your Game

Click the check pill in the top bar (`All good`, or how many errors and warnings) to check the game against the engine's rules (no AI involved). The Checks page groups what it finds by where it is: each rule, each player action, each table, Variables, Board, Move permissions, Players & teams, the whole game. Groups with errors come first, each group says how many errors, warnings and tips it holds, and a click on its title folds it (a group of tips only starts folded). The same message twice in one group is said once with ×2. **Go to** opens the place. It lists:

- **Errors**: things that won't work (a cell outside the board, a player that doesn't exist, a formula with an unknown variable, more than 20 player actions):
    - an action that starts with a click or double click but asks for no cards, or whose first pick is a cell
    - a pick without a Cards or Cell variable, or two picks of one action with the same variable
    - a pick whose cells are outside the board, whose At least / At most can't be met, or whose formulas are wrong
    - a Cards variable given where a cell is needed (the check suggests `from(game.Played)`)
    - Set Variable changing a pick of the very action that starts the rule
    - a Cards or Cell variable that is not one for the whole game
    - a button's Shown when / Available when reading a pick (it is always empty there)
    - a key a game can't have (`F`, `Esc`, `Shift`...), or one that taps a cell outside the board
- **Warnings**: things that are probably wrong:
    - a player with no cell only they can see, a hand hidden from its own owner, a board that isn't symmetric
    - a button with no rule, or a button that resets or decides the game but anyone can press at any time
    - a game without move permissions
    - a win check that does nothing
    - Game Start or a button inside an inner rule
    - an action missing what it needs (e.g. Move Cards with no target cell), or several cells in a one-cell setting
    - card variable mistakes
    - Ready when or Always ask to confirm on an action that asks for no cards
    - a key that never does its action, because an action before it has the same key and can always be done, or because it taps cells the action never takes from
    - a rule that reads a pick but isn't started by that pick's action (the pick is empty there; fine if a rule also stores into that variable)
    - an action that starts with a click on cards the same player may also move by hand: one click then means two things and the player gets a small menu each time; deny taking from those cells in Move Permissions unless both are wanted
    - a rule for each row of a table whose "when" never uses `row` (a Condition, a Variable trigger or a count of cards): when it comes true it is true for every row at once, so every row's steps run. Set the Variable trigger's For players to `row.Player`, or name the row in the condition. A start of the game or a card moved is left alone: there every row reacting together is the meaning
    - rule order mistakes: Game Start setting a variable to the value it already has while a rule waits for a condition on it to *become* true (it never does), two inner rules that check the same value as either/or without **Otherwise** (the first one's steps can change the value before the second is checked), several cards dealt into a cell a player plays from, a Player variable set to something that isn't a player
- **Tips**: nothing is wrong, but it could be better, or written in a tidier way (values that only repeat a default). They don't count in the pill at the top:
    - `Nothing shuffles the deck, so every game starts with the same cards`: the button on the page `Deck` makes the rule for you (see The cards)
    - an action whose last pick takes any number of cards and has no Ready when: the player ends it with the confirm button
    - cells that nothing uses and that are not marked `Not used`: players see an empty square there
    - cells the game uses that don't say who sees their cards (everyone does; set it so it is a choice)
    - a table with one row per player and no key: `me.Opponent` can't find the player's row; make the Player column the key

### How to Play: the Rules in Your Words

Click `How to play` at the bottom of the builder menu to write, for the players, what the game is (one or two sentences) and how it is played. The page shows beside it what they will read. A short line ending with `:` is a heading, `- ` starts a list and `**two stars**` make words bold.

Players open it with the book button on the table, and in the lobby before the game starts. A game the AI makes comes with both texts; change them as you like. It is the text players read and nothing more: a rule written only here does nothing in the game.

### Look & sound

Click `Look & sound` at the bottom of the builder menu to choose how the game looks and sounds when it is played. Everyone at the table gets it, also your own pictures, sounds and music. A player who picked a look for themselves keeps it (see "Your Own Look" under During Gameplay), and one who turned the sound off hears nothing.

**Table and cards**

- **Theme**: `Felt Lounge`, `Arcade Night` or `Paper`.
- **Table**: `Green felt`, `Blue felt`, `Walnut` or `Midnight stage`, **`Any color`**, or **`Your picture`** (a photo, a drawing; large ones are made smaller for you). What is written on the table changes its own color so it stays readable. With a picture, `How dark` sets how much it is darkened under the cards; `Choose for me` lets the app decide.
- **Card back**: `Burgundy`, `Felt gold`, `Sunburst`, `Slash` or `Minimal`.
- **Card face**: `Classic`, `Big index` or `Four-colour`.
- **Big card** (under `More`): `Show a card big when the mouse rests on it` (on a phone: when a finger holds it) is on. Switch it off in a board game with pieces or pictures and in a game of speed, where the big card only hides the board; leave it on when the cards have words or values to read. It is then off for everyone at the table.

**Preview**: a small piece of the game as the others see it: the table with its cards, and around it the bar, a player and a button in the colours and letters of the theme you picked. The page around it keeps your own look. `Theme's choice` leaves a row to the default. `Paper` is the light theme; `Felt Lounge` is the default.

**Animations & sounds**

Not on the page? Switch on `Effects and own sounds` in `More features`. Without it, cards still fly and sound in the app's way.

What the cards of your game do, each with its animation and its sound. The play button of a line shows both together on the small table, as they are in the game, and says how long the game waits for it.

- **Speed**: `Slow`, `Normal` or `Fast`, for everything the cards do.
- **What cards do**: a card moves, cards are dealt, two cards swap, cards are shuffled, a card turns over, cards are put in order, a number on a card changes. As long as a line says `The app's way`, it is as it always was. A box you changed is lit.
    - **Animation** `None`: it is simply done, and nothing waits for it. The next step and your next tap follow at once: good for a snake that runs, or a board of many cells. `Fast`: the same in half the time.
    - A card that moves can also `Glow` (it is there at once and lights up for a moment, so one sees which card it was), `Glide`, `Slams down`, or `Fades out and in`. `Glide` is for a game that goes on by itself, step after step (a snake, something that falls): the card slides on at an even speed for as long as the timer runs that moves it, without a stop between two steps. For the rules it is at its new place at once, so nothing waits for it, and a tap on it or on its new place counts. A tap also counts when the timer moves the card a step further in that very moment, as long as the player action takes cards from its new place too. A card that no timer moves glides for 0.3 seconds. Cards that are dealt can come `All at once`: a whole chessboard lies there in half a second. A number that changes can count while the next card already moves (`Counts, no waiting`).
    - **Sound**: keep the app's, pick another, add one of your own, or `No sound`. The app has no sound for cards that are put in order and for a number that changes; you can give them one. A card that moves has two: when it `Sets off` and when it `Lands`. A sound for `Cards are dealt` is heard once for the whole deal.
    - **4 more**: a pile that moves, a card that slams down, burns or shatters. Only their sound is chosen here.
    - `Back to the app's way`, `Set all to None` and `Set all to No sound` change all lines at once (`Undo` brings them back).
- **A step of its own**: a step of a rule can be shown and heard in another way than the game (see "How Cards Move: Looks"), and it wins over what you choose here. The line says so: `1 step has its own`. Click it to go there.
- **Sounds without an animation**: your turn, a button is pressed, a move that isn't allowed, a message shows, the game ends.
- The app's sounds are in groups: some for any moment (`Coin`, `Bell`, …), several of `Fire`, `Glass`, `Slam` and `Swap`, and those it plays by itself. A sound for a fire is heard as long as the cards burn, once for all of them, and dies away as they are done; one for a swap begins as the cards set off.
- **Your sounds**: the files you added (MP3, M4A, WAV and more; 15 seconds and 1 MB at most), each with its name, its volume and where it is used. Use them above, in a `Play Sound` step, or with a message, an effect or cards that move. Silence at the start of a file is skipped and quiet files are made about as loud as the app's.
- **On time with a card…** (under a sound's name): every sound has its moment, the knock, the crash or the splash, and it may come late in the file. The app finds it by itself, so a card that lands is heard as it lands. If it sounds early or late, open this: the sound is drawn as a picture with a line, `the moment is here`, and a card beside it lands (or sets off) again and again. Drag the line to another place, or move it a little with the arrows; `Find it` puts it back where the app hears it. It counts for what cards do; in a `Play Sound` step or with a message a sound plays from its start. Bluetooth headphones are always a little late: try it without them.
- **Named in a rule, no file yet**: a sound a rule asks for that isn't there, for example one the AI named. `Add the file` puts it there.

**Music**

Not on the page? Switch on `Effects and own sounds` in `More features`.

- `Your own tune` (MP3, M4A or WAV, 5 MB at most: about 5 minutes as an MP3), `The app's tune`, or `No music`. The tune starts again when it ends. The lobby asks each player whether to play it: it never starts by itself. Who comes to a running game sees a small `Play the music` button for a few seconds, where no card lies.
- Only add music you may share.

Your files are kept in this browser with the game and travel in a downloaded game file. While a room is open the server holds them for the others, and forgets them when the room closes. A game holds 40 files and 12 MB at most.

### Timers

Click `Timers` in the builder menu (under "Make the rules") to give your game a clock: a time for each turn, a chess clock, a time limit for a question. A timer is only a clock on the table; your rules start it, and your rules say what happens when its time is over. Not in the menu? Switch on `Timers` in `More features`.

- **Four to start from**: a clock for each turn, a chess clock, a sand timer, the step of a game that goes on by itself. Add one and change it, or start with `New timer`.
- **Name**: one word for your rules and formulas, such as `Bid_Time`.
- **How long**: seconds, a number or a formula (`game.Round * 10`). 0 means no limit: the clock doesn't start. With `The host can choose another time` the host finds it among the options in the lobby, with `No limit` too. So a clock with 0 seconds is one the host can switch on. When every `Start Timer` step says its own seconds, this time isn't used: then all the host can choose is `No limit`, and nothing for a clock with 0 seconds. 0.2 seconds is the shortest time: with less, taps come a step late and most phones can't draw each step any more.
- **Whose**: `One for the game`, or `Each player has one`: every player's runs, stands still and ends by itself, as on a chess clock.
- **Where**: in the turn bar ("Your move"), big in the middle of the table, on a cell you pick, at its player's name, or not shown (a surprise). One that isn't shown makes no sound either, unless you pick one for its last seconds; as the time limit of a question it is seen and heard there. A timer nobody sees or hears ends exactly on time. One that players know of waits 0.75 seconds more, so a tap in the last moment still counts.
- **Looks like**: a ring, an hourglass, a bar and more. The picture at the left plays it for you beside a card, both to scale: the long part quickly, the last seconds as they are. In the turn bar and at a player's name there is less room, so it can't get as big there.
- **Colors** and **Size**: ready sets of colors or your own (for a full, a half full and an empty clock), and how big it is.
- **Its last** seconds stand out, 5 of them unless you say otherwise (0: they are like the others): with a color of their own, a beat (`It beats`) and a sound (`Tick`) that only the player it runs for hears.
- **Shown as** (optional): what players read, if not its name.

**A game that goes on by itself** (a snake that creeps, something that falls): make a timer of 0.3 seconds, start it once, and add a rule that runs when it ends: it does one step of the game and starts the timer again. The pace stays even by itself. A timer of less than a second is only the beat of the game: it is shown nowhere, makes no sound, and the host can't change it (make an option for the speed and write a formula in `How long`). For a slower beat, a second or more, choose `not shown`, so it too ends exactly on time. While cards move, or a value drawn on them changes, it waits, so a step that does this takes that much longer. For an even pace there too, open Look & sound, `Animations & sounds`: choose `Glide` (the cards slide on evenly from step to step), `None` or `Glow` for `A card moves`, and `None` or `Counts, no waiting` for `A number on a card changes`. Nothing waits for those. Bots play beside it, each after its own delay.

**In the rules**: `Start Timer` starts it for a player, and starting one that runs starts it again, so "the clock goes to the next player" is one step. `Change Timer` pauses it, lets it go on, adds time or stops it. What happens at its end is a rule that runs when `<its name> ends`; in it, `me` is the player the timer ran for. Do there what lets the game go on: draw a card, pass the turn on.

**Before its end**: a rule can also run when a timer has so much time left. Choose `<its name> has so much time left` in what the rule runs when; it starts with 10 seconds, and you can change the number or count in percent of its time (50 is half). For a warning, give the rule the steps `Play Sound` (tick) and `Show Message`. You need no second timer for it: when the timer is paused or gets more time, the moment moves with it. The Timers page lists the moments of each timer, and says when one can never come.

- **Time stands still** while cards move, while the game is paused, and while it waits for a player who left. After the end of the game the clocks stop.
- **In formulas**: `game.Turn_Clock.left` is the seconds left, `game.Turn_Clock.running` whether it runs, `me.Time_Bank.left` the time of the player's own. Don't wait for `left = 0` or `left < 10` in a condition: rules aren't looked at because time passes. Use `<its name> ends` or `<its name> has so much time left`.
- **Test games** don't wait: when nobody can do anything, the next timer goes on at once to its next moment or its end. `Now and then somebody is too slow` on the Test page (on from the start) lets a time run out by chance, so the rule for it is tested too. A timer of less than a second goes on between two moves, about as often as in a real game.

### Player Actions (Buttons and Card Clicks)

A player action is something a player does during the game: a button they press, or a click on a card or a cell. A plain button is the simplest player action and works as buttons always have. The sample game **Card actions: what clicking cards can do** (Import page, v0.38) shows what the rest can do.

1. **Open Player actions**: Click `Player actions` in the builder menu (under "Make the rules").
2. **Add an action**: Click `Add an action`.
3. **Configure the action**:

- **Name**: what the action is called. On a button, it is the word on the button.
- **Starts with**: what the player does to start it.
    - **A button**: a button with the action's name stands under the table and the player presses it.
    - **A click on a card or cell**: there is no button. The player clicks a card, or a cell: on its empty part, when it is empty, or on a card in it that starts nothing itself. What was clicked is the action's first pick, so it needs one (see **Ask for cards**).
    - **A double click on a card**: the same with two quick clicks, for when one click already does something else.
    - **Example**: `Draw` and `Pass` are buttons. "Click a card of your hand to play it" is `A click on a card or cell`, with a pick from the cell of your hand.
- **Description**: a few words for yourself and for who plays: what the action does.
- **Visible to**: which players have this action. Only they see its button, and only they can do it; for the others it isn't there. Pick one player or several. A new action belongs to the first player alone, so pick the others too when everybody may do it. Nobody picked: nobody can do it.
    - **Example**: `Deal` is only for the Dealer: pick `Dealer`. `Draw` is for everybody: pick all players.
    - The `ƒ` in the box writes a formula instead: with `game.Turn` it belongs to whoever's turn it is.
    - It says who has the action, not when it can be used. For that see **Shown** and **Usable**.
- **Bots press it**: how eagerly a bot uses this action. It changes nothing for people, only for bots and Simulate.
    - **Any time**: a bot does it like anything else it could do.
    - **Only when stuck**: a bot does it only when it has no card to move and no other button.
    - **Example**: players may press `Draw` at any moment but rarely do. Easy bots choose by chance, so they would draw all game long and the game would hardly ever end. With `Only when stuck` they play a card when they can and draw when they can't.
- **Shown** (`Shown: always`, optional): a condition. The button is only on the screen while it is true, else it is gone. Empty: always there.
    - **Example**: the bid buttons belong to one part of the game: `game.Phase = Bidding`. When the bidding is over they disappear.
- **Usable** (`Usable: always`, optional; rules and checks call it "available when"): a condition. The action can only be done while it is true. Empty: at any time. `me` is the player who wants to do it.
    - **Example**: with `game.Turn = me` a player can press it only in their own turn. With `game.Turn = me and me.Coins >= 3`, only in their turn and with 3 coins or more.
    - **Otherwise** says how the button looks meanwhile: `Greyed out` (still there, but it can't be pressed: players know it exists) or `Hidden` (gone until it can be used, like "Play again").
    - **Shown or Usable?** Usable is the rule of the game: the server itself refuses the action while it is false. Shown only tidies the screen. Most actions need only Usable.
- **Ask for cards**: adds a **pick**, something the player chooses before the action's rules run. An action can have several picks, in order (`Another pick`). Each pick fills a variable, and rules read the pick by that variable's name. A button can ask for cards too: pressing it starts the picking. Each pick has:
    - **Name**: the variable the pick fills. Choose a Cards variable (the player picks cards) or a Cell variable (the player picks a cell), or choose `New cards pick…` / `New cell pick…` and type a name: that creates the variable, and it then shows on the `Variables` page. The variable's type says what is picked. Two picks of one action need different variables; different actions may share them (both players' Capture fill the same Played and Taken).
    - **From cells**: the cells to pick from. Type numbers or use the board button. Empty means any cell.
    - **Which**: a condition checked for each card (or cell). `this` is the card being clicked, e.g. `this.Suit = game.Played.first.Suit`; for a cell pick `here` is the cell and `this` the card on top of it. Empty means any.
    - **At least / At most** (cards only): how many cards. At most `0` means any number.
    - **Prompt**: what the player reads while this pick is open. Parts in `{ }` are formulas, e.g. `Pick cards that add up to {game.Played.first.Rank}`.
    - **When a card can't be picked, say** (shown once Which is filled in, optional): the words a player reads over a card that doesn't fit; the card shakes too.
    - **Show what can be picked**: the cards that fit glow. Switch it off when finding the right cards is part of the game.
    - **Move up**, **Move down** and **Remove** change the order or drop the pick.
- **Ready when**: a formula over the picks, e.g. `game.Taken.sum(c => c.Rank) = game.Played.first.Rank`. The action can only be done while it is true. Empty means ready as soon as every pick has its minimum.
- **Always ask to confirm**: on, the player always presses the confirm button (named after the action).
- **Add a key**: a key that does the action on a computer. Press the button, then the key you want: `Space`, `Enter`, an arrow, a letter or a digit (on a phone you choose it from a list). Not there? Switch on `Keys` in `More features`. `F` and `Esc` are the play screen's own. A key does exactly what the player could do by hand at that moment, nothing more, and only while the action can be done.
    - On a button, the key presses it. When the button asked for cards, the key presses its confirm button too.
    - On an action that starts with a click or double click, the key taps the first card the action takes. **taps** says in which cells it looks, in that order: type numbers or a formula (`me.Hand`), or use the board button. So one action can have four arrows, each with its own cell, or four keys for four lanes.
    - Two actions may have the same key: a press does the first one on the page that can be done at that moment. The box names the other action. In In Sync, `Space` can press **Ready** first and play your cards after.
    - Players see the key on the button, or in the first cell it taps. Turn **Show the key on the table** off when the table already says it (arrow cards, letters you wrote yourself). A phone never shows keys, so everything must also work by tapping.
    - An action for each row of a table can take its key from the row: press the `fx` button beside the key and write `{row.Key}`.

How an action finishes:

- It is done by itself when its last pick is full (and every pick has its minimum), or when **Ready when** is filled in and holds.
- Otherwise a confirm button (named after the action) shows as soon as every pick has its minimum, and the player presses it.
- So an action whose last pick takes any number of cards (At most `0`) and has no Ready when never ends by itself: the player confirms.

While the player is picking, and while the action's rules run (and the rules those set off), the pick's variable reads as the pick. When the action is over it is empty again: nothing is kept. To keep cards for later, use **Set Variable** in a rule.

An action with none of the new settings is a plain button.

4. **Managing actions**:

- **Duplicate**: Click the copy icon next to any action to create a duplicate with the same settings.
- **Delete**: Click the delete icon to remove an action.

5. **Limit**: You can add up to 20 actions.
6. **Apply**: Click `Apply` to put the changes into the game.

The rules of an action run once, when it is done. Picking is private: nothing happens in the game, and other players see nothing, until then.

**Example: Capture.** In a game where a card from your hand takes table cards that add up to it:

- Add an action named `Capture` that **Starts with** `A click on a card`.
- Pick **Played**: one card from your hand (From cells: your hand, At least 1, At most 1).
- Pick **Taken**: any number of table cards (From cells: the table cells, At most `0`), Which `this.Rank <= game.Played.first.Rank - game.Taken.sum(c => c.Rank)` (a card only fits while the cards taken so far leave room for it), Prompt `Pick cards that add up to {game.Played.first.Rank}`.
- **Ready when**: `game.Taken.sum(c => c.Rank) = game.Played.first.Rank`.
- In Rules, add a rule with the trigger "Capture is done" and the action Move Cards from `game.Played, game.Taken` to your pile.

### Using Player Actions in Rules

- Each action you create appears as a trigger option in your rules. A plain button shows its name followed by "(Manual)". An action that asks for cards or starts with a click shows "(Player action)" instead.
- In the rule it reads "... is pressed" for a plain button and "... is done" for an action that asks for cards or starts with a click.
- You can select these actions when setting up your game rules, allowing assigned players to start specific rules by pressing buttons or clicking cards during gameplay.
- In the action's rules (and in its Which, Prompt and Ready when), a pick is read by its variable, written like any variable: `cards(game.Taken)`, `game.Played.first.Rank`, `from(game.Played)`. See "Formulas" and "Move Cards" below.
- A pick is empty in an action's Shown and Usable, and in rules that this action doesn't start.

### Variants of a Game

A variant is another way to play the same game: for 3 or 4 players, with teams, with a house rule. The bar at the top of the builder shows which one you are editing: `The game` or one of its variants. No such bar? Switch on `Variants` in `More features`.

- **+ Variant** adds one: name it ("3 players") and click `Add`. It starts as a copy of what is on screen and opens at once.
- **Edit it like any game**: add a player, make the board bigger (moving cells and adding rows keep the rules right), change a rule, take a button out. Only what differs from the game is saved, so a variant stays small.
- **The game still leads**: change a rule in `The game` and every variant gets the change, unless the variant changed that same rule itself. Then the variant keeps its own version and the Checks page tells you to look at it ("The game's rule ... was changed after a variant changed it too").
- **`This variant`** opens its names (what the choice is called, e.g. "Players"; what the game itself is called among them, e.g. "2 players"; the variant's name and a few words about it) and:
  - `What differs`: what the variant changes, part by part, each with `Back to the game's` to drop that part's changes.
  - `Back to the game's`: drops everything the variant changes.
  - `Make independent`: the variant becomes a game of its own, with no tie to the game it came from. Use it when the two have grown too far apart.
  - `Delete variant`.
- **Checks, Test and Simulate** look at the game on screen; on `The game` the checks also read every variant and start their lines with `Variant "name":`.
- **Playing**: in the lobby the host picks the variant beside the seats, on a phone above them (see Starting the Game). `Save & play` from an open variant opens the lobby on that variant.

The sample game **In Sync** (Import page, v0.43) has variants for 3 and 4 players.

### Importing a Game

Click `Import / export` at the bottom of the builder menu. There you can:

- **Start from a sample**: each CGE version adds one that shows what's new.
- **Open a file**: click `Open a file` and pick a .json file.
- **Paste JSON**: paste a game setup in the `Game JSON` box.
  The JSON may use short forms (the AI uses them to keep big games small): a `grid` key can name several cells that share one entry (`"110-118"`, `"11,22,33"`), with no `id` and no empty lists, and `parameters` can be an object of parameter id to value (`{"12": "4", "9": "Spades"}`). It may also name one of the app's ready-made decks (`"deck": "cards-40"`) in place of its list of cards.

As you type, a summary shows what the JSON holds ("2 players · 10 rules · 52 cards"), and the `Import` button stays disabled until the JSON reads as a game. Importing replaces the game in the builder and opens Rules.

Tick **Remove values that only repeat a default** if you want parameters such as "Card Count 1" left out; it is off by default, so imports load exactly as written. The choice is remembered and also applies to games loaded from the AI chat.

**Export**: `Download game file` saves the game with its own pictures, sounds and music in it. `Copy game JSON` copies its text: the game's own table picture, sounds and music are not in it.

### Creating a Game with AI

Instead of building everything by hand, you can describe a game and let an AI build the setup for you.

1. **Open Ask AI**: Click `Ask AI` in the top bar. It opens as a panel beside the page and can stay open while you work.
2. **Describe Your Game**: Write the game's rules in your own words (players, dealing, turns, scoring, who sees which cards). You can also click one of the example prompts.
3. **Answer Questions**: The AI asks only what your rules leave open and what would change the game (a player has to draw and the draw pile is empty). The questions come in one box: click an answer or type your own, then `Send answers`. One answer of each is marked `Suggested`, and a question you skip gets it.
    - **Taken from your rules**: when your rules already answer something you may not have thought of, the AI doesn't ask: it says how it reads them, on the box's last page. `Change` gives another answer.
    - `Generate now` builds at once, without questions.
4. **Choose the Board**: before a new game is built, the AI shows its board. Nothing is built until you say so. `See it as` shows it from each player's seat.
    - `Build with this board` builds the game on exactly this board.
    - `Change it in the chat`: say what should be different, and a new board comes back.
    - `Edit it myself` opens it on the Board page. The card in the chat follows what you do there, `Build with my board` uses it, and you can still ask for a change in the chat: the rest stays as you made it.
    - Earlier boards stay in the chat, each with `Go back to this board`.
5. **Read the Result**: The AI replies with:
    - **What the game is and How to play**: the texts its players will read (see How to Play)
    - **The game brief**: the game in a few plain lines (players, cards, a turn, scoring, the end). It is how the AI keeps the game in mind: a later request carries your first description, the brief and the newest game, not the whole chat
    - **Cases I settled myself**: what it decided where your rules said nothing. Something wrong? Say it in the chat
    - **A Game Card**: a summary of the generated setup (players, rules, cards, buttons, grid size)
    - **Checks**: the same checks as the `Checks` page, and under them a line about bot games: the app plays 20 games with bots and says whether they reached the end. Click `Ask the AI to fix these` to send what was found back to the AI
6. **Load the Game**: Click `Load into game builder` on the game card. The players, grid, cell visibility, deck, buttons and rules are filled in, and you can edit everything by hand as usual.
7. **Refine**: Keep chatting to change the game ("make the deck 32 cards", "add a reset scores button"). The AI sends only what changes, and the rest of the game stays as it is.

- **A game that is open in the builder**: the chip under the message box says what the chat is about: `About:` the open game, or `About: a new game` (click it to switch). About the open game you can ask questions ("Explain how this game works") or ask for a change. The AI then writes only what changes: the card lists `What changed` in words, and `Load into game builder` keeps everything else as it is (pictures, look, tests, the game's variants). While a variant is open in the builder, the request is about that variant. A game made by hand is asked once for a few words on what it is and how it is played; they are kept in the game (`Send without` skips it).
- **Add a way to play**: click `Add a way to play` under the message box and describe it ("a version for 3 players", "a quick game with 5 cards each"). It is offered for a game that passes its checks and whose bot games reach the end. The answer comes as one card: the AI's plan, the steps (`Plan`, `Board`, `Changes`, `Checks`), then what the app counted itself (players, board, cards) and `What it changes in the game`. When the board has to grow or cells have to move, the AI only says what goes where: the app moves the cells and every rule, button, permission and test that names them follows. `Add to the game` saves it as a variant of the game in the builder (see Variants of a Game); the game itself and its other variants stay as they are.
- **Fixed by itself**: for a change or a way to play of a game from the builder, what the app finds wrong (a checker error, bot games that don't reach the end, one of the game's own tests failing) goes back to the AI by itself, at most twice. The card then shows a fifth step, `Fix 1 of 2`.
- **A step that failed** (no connection, the AI's limit): `Try again` repeats only that step; your answers and your board stay.
- **A reply that was cut off**: the app says why when it knows (the model's longest reply, a broken connection). `Ask again` sends the same request once more; `Build again from the brief` starts the game fresh from its brief.
- **Was this helpful?**: two small thumbs under a finished answer. With `Not helpful` you can say why (`Wrong`, `Didn't understand me`, `Couldn't find it`) and write a few words; `Send` sends them. Click a thumb again to take it back. It tells the people who run this app where the AI should get better; the AI itself doesn't read it. Thumbs are only there while the app saves the chats with the AI (see "What we keep" on the first page).
- **Ready-made decks**: when one of the app's decks (see Decks) is exactly the game's cards, the AI names it and the app fills in the cards and their pictures.

- **Choosing the AI**: Pick the AI provider from the `AI` list under the message box.
- **Use your own AI** (no key needed): pick `Use your own AI` in the `AI` list. CGE shows `Copy for my AI`: it copies the whole request (the CGE guide, the list of pieces and your description) to paste into any AI chat you already use (Claude, ChatGPT, Gemini…). If your chat refuses a long paste, `Download as file` and attach the file instead. Then copy the AI's whole reply, paste it into the box and click `Use this reply`. The checker's fix requests go the same way.
- **Your own API key**: click the settings icon next to the `AI` list to paste a Claude API or Gemini API key. The key is kept only in this browser and sent with each request; the server never stores or logs it. `Forget key` removes it.
- **Conversation**: The conversation stays while the app is open, even if you close the panel. Click `New chat` to start over.
- **If Loading Fails**: The app shows what is wrong; click `Ask the AI to fix it` to send the error back to the AI.
- **Copy JSON**: Use the copy icon on the game card to copy the generated setup and later paste it in `Import / export`.
- **Hand Moves First**: Generated games use card moves by hand where possible, and buttons only for bulk moves (dealing, collecting), checks and scores.
- **Explained Setups**: Generated games label their cells and give every rule a short description of what it is for.

---

## Creating Game Rules

### Overview

Rules in CGE consist of **Triggers**, **Actions**, and optional **Inner Rules**. You can create multiple rules to design complex game logic that works with any number of players. An open rule reads as sentences in coloured groups: **WHEN** (its triggers) and **DO** (one list, run top to bottom: its actions, its inner rules and its "for each row" blocks).

### Adding a Rule

- On the `Rules` page, click **New rule** to begin creating a new rule.
- **Name** (optional): type a name in the rule's title box.
- **Add steps** with the buttons under the rule: **+ When** (a trigger), **+ Do** (an action), **+ If (inner rule)**, **+ For each row** (a block) and **+ At the same time** (steps that play together). All but the first go at the end of the DO list; **+ add here** (the dashed line under a block or an inner rule) puts one right there, and **+ add inside the block** at the end of a block. A rule with no trigger never runs.

### Reading a Rule

Rules start folded to one summary line, e.g. "When “Battle” is pressed · 2 actions". Click the line to open the rule.

An open rule reads as sentences in coloured groups:

- **WHEN**: its triggers. Several triggers mean any one of them can start the rule.
- **DO**: one list, run top to bottom: its actions, its inner rules and its "for each row" blocks.
- **IF** (a green box in the DO list): an inner rule. When the list reaches it, its steps run only if its condition holds. **OTHERWISE** right after it holds the steps for when it doesn't.
- **FOR EACH ROW OF** (a purple box in the DO list): its steps run once for every row of a table. **AS** gives the row a name (empty: `row`), and **WHERE** a condition leaves rows out. A block of one action and no condition is shown short; its unfold button opens it in full.

Each step shows a sentence, such as "Move all cards from P2 Battle to P1 Won cards" or "Move 1 card from Draw deck to each of 36 cells: Seat 1 hand (9), …". Under it, the step's name (Move Cards, Card Moved) has a line of its own, and each of its values a line below it; `+ Option` beside the name adds an optional value.

- **A value or a formula**: a value chip has a `Σ` switch. Pick from the list (player lists include `me`, the player who acted), or switch to a formula such as `me.Score + 2`. Every box of players or sides has it too (For players, Visible to, a message's To, a move permission line's Players and Teams, a player action's Visible to), and so do a permission line's Cells: pick, or write `game.Turn`, `row.Player` or `me.Hand`; picked players become their names (`Player_1`). A step's cells (Move Cards, Card Moved's From and To Positions) are formula fields with a board button; a box of one cell (To Position, From Position) has one too, and a click on a cell there picks it and closes the board. Variable pickers list only the variables that step can use.
- **Picking cells**: the small board button in a box of cells opens your board. Click the cells you mean, click one again to leave it out, and close the window: their numbers stand in the box. A box for one cell closes the window at your first click.
- **The side panel beside the rules**: its **Board** shows every cell's number and name. Point at a position or at a formula and the cells it names light up (`23,2`, `cell(13).top.Rank`, `cards(8)`). Its chips also show your tables and the **Map** of where each name leads from the box you write in (see "The Game Map: Where Each Name Leads"). **Side panel** at the top of the page hides or shows it; on a small window it floats over the corner. It stands beside Move permissions too.
- **Your names stand out**: wherever a formula or a step is shown (Rules, Player actions, Move permissions, Test, the Deck's values), the names you made are coloured by whose they are: the game's variables, a player's (and a team's), what a card has (Rank, Suit, Color and your own card values) and a table's columns each have a colour of their own, in every theme. A path takes the colour of its last name (`game.Turn.Score` is a player's, `this.Side` a card's); dots, brackets and signs stay plain. Values (your choices, players, teams, `me`) are grey; the engine's own words (`cell`, `cards`, `max`, and after a dot `top`, `count`, `first`...) are violet, and your own functions teal. The same colour marks each kind where you make it: a dot beside each variable on the Variables page and each column on the Tables page, an edge on the Deck page's card values. Point at a name in a step to read what it is ("a player's variable"), and **Go to** under a formula field says it too. Lists that pick a variable say whose it is after its name, in the same colour: `Phase (game)`, `Balance (player)`, `Wins (side)`, `Health (card)`. So a word that stays plain is neither yours nor the engine's: most likely a typo (`and`, `or`, `not` and signs stay plain too). **Ctrl+click** (or a middle click) on an engine word opens Formula words at that word, as it goes to your own names; **Back** returns to the rule, with the field and the caret where they were.

### Managing Rules

Each rule can be managed using the buttons that appear when you hover over it:

- **Duplicate**: Click the copy icon to create an exact duplicate of the rule, including all its triggers, actions, and inner rules.
- **Delete**: Click the close/delete icon to remove the rule.
- **Reorder**: Click and drag the drag handle (≡) to reorder rules. Inside a rule, drag an action, an inner rule or a block up or down its list, or into another list (a block's, an inner rule's, another rule's). On a phone a block's or an inner rule's Duplicate and Remove are in its ⋯ menu.
- **Finish first**: the switch at the top of a rule. While the rule runs, other rules wait until all of its actions and inner rules are done, then check once what changed. Turn it on when another rule could react to this one half-way, e.g. a bid that resets a counter the end-of-bidding rule watches.

### Managing Triggers and Actions

Within each rule, triggers and actions can also be managed:

- **Add**: Use **+ When** or **+ Do** under the rule (or **+ Condition** / **+ Do** under an inner rule).
- **Choose values**: click the chips under a step's name. What a step can't do without stands there as soon as you pick it, empty and ready to fill in; `+ Option` adds an optional value. Some choices bring a value of their own: `Add time to` in Change Timer brings its Seconds.
- **Duplicate**: Hover over a trigger or action and click the copy icon to duplicate it with all its parameters.
- **Delete**: Hover over a trigger or action and click the close icon to remove it.
- **Reorder**: Drag and drop triggers and actions to reorder them within the rule or move them between different rules.

### Setting Up Triggers

- **Available Triggers**:
    - **Game Start**: Triggered when the game begins.
    - **Card Moved**: Triggered when a card is moved.
    - **A Seat Changes Hands**: Triggered during the game when a player leaves, comes back, or a bot plays on for them.
    - **Timer Ends**: Triggered when the time of one of your timers is over.
    - **Timer Has Time Left**: Triggered when one of your timers has so much time left (10 seconds, half of its time).
    - **Deck Card Count**: Triggered based on the number of cards in specific positions.
    - **Variable**: Triggered when a variable meets a comparison (=, <>, <, >).
    - **Condition**: Triggered when a formula is true, e.g. `max(game.players.Score) >= 21`.
    - **Player actions**: Any buttons and card actions you've added will appear here (e.g., "Draw Card (Manual)" for a button, "Capture (Player action)" for an action that asks for cards or starts with a click).

### Adding Actions

- **Available Actions**:
    - **Shuffle Deck**: Shuffle cards in specific positions.
    - **Move Cards**: Move cards from one position to another.
    - **Sort Cards**: Put the cards of one or more cells in order.
    - **Change Visibility**: Change who sees cards where they lie, without moving them (flip a card, peek at one).
    - **Swap Cards**: Two cards change places, wherever they lie.
    - **Set Variable**: Set a variable to a value or a formula.
    - **Add To Variable**: Add an amount to a number variable (e.g. points to a Score).
    - **Advance Variable**: Move to the next player, the next phase, or +1.
    - **Change List**: Reverse, rotate, shuffle or empty a player list or a Cards variable, or remove/add a player or a card.
    - **Ask**: Let a player (or everyone) choose a value or a card; the rules wait for the answer.
    - **Call a Vote**: Everybody answers yes or no, picks one of your own choices, or a player; a variable holds the result.
    - **Start Timer** and **Change Timer**: Let one of your timers run, pause it, give it more time or stop it.
    - **Show Message**, **Play Sound** and **Show Animation**: Tell or show players something while nothing on the table changes.
    - **Pause**: Hold the board still so players can see what just happened.
    - **End Game**: End the game with a win card for everyone (e.g. "Victory!" / "{game.Winner} wins"); buttons and moves stop. Its text can have several lines and `**bold**` words, as every message. **Who won?** says it to the game: players, a team, a draw or nobody. The win card shows it, Simulate counts it, and Medium and Hard bots play for it.

### Using Inner Rules

- **Add Inner Rules**: Click **+ If (inner rule)** under a rule, or **+ add here** where it should go. Turn on **Otherwise** at its top (offered when the item above it is an inner rule too). When an Otherwise inner rule ends up below something else (dragged, a step added above it, the inner rule above removed), the builder turns Otherwise off, because there it would do nothing; an inner rule left with no condition then gets an empty one to fill. Turn it back on once it sits below an inner rule.
- **Create Complex Logic**: Inner rules allow you to implement "AND" logic within a parent rule, combining multiple conditions.
- **One list, top to bottom**: a rule's DO is one list of steps, inner rules and "for each row" blocks, run in order. An inner rule is checked when the list reaches it: it sees what the steps above it did, not those below, and its steps run before the next item. So a step that counts a card goes above the inner rule that reads the count.
- **Otherwise**: an inner rule with Otherwise on runs only if the inner rule right above it did not ("if the total is under 17, draw; otherwise stand"). With no condition of its own it is the plain "otherwise". Use it whenever two inner rules are either/or: without it, the first one's steps may change the value and the second runs too.
- **For each row of [table] where [condition]**: a block in the list that runs its steps and inner rules once for each row of the table (where the condition holds), with `row` = that row. It has no trigger: it runs when the list reaches it.
- **Name the row (as)**: after the table, **as** gives the row a name of your own: in a block "For each row of Lanes **as lane**", write `lane.Player` for the lane's player, and `row` still means the row of the rule around it ("For each row of Seats"), so `lane.Player = row.Player` picks each seat's own lanes. A rule for each row can be named too ("as seat": `seat.Hand`). Naming (or renaming) the row renames every use of it inside (`row.Hand` becomes `lane.Hand`); clearing the name turns them back into `row`. Name the rows whenever one "for each" is inside another: without names, `row.X` there means the outer row's X when both tables have a column X, and the checks warn about it.
- **At the same time**: steps play one after another on the table. In an **At the same time** part (**+ At the same time**) they play together. A "for each row" block has the same switch in its head: on, all its rows play together, such as four players passing their cards at once. Only what you see changes: the rules still run from top to bottom. So a step in it can't take a card that an earlier step in it is just bringing; the checks say so.
- **What can start them**: inner rules have no event of their own; Game Start and player actions can't start an inner rule.
- **Order**: When a button (or Game Start) fires, rules run one by one: each rule's whole list, then the next rule.

---

## Detailed Trigger Explanations

### Game Start

- **No Parameters**: This trigger activates when the game begins.

### Card Moved

- **Parameters**:
    - **From Positions**: Specify where the card was moved from.
    - **To Positions**: Specify where the card was moved to.
    - **Card Count**: Specify how many cards were moved (0: any number).
- **What the rule reads**: in a rule started by Card Moved (and the rules inside it), `moved` is the cards that moved, as a list: `moved.first.Cost` (one card), `count(moved)`, `moved.where(c => c.Suit = Hearts)`. The rule says it under its trigger ("In this rule: moved = ..."), and who `me` is there: the player who moved the cards, under a button or a player action the player who pressed it (Formula words' `me` says it for every place). Elsewhere `moved` means nothing, and the Checks page says so.

### Deck Card Count

- **Parameters**:
    - **Positions**: Select the positions (e.g., specific grid cells or decks) to monitor.
    - **Card Filter**: (Optional) Apply a filter to count only specific cards within the selected positions. Click the button in the field to open a user-friendly interface for creating the filter. The filter can also test card variables, e.g. `this.Penalty > 0` or `this.Color = Red`.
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

Not in the list? Switch on `Variables` in `More features`.

- **Parameters**:
    - **Variable**: The variable to watch.
    - **For players / For teams** (optional): Whose value to check for player or team variables (default: any). Pick them, or switch the box to a formula such as `game.Turn` ("the player whose turn it is") or `row.Player`.
    - **Equal To / Not Equal To / Less Than / Greater Than**: what its value is compared with. Values can be formulas. Choices compare by their order, so "Greater Than Bid" means "past bidding". Whenever It Changes uses none: a comparison left there is greyed, "Not used with Whenever It Changes", with **Remove it**, and the trigger reads "Phase (Whenever It Changes)".
    - **Trigger Behavior**: **On Change** (when the value changes and meets the condition), **Continuous** (while it meets it) or **Whenever It Changes** (after every action that leaves a new value, whatever it is; setting the same value again is no change). "When Turn changes: refill the supply, draw 1" is one rule, whatever moved the turn. A Continuous trigger whose rule has no step changing its variable says so under it: it would run again after every action.
- **What the rule reads**: for a player's or a side's variable, On Change and Whenever It Changes run the rule once for each player (or side) whose value changed, and the rule reads that one as `changed`: `changed.Hand`, `changed.Score`. A card variable is watched on every card: the rule runs once for each card whose value a rule changed (or reset), `changed` is that card (`changed.Rank`), and the comparison is about each card (`this.Rank + 5`). A game variable has no `changed` (read it as `game.Turn`). A rule that changes the very value it watches would set itself off again and again: the game stops it after 1000 steps and names the rule.

### Condition

Not in the list? Switch on `Variables` in `More features`.

- **Parameters**:
    - **Condition**: A formula that must be true, e.g. `max(game.players.Score) >= 21`, `Alice.Score - Bob.Score > 10`, `game.Phase = Play and cards(4) = 0`.
    - **Trigger Behavior**: **On Change** (when it becomes true) or **Continuous** (while it is true).

### A Seat Changes Hands

- **Parameters**:
    - **What happened** (optional): the player left, a person is back, or a bot plays on. Empty: any of the three.
- `me` is the player of that seat.
- The game waits at an empty seat by itself, and tells everyone who left, who is back and that a bot plays on. So most games need no rule for it, and none for a message. Use it when more must happen: in a game where everyone plays at once, set everybody to "not ready" again; let who is back have new cards.

### A Timer Ends

Not in the list? Switch on `Timers` in `More features`.

- **Parameter**:
    - **Timer**: which one. In the list of what a rule runs when, every timer of the game stands by its own name: `Turn_Clock ends`.
- `me` is the player the timer ran for (nobody, when it was started for nobody).
- When a time ends while a question is open, the rule waits until the question has its answer. If the rules started or stopped that timer again meanwhile, its old end is forgotten.

### A Timer Has Time Left

Not in the list? Switch on `Timers` in `More features`.

- **Parameters**:
    - **Timer**: which one. In the list of what a rule runs when, every timer of the game stands by its own name: `Turn_Clock has so much time left`.
    - **How much is left**: a number or a formula (`game.Round * 5`), less than the timer's whole time. For 0, use the end of the timer.
    - **Counted in**: seconds, or percent of its time: 50 is half of it. The time the host chose counts, and so does time that was added.
- `me` is the player the timer runs for (nobody, when it was started for nobody).
- **Paused** the timer doesn't come to it. When it goes on, it does.
- **More time**: a timer that gets time added after that moment comes down to it a second time, and the rule runs again. A timer started with less time than that never comes to it.
- **Time taken away**: when a step takes so much that the timer jumps over the moment, the rule still runs. If the time is over with it, the rules for the moments run first, then the one for its end.
- **While a question is open**, a rule that only shows or plays something (Show Message, Play Sound, Show Animation) runs at once, so a warning comes in time. One that changes the game waits for the answer, like the rule for the timer's end.

### Formulas

Formulas are used in Condition triggers, variable values and comparisons, and a player action's "Usable":

- **Variables**: `game.Round`; a player's or side's value: `Alice.Score`, `North-South.Score`; the acting player's: `me.Score`; the value of whoever a Player variable holds: `game.Current.Score`. See "How to write a name" under "Formulas: Dots and Lists".
- **Cards**: `cards(16)` = number of cards at cell 16; `rank(16, 7)` = how many 7s; `suit(16, Diamonds)` = how many diamonds.
- **Card values**: `cell(17).top.Points` = the value of the top card at cell 17 (0 when the cell is empty); `total(c => c.Points, 9, 10, 11)` = the values of every card at those cells added up. For example, War compares `cell(17).top.Strength > cell(7).top.Strength`, and Blackjack busts when `total(c => c.Points, 15, 16, 17, 18, 19) > 21`. `adds(c => c.Value, 7, 8)` = yes when some of the cards at cell 8 add up to exactly 7 (capture games: a 7 takes a 4 and a 3). In a move permission for taking a card from that cell it asks about the card being taken, so players can pick only cards that are part of such a group.
- **Maths and logic**: `+ - * /`, `= <> < > <= >=`, `and`, `or`, `not`, parentheses.
- **Across players or sides**: `max(game.players.Score)`, `min`, `sum`, `avg`, `count`; `abs(x)`; `odd(game.Round)` and `even(game.Round)` (yes/no); `mod(a, b)` = what's left after dividing, e.g. `mod(game.Turn_Count, 4)`.
- `me` is the player who pressed the button or moved the card.
- **Picks** (in a player action's rules, Which, Prompt and Ready when): a pick is a variable, written like any variable.
    - A Cards variable stands where a cell number goes: `cards(game.Taken)` is how many cards it holds, `game.Taken.sum(c => c.Rank)` adds up their ranks.
    - `game.Played.first.Rank` is a card variable of the first card of Played.
    - `from(game.Played)` is the cell its first card was picked from.
    - `game.Pile`, a Cell variable, is that cell's number.

### Player Actions as Triggers

- **Parameters**:
    - **Trigger Name**: Select the action you've created (e.g., "Draw Card (Manual)" for a plain button, "Capture (Player action)" for an action that asks for cards or starts with a click).
    - **Description**: A button activates when it is clicked during gameplay by a user assigned to a player that can see it; the rules read "... is pressed". A card action activates when it is done (all picks made and ready); the rules read "... is done".
- **Picks in the rules**: a pick is read by its variable: `cards(game.Taken)`, `game.Taken.sum(c => c.Rank)`, `game.Played.first.Rank`, `from(game.Played)`, `game.Pile`. See "Formulas" and "Move Cards".

---

## Detailed Action Explanations

### Shuffle Deck

- **Parameter**:
    - **At Positions**: Specify positions to shuffle. In a player action's rules this can be a Cell variable (`game.Pile`) or `from(game.Played)`.

### Move Cards

- **Parameters**:
    - **From Position/Positions**: Specify where to move cards from.
    - **To Position/Positions**: Specify where to move cards to.
    - **Card Count**: Indicate how many cards to move (0 for all), or a formula such as `game.To_Draw` (draw as many cards as have piled up). A formula that gives 0 moves nothing.
    - **Visible to** (optional): who sees the cards where they land. Left out, it is **As the cell says**: a card takes what the Board page says about the cell it comes to. One box has it all:
        - One of these, which stand alone: **All Players**, **No Players**, **As the cell says**, **As before** (who saw a card before still sees it), **The player who did it** (who pressed the button or moved the card), and with teams on **Their team**.
        - Or any number of **players** and **teams** from the same list. They add up: East and the North team means East and both players of North. Picking one takes a choice away, and the other way round.
        - Or a formula that gives players (the `ƒ` switch): `game.Dealer`, `game.Turn.next`, `row.Player`. A team, such as `me.team`, means its players.
    - **Which Cards** (optional): a condition; only the cards it holds for are moved, the others stay. `this` is each card in turn: `this.Rank = game.Asked_For` moves every card of the asked rank (Go Fish), `rank(12, this.Rank) = 4` moves every rank the cell holds all four of. With Card Count 0, all matching cards move.
    - **Leave On Top** (optional): how many top cards stay where they are; the cards moved come from under them. `1` with Card Count 0 turns a discard pile back into the draw pile but its top card.
    - **Picks** (in a player action's rules): From can be `game.Taken` or `game.Played, game.Taken`: exactly those cards, all of them, wherever they lie (when several are listed, put them in From Positions). To can be `game.Pile` or `from(game.Played)`, the cell the first card of Played came from. To swap two picked cards use Swap Cards.
    - **Look & sound**: how the cards move on the table and what is heard. See below; the rules don't change.

#### How Cards Move: Looks

Not on the step? Switch on `Effects and own sounds` in `More features`.

Cards move by themselves in a way that fits: off a pile the top card slides away first, a deal opens the hand like a fan, a shuffled deck splits and weaves together, the cards of a trick meet and leave as one stack. You set nothing for this.

For a special moment, open the **Look & sound: as the game** chip beside `+ Option` on a step that moves, swaps, shuffles, turns over or sorts cards. Each choice plays at once on the small table there, and one line under each row says what it does; `Play it` shows it again and `As the game` undoes it all.

- **Animation**: `As the game` (what Look & sound says for the whole game, see "Look & sound"), or for this step only `Normal`, `Fast`, `None` (it is simply done, nothing waits for it) and for Move Cards `Glow` and `Glide`. With `Normal` or `Fast` a Move Cards step shows three more rows:
    - **Leaves**: how the cards go: `Slides off`, `Fades`, `Burns` or `Shatters`.
    - **Travels**: how several cards get there: `Each on its own`, `One picks up the others` (the first card goes round and takes the others along, about 1.5 seconds however many there are) or `All shown big` (they come up before everyone's eyes in the middle of the table, which goes dark behind them, then go on).
    - **Lands**: how they arrive: `Slides in`, `Slams down` or `Appears`.
- **Sound**: one of yours or the app's instead of the usual one, `No sound`, or a formula (`ƒ`). It is heard at the moment that counts: as the card hits the table when it slams down, else as it burns or shatters, else as it lands. The hit in the sound falls exactly there, also when it comes late in the file. Until a sound of yours has its file, the usual one is heard.

Leaves, Travels and Lands combine: shown big, then burnt; picked up, then slammed down. A look never gives a card away: whoever may not see its face sees its back, big too. (All cards of an open pile count as seen, also those under the top one.)

### Swap Cards

Two cards change places and pass each other on opposite sides.

- **Parameters**:
    - **First / Second**: a cell (its top card), or cards such as `game.Card`. Each card takes the exact place of the other, also in the middle of a hand. No cell gets more or fewer cards by it, so a swap starts no **Card Moved** rule.
    - **Card Count** (optional): how many cards of each side (`0` for all). Left out, it is one card of a cell and every card you picked. A side with fewer cards swaps only those.
    - **Visible to** (optional): All Players, No Players, As the cell says (the default: what the cell it comes to says) or As before.
    - **Sound: usual** (the chip beside `+ Option`): a sound of yours or the app's instead of the usual one. It begins as the cards set off.

### Sort Cards

Puts the cards of one or more cells in order, e.g. Hearts sorts every hand by suit, then by rank, after the deal.

- **Parameters**:
    - **At Positions**: the cells to sort. Each cell is sorted on its own. In a player action's rules this can be a Cell variable or `from(game.Played)`.
    - **Sort By**: a formula worked out for each card. `this.Rank`, `this.Suit` and other card variables read that card.
    - **Then By** (optional): orders the cards that Sort By leaves equal, e.g. `this.Rank` inside each suit.
    - **Direction**: `Low to high` (the default: the lowest card first, which is the left of a fan and the bottom of a pile, with the highest on top) or `High to low`.
- The new order is the real order of the cell, kept by the server. Every player sees the same order, `Undo` restores the old one, and a rule that reads one card of the cell (like `cell(12).top.Rank`) reads the top one.
- Cards that tie keep the order they had.
- On the table the cards slide to their new places together, and a card passing over others lifts a little. Players may drag cards into their own order where the cell allows it (Board, **Players may reorder**).

### Change Visibility

Changes who sees cards where they lie. The cards don't move.

- **Parameters**:
    - **At Positions**: the cells (every card there), or a card variable such as `game.Card`.
    - **Which Cards** (optional): a condition checked for each card; only cards it holds for change.
    - **Visible to**: who sees them from now on, in the same box as in Move Cards: All Players, No Players, As the cell says, The player who did it, Their team, or the players and teams you pick, or a formula that gives players. Left empty it is **All Players**.
    - **Others Notice** (optional): when one player looks at a card, the others see that somebody looked, never the card. When a condition chose the cards, they only see which cell was looked into. `No` keeps the look secret.
- On the table the card turns over in place (a flip), for the players whose view of it changes.
- Examples: to flip a card face up, use Change Visibility with `All Players`. A peek is Change Visibility (`The player who did it`), Pause 2 seconds, then Change Visibility (`As the cell says`).

### Set Variable

Not in the list? Switch on `Variables` in `More features`.

- **Parameters**:
    - **Variable**: The variable to set, or (formula switch) a table's Variable column read on a row: `lane.Damage` sets that row's variable.
    - **For players / For teams** (optional): Whose value to set (default: everyone's). `Me` is the player who pressed the button. Picking a player for a team variable means their team.
    - **Value**: A value matching the variable's type, or a formula such as `game.Round + 1`.
    - **Cards variable**: the value is cells (the cards lying there now) and/or other Cards variables: `game.Played`, `game.Played, game.Taken`, `12`. Empty clears it.
    - **Cell variable**: the value is one cell: `7`, `game.Pile`, `from(game.Played)`. Empty clears it.
    - Example: a rule of "Play" sets `Led` to `game.Played`, and later rules read `game.Led.first.Suit`.
    - **On Cards** (for a card variable): which cards change: cells (every card there), a Cards variable (`game.Played`) or a formula that gives cards (`moved` in a Card Moved rule). The value is worked out for each card, where `this` is the card: `this.Power + 1`.
    - **Which Cards** (optional, for a card variable): of those, only the cards a condition holds for change: `this.Suit = Hearts`.

### Add To Variable

Not in the list? Switch on `Variables` in `More features`.

- **Parameters**:
    - **Variable**: A number variable (e.g. Score).
    - **For players / For teams** (optional): Whose value to change (default: everyone's). Inside a part for each row of a table with a Player (or Team) column, picking a player's (or side's) variable fills it with that row's player (`row.Player`), because left empty it would change everyone's value once per row; the checks warn about such a step left empty. **+ Option** offers only what the picked variable uses: For players for a player's variable, For teams for a side's, On Cards and Which Cards for a card's.
    - **Amount**: How much to add (default 1; can be negative or a formula like `game.Bid * 10`).
    - **On Cards** and **Which Cards** (for a card variable): as for Set Variable: "Add 1 to Power on the cards at moved".

#### Effects: How a Change Looks

Not on the step? Switch on `Effects and own sounds` in `More features`.

A step that changes a value (Set Variable, Add To Variable) can show an effect: the `Effect` chip beside `+ Option`. The library plays each one on your own game's cards; click one. The number changes at the moment of contact, on a card or on a player's score. Only looks: the rules count the same without it.

- **Effect**: `Attack` (the card runs into its target and goes back), `Projectile` (something bright flies there), `Hit` (strikes the target where it lies), `Area` (runs over all of them at once), `Heal` (a soft light), or one of your own.
- **From** (attack and projectile): where it comes from: a card, a cell or a player: `game.Attacker`.
- **Ends** (attack and projectile): it hits, is `Blocked` by a shield, or `Stopped` halfway. This is only how it looks: a blocked attack still changes the number unless the step adds 0.
- **Words** are read at the contact: `Blocked`, or `{amount}` for how much it changed.
- **Color**, **Sound** and **Speed**: each is left as it suits the effect until you choose one.
- **Make your own** at the end of the library: one of these effects with your color, words, sound and speed, and a name (Fireball). Its color and sound can be a formula too (`if(game.Turn = me, coin, bell)`). Any other step can pick it, and when you change it, it changes everywhere.
- **Two results of one blow** (the target loses 4, the attacker 1): put both steps in an `At the same time` part, and they change at the same contact.
- With `Reduce motion` on, no effect plays: the values simply change.

### Reset Card Variables

Not in the list? Switch on `Values on cards` in `More features`.

- **Parameters**:
    - **At Positions**: The cards: cells, a Cards variable or a formula that gives cards.
    - **Which Cards** (optional): Only the cards a condition holds for (`this.Suit = Hearts`).
    - **Variable** (optional): One card variable; empty: every card variable.
- Gives the cards back their own values (as the Deck page works them out) of the card variables rules changed.

### Advance Variable

Not in the list? Switch on `Variables` in `More features`.

- **Parameters**:
    - **Variable**: A Player variable (next player), a Choice variable (next phase) or a Number (+1).
    - **For players / For teams** (optional): whose value moves on, for a variable each player or team has (default: everyone's).
    - **Steps** (optional): How far to move (default 1; 2 skips one, -1 goes back).
    - **Order** (optional): A Player list variable to follow, e.g. Turn order (default: the seating order).

### Change List

Not in the list? Switch on `Variables` in `More features`.

- **Parameters**:
    - **Variable**: A Player list or a Cards variable.
    - **Change**: Reverse, Remove, Add at the end, Add at the start, Rotate, Shuffle, or Empty.
    - **Items** (to remove or add): a player (`me`, `game.Current`), or cards (`cell(8).cards.first`).

### Show Message

- **Parameters**:
    - **Message**: what players see. Parts in {braces} are formulas, e.g. `{game.Current} wins with {game.Current.Score} points`.
    - **Title** (optional): a heading above the message.
    - **Style**: **Toast** (small, fades away), **Banner** (a slim ribbon at the top of the board until the next banner or until closed; a banner with no text clears it), **Big title** (centred, stays until closed), **Big, in the middle** (very big text in the middle of the table for a moment, then it goes away: new round, your turn, well done), **Strip across the table** (one line right across the table for a moment, filled with the color you pick: "Bea's turn", "Double points!"), or **Speech bubble** (a small bubble at a player's seat for a moment, as if that player said it: "Mau!", "Blue!"). Toasts take turns: two show at a time and the rest wait.
    - **Said by** (Speech bubble only): the player who says it: a name, `me`, or a formula like `game.Current`. Empty: the player who pressed or moved. With no seat on the table it shows as a toast "Name: text".
    - **Color**, **Icon**, **Sound** (optional): the message's own, behind the **Look & sound: usual** chip beside `+ Option`, which then says what you chose. The color is its edge and its drawing (the words stay readable), the icon one of the app's drawings, the sound one of yours or the app's, or `No sound` to keep it quiet. Each box is the list to pick from; left as it is, the message has the usual color, no icon and the usual message sound (`Back to usual` empties all three). The `ƒ` button in the box writes a formula instead, which gives a name of the list: `if(me.Lives = 0, skull, none)`.
    - **Formatting** (every style): a new line in the text starts a new line on screen (so does typing `\n`), and `**words**` between two pairs of stars are shown bold. Nothing else.
    - **To players / To teams / To player (formula)** (optional): who sees the message: players (or `me`), teams, or a player from a formula like `game.Current`. Nobody chosen = everyone.

### Play Sound

Not in the list? Switch on `Effects and own sounds` in `More features`.

- **Parameters**:
    - **Sound**: one of your own (see "Look & sound") or one of the app's. The box lists them, plays them, and adds a new one. The `ƒ` button writes a formula instead: `if(me.Score >= 10, win, coin)`, or a Choice variable whose choices are names of sounds.
    - **For players / For teams / For player (formula)** (optional): who hears it. Nobody chosen = everyone.
- It is heard at its place among the steps: after the cards that move before it have landed. Players who turned sounds off hear nothing.

### Show Animation

Not in the list? Switch on `Effects and own sounds` in `More features`.

- **Parameters**:
    - **Animation**: `Arrow` (from one card to others), `Pulse` (it swells and shines: look here), `Screen shake`, `In front`, or any effect of the library or of your own.
    - **On**: the cards, cells or players it is shown on: `game.Chosen`, `moved`, a cell, `me`.
    - **From**: where an arrow, an attack or a projectile starts.
    - **Who sees its face** (In front only): the players who get to see the card's face while it is there. The others see its back, and no words with a `{formula}` in them (they could say which card it is).
- Shows something while no value changes. **In front**: the cards come up big over the dark table and stay there until a step moves them, so a card can be turned over, read by all, and then do what it says. When a step changes a value, use the step's own Effect instead, so that the number changes at the contact.

### Pause

- **Parameter**:
    - **Seconds**: how long the board holds still (default 1, at most 10).
- Holds the board still for that long so players can see what just happened (e.g. both battle cards) before the next step plays. Only the animation waits: the rules carry on at once, so a Pause never changes the game.
- **Tip**: one pause right after cards are revealed, before they are collected. Don't pause after every action.

### Ask

Not in the list? Switch on `Questions and votes` in `More features`.

- **Parameters**:
    - **Variable**: what the answer fills: a Number, Yes / No, Choice or Player variable of the game or of each player (not of a team).
    - **Who answers**: the player who is asked, as a formula (e.g. `game.Turn`); empty: the player who moved or pressed the button.
    - **Every player answers**: all of them are asked, each for themselves (only for a variable of each player).
    - **Question**: the text they see, with `{formulas}` like Show Message (e.g. `Choose the colour to play next`).
    - **Default**: the value bots answer and the field starts at (the variable's own value when empty).
    - **Time limit** (optional): one of your timers. When its time is over the default counts and the rules go on. What somebody has picked by then counts, also without `OK`. If the timer already runs (a turn clock), it goes on and is the limit; else the question starts it.
    - **Cards to choose from** (with a Cards variable): the player picks one of these cards. See "Choose one of these cards" below.
    - **Who sees their faces** (with cards to choose from): the players who see the faces of cards that lie face down to them (the top cards of the deck).
    - **Back button** (optional): the player may change their mind. `Back` leaves the table as it was before their button or move, and it is still their move; from a second question it leads to the one before.
- **When Back shows**: only to the player whose button or move led to the question, and only while nobody could have seen anything of it. A step before the question that moves a card, shows a message, changes a value the others read or uses chance takes it away, and so does a hidden card that was shown to somebody. An answer is final too when the others would see it on their table: a cell or button that comes up because of it, a number on a card. So put the questions first and the other steps after them. The builder says under the setting when Back can never show. Clocks go on while the player thinks, and Back gives no time back. Bots don't use it.
- **Choose one of these cards**: with a Cards variable of the game, `Cards to choose from` says which (cells, Cards variables or a formula that gives cards). They come up big in front of the player, who taps one; `See the table` puts them away for a moment. The variable then holds the card for the next steps. The other players see the cards small, as they may see them. A card that lies face down to the player shows its back, unless `Who sees their faces` names them. From a pile that lies face up the player sees all the cards, the others only the top one. No card there: nobody is asked and the variable is empty. With a **Time limit** the default counts when the time is over: the card a formula gives, or the first of them.
- The rules stop here until the answer comes: the asked player gets the question on the table and clicks `OK`, the others see "Waiting for North: ...", and nobody can move or press buttons. Then the rest of the rule runs, with the answer in the variable. A value that isn't allowed is refused (a number keeps its limits from the Variables page).
- Bots answer at once with the default. A seat nobody plays waits until the host puts a bot in it.
- **A round's scores that wait for everyone**: ask every player a Choice variable (one of each player) that has a single choice, e.g. `Continue`, and write the scores as the question. A question with one choice shows no field, only a button with the choice's name; the question may have several lines and `**bold**` words like a message (its first line is the heading). The game goes on when every player pressed it (Chkobba does this at the end of a round).
- **Example**: a wild card asks its player for the next colour: `Ask game.Turn to choose Colour: "Choose the colour to play next"`.

### End Game

Ends the game: everybody sees the win card, buttons and card moves stop, and the host can press `Play again`.

- **Parameters**:
    - **Message**: what everyone reads on the win card, e.g. `{game.Winner} wins with {game.Winner.Score} points`. Parts in {braces} are formulas; it can have several lines and `**bold**` words.
    - **Title** (optional): the big words above it, e.g. `Victory!`. Without it: "Game over".
    - **Who won?**: `Players` (pick them, or a formula such as `game.Winner` or `game.players.where(p => p.Score >= 100)`), `A team`, `A draw`, `Nobody` (everyone lost) or `Don't say`. The win card shows it, Simulate counts it, and Medium and Hard bots play for it, so always say it when you can.
    - **On the screen** (optional): what fills each player's screen behind the win card, once: `Confetti`, `Fireworks`, `A calm light` or `Nothing`. Left alone: confetti for who won and a calm light for the others.
- **Example**: a rule with the trigger Condition `max(game.players.Score) >= 21` and the step End Game, **Who won?** `game.players.where(p => p.Score >= 21)`.

### Call a Vote

Not in the list? Switch on `Questions and votes` in `More features`.

- **Parameters**:
    - **They vote on**: `yes or no`, `own choices` (Attack, Hide, Trade) or `a player` ("Who is the thief?"). Everybody gets one button for each answer.
    - **Question**: what everybody reads (`One more round?`).
    - **The result goes into**: the variable of the game that the next steps read. The builder makes a fitting one when you have none.
        - Yes or no: a Yes / No variable (Yes: it passed), or a Choice variable with the choices `Passed`, `Declined` and `Tie`.
        - Own choices: a Choice variable with your choices and `Tie`. It holds the choice that won.
        - A player: a Player variable. It holds the player who won, and nobody after a tie (`game.Thief = ""`).
    - **They can vote for** (own choices or a player): click a choice to take it off the list; for players `everybody`, `everybody but themselves`, or `not some players`: names, `me` (the one who votes) or a formula like `game.players.where(p => p.Out)`.
    - **Asked** (optional): only these players or teams vote. Nobody chosen: everyone.
    - **It is won with** (own choices or a player): `the most votes`, or `every vote` (all have to vote for the same one). As many votes for two of them, or no vote at all, is a tie.
    - **It passes with** (yes or no): `more yes than no`, or `every vote` (one no declines it).
    - **As many yes as no** (yes or no): `is declined`, `is passed`, or `is a result of its own: Tie`. For Tie the result needs a Choice variable that has it: if yours can't hold it, the builder makes one for you.
    - **Who sees the votes**: `nobody` (players read only how many said yes and no), `everybody, once it is over`, or `everybody, at once` (each vote as it is given, so who votes later knows what the others said).
    - **Who called it** (yes or no): the player who pressed the button for it `counts as a yes` and isn't asked, or `votes like the others`. When no button called it (a card was played, a time ended), everybody is asked.
    - **Who doesn't answer** (yes or no): doesn't count, counts as a no, or counts as a yes. In the other votes they never count.
    - **Time limit** (optional): one of your timers. When it ends, the votes given so far decide.
    - **The result**: is told to everyone (`One more round? Passed (3 yes, 1 no)`, `What do we do? Hide (2 of 4)`), or your own rules tell it.
- **What happens then**: `Add steps for Passed, Declined and Tie` (or for your own choices, or for who won and a tie) puts one IF for each result right after the vote, ready to be filled. An IF left empty does nothing.
- The rules wait for the votes, and it is over as soon as no more vote can change it. Who wasn't needed any more is shown with a `–` or under `No vote`. Bots leave people the first word for a few seconds. An Easy bot says yes, or votes for anything it may; a Medium or Hard one looks for what is best for itself.
- A button that calls a vote can be pressed again right after a no, by bots too. To allow one vote only, let the button be usable while the variable is `Open`, and set it back to `Open` when a new vote is fine (a new round).
- With two players a yes and a no is already as many yes as no.

### Start Timer

Not in the list? Switch on `Timers` in `More features`.

- **Parameters**:
    - **Timer**: one of the game's timers (see "Timers").
    - **For player** (optional): who it runs for, e.g. `game.Turn`. Empty: for nobody; for a timer each player has: everybody's.
    - **Another time** (optional): so many seconds this once.
- One that already runs starts again from the beginning, for the player named now.

### Change Timer

Not in the list? Switch on `Timers` in `More features`.

- **Parameters**:
    - **Timer**: which one.
    - **What**: `Pause`, `Continue`, `Add time to` or `Stop`: it goes away, and its end doesn't happen.
    - **Seconds** (for `Add time to`): how many, a number or a formula. Below 0 takes time away.
    - **Of player**: for a timer each player has, whose. Empty: everybody's.
- **A chess clock**: when the turn has passed, `Pause` everybody's, then `Continue` that of `game.Turn`.

---

## Tips for Creating Rules

- **Start Simple**: Begin with basic rules and gradually add complexity.
- **Use Inner Rules**: Apply inner rules for conditions requiring "AND" logic.
- **Test Thoroughly**: Regularly test your rules to ensure they work as intended with different numbers of players.
- **Understand Logic**: Remember, multiple triggers within a rule work as "OR" logic, while inner rules enable "AND" logic.
- **Avoid Infinite Loops**: Be cautious when creating rules that could trigger each other indefinitely. The Checks page names such rules, and a chain of more than 1000 steps in a row is stopped while playing.
- **Duplicate Actions**: Actions listed in your rules all run, even identical ones (e.g. two "+1 Score" for two reasons). This is also true when a Condition trigger fires the rule: a rule that lists "move 1 card" twice moves two cards. Only actions fired automatically by state checks are not queued twice.
- **Check Often**: Click the check pill in the top bar to catch mistakes before playing.

---

## Assigning Users to Players

### Before Starting the Game

1. **Go to Play**: Once your game setup is complete, click `Save & play` (or use the Build / Play switch in the top bar).
   A game with variants shows them above the seats ("Players: 2 players, 3 players, 4 players"): the host picks one before the game starts and the seats change with it. Everyone sees the choice. A game with options or timers shows them there too: the host can pick another time for a clock, or `No limit`.
2. **Open the Seats**: Before the deal, click `Seat players` in the middle of the table; afterwards, click `Seats` in the `Host` box on the right.
3. **View Connected Users**: You'll see a list of all users connected to the room (shown as User 1, User 2, etc.).
4. **Assign Users to Players**:

- Each user can be assigned to one of your defined players
- Select a player from the dropdown next to each user
- Or leave them unassigned to remain as spectators

5. **Flexible Assignment**:

- Only the room creator can assign users to players, unless the next switch is on
- **Players may choose their own seat** (a switch with the seats in the lobby): everyone picks a free seat or a bot's in the lobby (`Sit here`, `Take this seat`). A newcomer can take a bot's seat during the game too. A game can come with it on (the page `Players`, under `More`)
- Assignments can be changed at any time, even during gameplay
- If a player leaves during the game, their seat is kept. Everyone sees "Waiting for ..."; the others play on until it is that seat's turn. The host can press `Let a bot play`. When the player comes back, they get their seat back and the bot goes. The game tells the others by itself that a bot plays on, that the player is back, or that somebody else sits there now
- You can assign a different user to that player and continue the game
- The game is tied to players, not to specific users

### Understanding Spectators

- **Default State**: All users start as spectators until assigned to a player
- **Spectator View**: Spectators watch the game; they can move cards by hand only in games without Move Permissions
- **Becoming a Player**: A spectator becomes an active player once assigned to a player by the room creator

---

### Testing with Bots

The room creator can let bots play seats, to play alone or to test a game (bots don't count toward the room's 10 people). In the lobby, `Play against bots` seats you and fills the other seats in one tap, `Bots in all free seats` fills what is empty, and every free seat has `Add a bot` (on a phone: tap the seat first).

**How well they play**: the host picks it in the lobby, for all bots at once (`Bots play`) or for one bot at its seat (on a phone: tap the seat first), and later in the `Bots` panel.

- **Easy**: does anything it may do, at random.
- **Medium**: thinks ahead for a moment before each move. New bots are Medium.
- **Hard**: thinks ahead for about a second. In a game where nothing is hidden (Three in a Row, chess) it works out what the others would answer.

Medium and Hard work in any game: they try each move in pretend games and take the one that goes best. They never use cards their seat can't see. They need to know who won (End Game, **Who won?**): in a game that says neither that nor what counts (`Bot goals` page), they play at random like Easy bots. With what counts they play better.

In games where several players act at the same time there is nothing to think ahead about. There Medium and Hard need **What counts** (the page `Bot goals`): they try each thing they may do once, take the one that stands best right after it, and wait for the others when everything they can do would do harm. Without it they play at random. The `Bots` panel says which it is.

A new bot plays by itself (Auto):

1. **Add a bot**: click `Bots` in the middle of the table before the deal, or in the `Host` box afterwards; pick a seat and click `Add bot` (or switch on `Bot` for a seat in `Seats`).
2. Each bot picks a legal move or one of its player's available buttons, and the panel shows it as **Next** to a host who only watches. A host who plays too reads only that the bot has chosen, not what.
3. Click `More` on a bot to choose how it acts:
    - **Auto** (how a bot starts): it acts by itself after its delay (in seconds). Scroll over the delay box (or use the arrow keys) to change it in steps that fit the value: 0.1 s under 1 s, up to 5 s above 15 s.
    - **Manual**: it acts only when you click `Approve` (to test a game step by step).
    - **Paused**: it does nothing.
4. `New picks` makes every bot choose again. A bot with nothing to do (e.g. not its turn) waits.
5. **Stop after this many bot moves in a row**: when only bots play, they stop after 1000 moves in a row and wait for you: press `Continue`. Change the number in the panel, or tick `Never stop`.

A seat can have a person **and** a bot. The person sees that seat and can play it themselves at any time; the bot plays it too. Click `Bot move` to see what your seat's bot would do, highlighted on the board, then `Approve` to let it do it.

**Play as**: in the `Host` box, `Play as` moves you to any seat in one click (or back to watching), even a bot's seat, so you can try each player's view and moves.

### Testing with Simulate

Click `Test` in the builder menu. Not in the menu? Switch on `Test` in `More features`. You find your own **Tests** there (see below), and Simulate.

**Simulate**: plays your game many times on the server, every seat a bot, and reports:

- **To look at** first: games that got stuck (nobody could move and the game hadn't ended), never ended (past the move limit) or crashed, with the last moves of an example game; rules that probably don't do what you meant; failed tests; formulas that didn't work; cards that went missing.
- Then graphs: how games ended, game length, how often each rule ran (and the rules that never ran), buttons pressed, and every variable's lowest, highest and end values.
- **Is my game fair?**: how often each seat (or team) won, with a line where an equal chance would be, and a sentence that says whether the difference is more than luck. It needs an End Game that says who won.

**Who plays**: **Easy** bots make random moves: fast, and the best way to find what breaks. **Medium** and **Hard** bots play to win, so the win rates say more, but a run takes up to 3 minutes and a long game may finish few games in that time. **What counts for bots** right under it is the same box as on the `Bot goals` page: change it, run again, and compare the two runs.

**Games** and **Move limit per game**: how many games a run plays (200 unless you say otherwise), and after how many moves a game counts as one that never ends.

**Now and then somebody is too slow** (in a game with timers): the games of a run don't wait, so time never runs out by itself. With this on, a timer ends early by chance now and then, and the rule for its end is tested too.

**Your runs**: every run stays in a list, newest first, with who played, how many games, when, the options picked and who won. Click one to see its whole report again, or remove it. A run says so when it was played before the game was last changed. The list is kept until you close or reload the page; it isn't saved with the game.

**Tests** are your own checks, written as formulas like rule conditions, and kept with the game:

- **Always true**: checked after every move, e.g. `game.Cards_Played <= 4`.
- **Never true**: fails if it is ever true, e.g. `game.High_Bid > 24`.
- **Happens**: true at least once in some game, e.g. a special card's effect.
- **True at the end**: checked when each game ends.
- **Measure**: not pass or fail; its value at the end of each game is counted, e.g. `Gold.Score > Shadow.Score` shows how often Gold wins.

**Options**: a game with options shows them above the report with their defaults; a run plays with what you pick there. Tick **Vary the options** and every game is played with options picked at random (and questions answered at random); the report then lists the options of the games that went wrong.

Easy bots play at random, so they find what *can* go wrong, not how good players would play. The one thing you can tell them: a button's **Bots press it** can be **Only when stuck** (see Player actions).

### The Debugger

In the `Host` box, `Debugger` opens a panel beside the table to see the rules work, one action at a time:

- **Step**: the game stops when a move or button starts, and after every action. `Step` runs the next action, `Continue` runs the rest of the move, `Back` goes back to before the last action.
- **Breakpoints**: the game runs until a rule with a breakpoint (click the dot beside it) is about to act, or a watched variable changes (the eye beside it in `Variables`).
- **Waiting to run** lists the actions still queued and which rule queued them.
- `Rules` shows every rule, whether its trigger holds now and the values its formula reads, with its list: a "for each row" block once per row, headed by the row ("For each row of Lanes as lane: Left"), and the steps as the builder says them; `Variables` shows every value (hidden ones too); `Log` shows what happened, in words.
- While the debugger has stopped the game, nobody can move or press buttons and bots wait. `Off` lets the rules run straight through again.

---

## Starting the Game

1. **Start Game**: The game waits in a lobby until it starts: no buttons and no moves yet. The host sees the buttons for it in the middle of the table. Click `Start game` (once; afterwards the `Host` box has `Restart`).
    - **Play against bots**: seats you, fills the other seats with bots and starts.
    - **Invite friends**: copies the link that brings others into this room (see Inviting Friends).
    - **Seat players**: a window that says who sits where.
    - **Bots**: opens the panel of the bots, where each one can play in its own way.
    - **Options**: a game with options shows them in the lobby. The host chooses them; the other players see the choice. The game starts with what was chosen, and Play again and Restart keep it.
2. **No Assignment Required**: The game can start even if not all players are assigned to users. Unassigned players simply won't have anyone controlling them until someone is assigned.
3. **Player Perspectives**: Each assigned user will see the grid rotated according to their player's perspective setting.

---

## During Gameplay

### Viewing the Interface

The board is drawn on a card table.

- **Banner**: at the top of the board. It says "Your move" with what you can do (e.g. "Pick a card from P1 Deck"), "Waiting for the others", or "Watching" when you have no seat. Cards you can pick up glow softly.
- **Playing a card**: tap it, then the cell where it goes; or drag it there; or double tap (double click) it, when it has only one place to go. The cells that take it light up. Where a cell lets you order its cards, drop it between two of them. The card leaves your hand at once. A card you can't play shakes, and says why when the game's maker wrote a reason.
- **Dock**: buttons (player actions) and `Hint` sit in a dock at the bottom right of the table, with `Cancel` while you are picking cards. Only buttons visible to your player are shown; buttons that can't be used right now are greyed out.
- **Players panel**: each assigned player with their user's name, their team badge, and the player variables you may see (e.g. Score, your own Bid).
- **Variables panel**: game and team variables you may see (e.g. Round, Phase, Current, team scores), when the game has any.
- **Cell names**: a cell with a label shows it: inside the cell while it is empty, next to it once it holds cards.
- **How to play**: the book button at the top of the table opens the rules, when the game has them.
- **Table log**: a panel with a list of recent moves.
- **Host box**: the room creator also sees a `Host` panel.
    - **Restart** starts over: the board and every value go back to the start.
    - **Seats**: who sits where, also in the middle of a game.
    - **Bots**: the panel of the bots (see Testing with Bots).
    - **Debugger**: runs the rules step by step and shows every value (see The Debugger).
    - **Play as**: sits you in another seat, or takes you out of the game to watch.
- **Undo**: in games that allow it, `Undo` in the dock takes back your last move or button press. What it said goes too: at the top of the board stands the banner that stood there before (one you closed stays closed).
- **When a rule doesn't work**: if a rule's formula, action or condition can't run while playing (e.g. a Move Cards with no target cell), it is skipped and the host sees a message once, saying which rule and why. The game goes on.
- **Spectator Count**: The number of spectators is displayed in the interface.
- **On a phone held on its side**: the table takes the whole screen, the banner stands at its left and the buttons at its right.
- **A question**: when a rule asks you something (an **Ask** action), a card on the table shows the question and a field: pick or type your answer and click `OK`. The game waits for it; the other players see who it waits for. Some questions have a `Back` button: the table is as before, and it is still your move.

### Full Screen and Panels

The buttons in the table's top right corner:

- **Full screen** (or the `F` key, or the button in the top bar): the table takes the whole window and the top bar hides. The arrow button next to it brings the top bar back over the table; a click elsewhere hides it again. `F`, `Esc` or the same button leaves full screen. On a computer or an Android phone the browser's own bar goes too. An iPhone's Safari can't hide its bar for a page: there, `Share`, then `Add to Home Screen`, plays without it.
- **Panels and full screen** menu: where the panels (Players, Variables, Host, Bots, Debugger, Table log) sit, on a computer:
    - `Docked beside the table`: a column on the right.
    - `Only with the button`: hidden until the panels button in the corner is pressed; the button or a click outside closes them.
- **On a phone** there is no such choice: the panels are closed until you press the panels button or pull the small grip on the right edge to the left. Close them with the button, a tap on the table, or a drag to the right.
- **Which variables you see**: `Choose` in the Variables panel puts a tick in front of every variable; untick the ones you don't need and click `Done`. `N hidden` shows them again when you want a look. The choice is yours alone and is kept on this browser for each game.
- **Text size** (same menu): `Small`, `Normal`, `Large` or `Larger`. It changes how big the writing is in the panels, on the copies of Players and Variables on the table, and in the game's messages. A phone starts at `Small`.
- **The top bar on a phone**: while a game is played the app's top bar is hidden, so the table has the whole screen. Pull it down with the grip at the top (a tap or a drag down); it lies over the table and goes away on a tap on the table, a drag up, or after you used one of its buttons. In the lobby it is always there.
- **On the table**: tick `Players` or `Variables` in the same menu to also show a copy of them on the table itself (the side panel keeps its own). `Move and resize…` lets you drag a copy anywhere and size it from its corner; each copy has a `Background` slider (0% leaves only the text over the table), `Aa` for text only without a title, and `x` to take it off the table. `Turn bar: move it…` takes the bar that says whose move it is ("Your move") away from the top and lets you put it anywhere; `x` or `Reset` puts it back. `Snap to edges` lines copies up with the table's edges, its middle and each other. Outside arranging, clicks go through a copy to the cards under it. The arrow in a side panel's title folds it.
- Your choices are saved on this browser for every game, apart for a computer, a phone held upright and a phone on its side. The copies on the table appear when the game starts: in the lobby they would lie over the seats.
- **Turn screen** (under `Screen` in the same menu, on an Android phone): turns the table upright or on its side without turning the phone, also when the phone's auto-rotate is off. The table goes to full screen for it; leaving full screen gives the screen back to the phone. If the screen doesn't turn, a line says so and the button stays, so you can try again. An iPhone's Safari gives a page no way to turn the screen: switch on auto-rotate and turn the phone.
- **Fill the table** (under `Screen` in the same menu): the board uses the table's whole width and height, with your own hand bigger (see Table Size). Every player starts with the game's own setting and may switch it for their own screen. It is not saved: the next game starts from the game's setting again. A game with small gaps between its cells has `Hands use the free space` under it, which works the same way.

### Viewing Decks

- Players can see the top card of each deck (based on visibility settings for their player).

### Card Moves

Card moves are animated: cards slide from cell to cell one action at a time, shuffles wiggle the pile, and a Pause action holds the board.

- A card flies face up only to players who could see it at that moment; others see its back.
- A card flying to a fan, row, scatter or other spread-out cell lands exactly on its own place and appears there only when it lands. The cards already there slide to make room instead of jumping. A card leaving a hand flies from where it was.
- The table is right at every step: a value on a card or a message changes at the moment its step plays, not before the cards that cause it have landed. Scores and buttons update at the end of the move.
- While cards are moving the board waits (banner: "Cards on the move…"), so clicks can't jump ahead. Bots also wait for the cards.

### Looking at a Card Closely

- **On a phone**: hold a finger on a card whose face you see: it opens big, with its values under it. Let go and it stays; a tap anywhere closes it, and a tap on a card closes it and counts for that card.
- **With a mouse**: rest the pointer on any card whose face you see. How long is yours to choose: the slider under the switch below, 0.2 to 2 seconds (0.8 unless you change it); going on to the next card is faster.
- It never plays the card, and a drag in your hand still drags it.
- **Rather not?** Each player can switch it off: palette button, `Cards, table & sound…`, `Zoom the card I rest on or hold`. A very small card shows only its first two values, so with this off you don't see its other ones. Some games have it off for everybody: then the switch says so, and your own choice counts again in the next game.

### Moving Cards

1. **Select a Card**: Click the pile where the card is located (you move the top card). Cards you can pick up glow softly. In games with Move Permissions, only cards you may take can be picked up, and the cells you can't put the card on are greyed out.
2. **Choose how it lands**: When the game allows a choice, `Place as` in the dock chooses how the card lands. This replaces the old "View Layers" panel; the choice is hidden when the game only allows `Cell`, since there is nothing to choose:

- **Cell (Blue)**: The card will take the same visibility as the destination cell defined in the game setup. This is the default and most commonly used option.
- **Keep (Gray)**: The card will keep its current visibility state.
- **Visible to All (Green)**: The card will be visible to all players, regardless of cell visibility.
- **Private (Yellow)**: The card will be visible only to your player (the player you're assigned to).
- **Team (Blue)**: The card will be visible to you and your team (team games only).
- **Hidden (Red)**: The card will be hidden from all players.

3. **Move the Card**: Click the destination to move the card there with the chosen visibility. When you select a card, it has a shadow showing how it will land. Quicker: double click (or double tap) the card. It goes at once when it has only one place to go and one way to land there.
4. **Use Buttons**: Click the buttons in the dock (if visible to your player) to perform custom actions you've defined. Some actions start by clicking a card instead (see "Picking cards for an action").
5. **Hint**: Click `Hint` in the dock to see one thing you can do now (a move or a button), highlighted for a few seconds.

### Picking cards for an action

Some actions ask you to pick cards first (see "Player Actions" in the builder part).

- **Start**: cards that can start an action glow (unless the action's first pick has "Show what can be picked" off). Click one: it is picked, raised and outlined, with a number showing the order. A button that asks for cards starts the picking when you press it.
- **Banner**: the banner over the table shows the action's name and the prompt. Click more cards (or a cell) as the action asks.
- **Take one back**: click a picked card again. When a pick takes exactly one card, clicking another card that fits replaces it.
- **Refused cards**: a card that doesn't fit is refused with a short note in the banner.
- **Stop**: **Cancel** in the dock, the `Esc` key, or a click on the empty table stops the picking. Nothing happened in the game: picking is private until the action is done.
- **Which one?**: when a card can start several things (two actions, or an action and a hand move), a small menu at the card asks which.
- **Double click**: two quick clicks or taps on the same card start a double-click action. While exactly one card is picked, the double-click actions of that card also show as buttons in the dock.
- **Done**: the action finishes by itself when its last pick is full (and every pick has its minimum), or when its Ready when holds. Otherwise a confirm button (named after the action) shows as soon as every pick has its minimum, and you press it. If the action always asks to confirm, you always press it.
- **Keys**: on a computer, some games have keys. You see each one on its button or in the cell it taps, dimmed while it does nothing. Holding a key down counts as one press. Keys do nothing while you type or while a window is open.
- **In the Library**: in Chkobba you click a card of your hand, then the table cards it takes; when they add up the capture happens by itself. Double click a hand card to throw it on the table. In Hearts, to pass, click 3 cards of your hand and press **Pass 3 cards**.

### Your Own Look

- The palette button in the top bar switches the theme: `Felt Lounge`, `Arcade Night` or `Paper`.
- `Cards, table & sound…` in the same menu opens your own choices.
- **Theme**, **Table** and **Card face**: pick your own, or leave `Game's choice`: what the game was made with.
- **Card speed** and **Reduce motion**: how fast cards move on your screen, or cards that are simply there without moving.
- **Show the card I point at fully**: in a hand, row or column of overlapping cards, the card under your mouse is drawn over its neighbours so you see all of it (off unless you switch it on; the cards still react where they always did).
- **Zoom the card I rest on or hold** is on until you switch it off; its slider says how long the mouse rests first.
- **Card back**: `Game's choice` shows the back the game was made with, which for a deck with its own design (Mau, Chkobba, In Sync) is that deck's own back. Pick one of the five backs and every face-down card at your table shows it instead, in every game. Only you see your pick.
- **Cell names on the table**: `Always` (inside an empty cell, next to a cell that holds cards), `Empty cells only` or `Off`. Where the table shows no name, pointing at the cell with a mouse does.
- **Sounds**: cards sliding and landing, a pile being shuffled, your turn, buttons, messages, a move that isn't allowed and the end of a game. A switch and a volume.
- **Music**: one quiet tune that plays while you are at a table. Off until you switch it on; it has its own volume. A game with music of its own asks you in the lobby whether to play it; the note button beside the sound button (on a phone in the ⋮ menu) or the switch changes your mind at any time.
- **The speaker button** in the top bar mutes sounds and music at once and keeps your choices.
- Your choices are saved on this browser and win over the game's look. `Use the game's look` clears them.

---

## Ending the Game

- **Usual ending**: a Condition rule (e.g. a player has no cards left) runs **End Game** with a win card ("Player 1 wins!"). Buttons and moves stop, and the host gets `Play again` on the win card, which starts over from the saved game: the win card closes, every card flies back to the starting pile (only a picture: no rule sees it), then Game Start runs. Restart in the Host box does the same.
- **On the screen**: at the end confetti fills the whole screen of those who won, and the others see a calm light. End Game decides it by **Who won**; its option `On the screen` can make it `Fireworks`, `A calm light` for everybody, or `Nothing`. A game that doesn't say who won shows nothing.
- **Restart**: the host can start over at any time from the `Host` box.
- **Change options**: in a game with options the host also gets `Change options` on the win card: it goes back to the lobby to choose them again before the next game.
- **Leave**: the `Leave` button in the top bar takes you out of the room. When the host leaves, the room closes for everybody.
- **Your seat**: when you leave during a game, your seat is kept: join again and you play on.

---

## Notes

1. **Constraints on Moves**: Without Move Permissions, anyone can move any card by hand at any time and players rely on agreeing on the rules. Turn on Move Permissions to have the game check every hand move (buttons are limited with "Available When").
2. **Inner Rules**: an inner rule is checked where its rule's list reaches it, after the steps above it.
3. **Rules that start each other**: when a rule changes what another rule (or itself) watches, they can keep starting each other. The Checks page names such chains: a warning when nothing along the way can stop them, a tip when a condition ends them (the dealer draws while under 17). A game that still runs more than 1000 steps in a row is stopped, and the host is told which rules kept going. When nothing along the way can stop a chain and it hangs on a choice or a yes/no variable, the engine tries it itself before anyone plays: it sets that variable to each value the rule waits for and runs the rules. A loop it really runs into is an **error** ("As soon as Phase is P1_Attack, Rule 5 starts itself forever"); a chain that ends at every value says nothing.
4. **Mark as safe**: the checker's guesses (a loop it couldn't try, two inner rules that may both run) have a **Mark as safe** button on the Checks page. A finding marked safe moves, greyed, into its group's **Marked safe** fold and no longer counts in the top bar; **Not safe** brings it back. The mark is saved with the game and lasts while the finding reads the same, so a renumbered rule shows it again. Errors can't be marked safe.
5. **Duplicate Actions Execution**: Actions listed in your rules all run, even identical ones; only automatic re-triggers are not queued twice.
6. **Game Continuity**: The game is tied to players, not users. If a player leaves, a bot or another person can take the seat, and the game goes on.

---

## Additional Notes

- **Game Customization**: CGE offers extensive customization for multiplayer games but does not enforce specific game rules. Players must adhere to agreed-upon rules to ensure fair play.
- **Flexible Player Count**: You can create games for any number of players (up to 6), making CGE suitable for various card game types.
- **Feedback and Suggestions**: If you have ideas for new features or improvements, consider reaching out to the CGE development team.

---

Enjoy building and playing your custom multiplayer games with CGE!
