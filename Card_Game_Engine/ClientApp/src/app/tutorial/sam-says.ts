import type {Choice, Talk, Tell} from './chapter';

/**
 * v0.63: everything Sam says, in one place. Short and plain: one or two small sentences, so they can be read at a glance and
 * by somebody who learns English too. {name} is the player, {mine} and {his} the cards on the table (chapter.ts, Step.say).
 */

const talks = (...pages: Talk[]): readonly Talk[] => pages;
const tells = (...lines: Tell[]): readonly Tell[] => lines;

/** Said in any chapter. */
export const COMMON = {
  friend: 'my friend',
  apply: 'Good. Apply keeps it.',
  applyFirst: 'Wait, this page has something new. Apply keeps it.',
  broken: 'Hey, something we made is gone! Shall I put it back?',
  putBack: 'Put it back',
  takeBack: 'Take me back',
  wandered: 'Look around as long as you like! We go on where the light is.',
  /** (Sent back for the second time: what to press there, and what then.) */
  plain: 'Once more, slowly! First press “{way}”.', plainThen: 'Then press “{then}”.', plainAnswer: 'Then answer my question.',
  helpless: 'Hm. My button doesn’t work now. Never mind, we go on!',
  covered: 'There is something in front of it.',
  listOpen: 'The list is still open.',
  closeList: 'Close the list',
  nextPage: 'We go on to the next page.',
  toBuilder: 'Back to the builder. Press Build.',
  save: 'Save & play brings our game to the table.',
  toTable: 'The game is on the table. Come!',
  newTable: 'The game is different now. Save & play brings it to the table.',
  oldTable: 'This is still the old game. Our new one is in the builder.',
  otherTable: 'This is another way to play. We pick the right one before a game starts: back to the builder!',
  otherWay: 'We go on with “{way}”. Its button is up there.',
  startFirst: 'The game has to start first.',
  wrongChair: 'Hihi, that is not your chair. Play as, Player 1!',
  myChair: 'Hihi, now you sit on MY chair. Yours is Player 1!',
  hisChair: 'Not that chair. Mine! Play as, Player 2.',
  /** Something was pressed that doesn't fit now. (The lines take turns.) */
  notNow: {
    first: 'Not now, first {first}!',
    light: 'Not now, first where the light is!',
    list: ['Not now, first what stands on our list!', 'That is not on our list, hihi.'],
    talking: ['Wait, I’m still talking!', 'Hey, listen first!'],
    question: 'First my question!',
    myTurn: 'Wait, now it is my turn!',
    finished: ['No, no, that one is finished!', 'Leave it, it is good as it is!'],
    deck: 'Not that one! The deck lies there.',
    button: 'Hey! That is MY button!',
    chair: 'Hey! That is MY chair!',
    herChair: 'That is the chair of Mia. Yours is Player 1!',
  },
  press: 'Press',
  look: 'Look here:',
  next: 'Next',
  go: 'Go on',
  skip: 'Skip',
  readMore: 'Read more in the guide',
  check: 'Check my work',
  hint: 'Give me a hint',
  /** (They take turns: one after every hint.) */
  better: ['Yes! What comes next?', 'That’s it. Go on!', 'Better and better.', 'See? You can do it.', 'Right! And now?', 'Good. One more thing.'],
  checkAgain: 'That looks good! Let me check it once more.',
  /** What he speaks of stands in a card that is closed. */
  openFirst: 'First open {card}: click on it.',
  idea: 'Give me an idea',
  back: 'Back',
  backTo: 'One step back',
  /** (A card that lies there can't be taken back.) */
  roundAgain: 'Nobody can take a card back from the table. So we begin this round again, with the same cards!',
  doIt: 'Do it for me',
  part: 'Do this part again',
  partAsk: 'We go back to the part “{part}”. The game is then as it was, and we make it once more. Shall we?',
  partYes: 'Yes, once more', partNo: 'No',
  /** He comes back to a chapter that has changed since. */
  anew: 'Hello again, {name}! I changed a few things in this chapter while you were away, so we begin it once more.',
  startAgain: 'Start the chapter again',
  stop: 'Stop here',
  stay: 'Go on',
  leaving: 'You leave already? Chapters you finished stay finished.',
  sound: 'Sam’s voice and sounds',
  soundOn: 'Let me hear Sam',
  soundOff: 'Sam, be quiet',
  nameAsked: 'Your name',
  /** (Under it, before he goes on: told.ts.) */
  nameSeen: 'The maker of this app sees this name and how far you come.',
  whatWeKeep: 'What we keep',
  link: 'Paste the link here',
  giveLink: 'Give Sam the link',
  wrongLink: 'I ran there, but that is not your table! Press Invite, and paste what it gives you.',
  chapter: 'Chapter {chapter}: {title}',
  close: 'Stop or start again',
};

/** Said when the player comes through a step a second time. */
export const AGAIN = {sit: 'Your chair again, please!', start: 'And start once more!', you: 'You first, once more!', sam: 'And me, once more!', seat: 'your seat'};

/** "Do you want me to give it a name?" There is no choice, really. */
const nameIt: readonly Choice[] = [
  {label: 'Yes, please', right: true, say: 'My favourite job!', mood: 'laugh'},
  {label: 'No', right: true, say: 'Too late, I am writing already!', mood: 'laugh'},
];
/** `big` and `other`: the player wrote the name a little differently ({letter}: the one it begins with). */
export const NAMING = {choices: nameIt, big: 'With a big {letter} it looks like the others. May I?', other: 'I write it like the others: {name}. May I?'};

/** What can be wrong in a rule (chapters/rule-check.ts). `say`: Sam checked it. `hint`: what to do next. */
export const RULE_SAYS = {
  none: {say: 'There is no rule yet. I looked everywhere!', hint: 'Start with New rule.'},
  emptyRule: {say: 'There is one more rule, and it is empty. Take it away.', hint: 'The empty rule can go.'},
  secondRule: {say: 'I see two rules for this. Then two cards fly! One is enough.', hint: 'One of the two rules can go.'},
  noWhen: {say: 'Your rule has no When. It waits and waits, and nothing ever starts it.', hint: 'Press When. That is what starts the rule.'},
  whenOpen: {say: 'There is a When, but it is still empty.', hint: 'Open the list after When, and pick “{button}”.'},
  atStart: {say: 'This happens when the game starts, not when somebody presses the button.', hint: 'Open the list after When, and pick “{button}”.'},
  /** (Of any task that asks for one rule.) */
  oneRule: {say: 'I see one rule too many. We build only one now.', hint: 'The other rule can go.'},
  pickOption: 'Open that list, and pick {option}.',
  pickStep: 'Open the list after Do, and pick {step}.',
  extraWhen: {say: 'Two Whens? One is enough. Take the other one away.', hint: 'The second When can go.'},
  extraDo: {say: 'There is one Do too many. It isn’t on our list.', hint: 'This Do can go.'},
  emptyDo: {say: 'One Do is still empty. Fill it, or take it away.', hint: 'This Do is empty. It can go.'},
  extraIf: {say: 'There is one If too many.', hint: 'This If can go.'},
  secondWhen: {say: 'Two Whens? The button is enough. Take the other one away.', hint: 'The second When can go.'},
  noDo: {say: 'I press the button… and nothing happens. Your rule has no Do.', hint: 'Press Do. That is what happens then.'},
  doOpen: {say: 'There is a Do, but it is still empty.', hint: 'Open the list after Do, and pick Move Cards.'},
  shuffles: {say: 'Now the deck is mixed very well. But no card moves!', hint: 'Open the list after Do, and pick Move Cards.'},
  otherStep: {say: 'That is not a move.', hint: 'Open the list after Do, and pick Move Cards.'},
  secondDo: {say: 'That is one Do too many. One move is enough.', hint: 'The other Do can go.'},
  /** (What a step always needs comes with it. Before + Option was handed out there is no other way to get it back.) */
  comesBack: 'Take this step away, and make it once more. Then it has all it needs.',
  noFrom: {say: 'A card moves, good. But from where?', hint: 'Press + Option. We say from where the card comes.'},
  fromOpen: {say: 'There is an option without a name.', hint: 'Open that list, and pick From Position.'},
  fromEmpty: {say: 'From Position is empty. From where does the card come?', hint: 'The deck lies on cell {deck}. Press the grid and click it, or write {deck}.'},
  fromWrong: {say: 'You take a card from cell {cell}. But the deck lies on cell {deck}!', hint: 'The deck lies on cell {deck}. Press the grid and click it, or write {deck}.'},
  backwards: {say: 'That is backwards! The card goes from the place into the deck.', hint: 'From the deck, cell {deck}, to cell {to}.'},
  noTo: {say: 'The card leaves the deck… and where does it land?', hint: 'Press + Option again. We say where the card goes.'},
  toOpen: {say: 'There is an option without a name.', hint: 'Open that list, and pick To Position.'},
  toEmpty: {say: 'To Position is empty. Where does the card land?', hint: 'The card goes to cell {to}. Press the grid and click it, or write {to}.'},
  odd: {say: 'I can’t read “{typed}”. Write only the number of the cell.', hint: 'Only the number: {cell}.'},
  optionOpen: {say: 'One option is still empty. Fill it, or take it away.', hint: 'This option is empty. The × beside it takes it away.'},
  count: {say: 'That moves more than one card. We play one card at a time!', hint: 'One card is enough. Write 1.'},
};

/** Chapter 1: A table for two. */
export const ONE = {
  parts: {table: 'The table', cards: 'The cards', button: 'Your button', first: 'Your first card'},
  hello: talks(
    {title: "Hi! I'm Sam.", say: "I'm a card, and I'm bored. How nice that you are here! And who are you?", mood: 'laugh'},
  ),
  theme: {
    say: 'First of all, {name}: you should feel at home here. How shall it all look? The painter’s palette up there shows you.',
    pick: 'Three looks! Press one, and see how it feels.',
    looks: {
      'Felt Lounge': 'Felt Lounge: dark and cosy, like a card club late at night.',
      'Arcade Night': 'Arcade Night! All these lights. I feel like a video game.',
      'Paper': 'Paper: bright and clean. And I am a card, so I feel at home!',
    } as Record<string, string>,
    more: 'Do you want to see another one? The same button.',
    next: 'I like this one',
    yours: 'Then we take it! Only you see this look. And you can change it any time, with the same button.',
    go: 'Go on',
  },
  today: talks(
    {
      title: 'Our game: High Card', say: 'Shall we make a card game? A real one, for you and me! You play a card, I play a card. The higher one wins. That is all!', picture: {kind: 'cards', cards: ['9♥', 'Q♠']},
    },
    {
      title: 'Today', say: 'At the end of this chapter you sit at your own table and play your first card.', picture: {
        kind: 'list', lines: [
          {icon: 'people', say: 'A seat for you and one for me'}, {icon: 'grid_on', say: 'A table with places for the cards'},
          {icon: 'touch_app', say: 'A button that plays a card'},
        ],
      },
    },
  ),
  players: {
    tells: tells(
      {at: 'menu:players', say: 'This is the builder: here games are made. Each page is for one thing. This one is Players, everybody who can sit at the table.'},
      {at: 'players.role:0', say: 'Each line is one seat. Role is its name. You are Player 1.'},
      {at: 'players.remove', say: 'The bin takes a line away. You will see it on many pages.'},
    ),
  },
  addMe: {
    say: 'You are alone, {name}. That is a sad card game! Add me.',
    apply: 'Player 2, that is me! Apply keeps what you changed on a page.',
    many: 'Who are all these people? Only you and me!',
  },
  size: {
    go: 'You have a seat, I have a seat. Now we need a table. Look, a new page in the menu: Board!',
    talk: talks({
      title: 'The Board', say: 'This is the table, seen from above. Every square is a cell: a place for cards. And every cell has a number.', more: 'board.size',
      picture: {kind: 'board', cols: 3, rows: 3, cells: {}},
    }),
    say: '45 cells? For two cards? Minus makes it smaller, plus makes it bigger. We want 3 wide and 3 high.',
    smaller: 'Smaller…',
    small: 'Too small! I need a place to sit.',
  },
  secrets: talks({
    title: 'Your place and mine', say: 'Your card goes to cell 7, in front of you. Mine goes to cell 1. And a hidden card is only fun when nobody else can look! So we say who sees which cell.',
    picture: {kind: 'board', cols: 3, rows: 3, cells: {1: {say: 'Sam', whose: 'his'}, 7: {say: 'You', whose: 'mine'}}},
    about: ['board.tool:Who sees it', 'board.seen'], more: 'board.seen',
  }),
  mine: {
    say: 'I put a tool there for you: Who sees it. Take it, and then the colour of Player 1. That is you.',
    cell: 'Now cell 7. Only you see what lies there.',
  },
  his: {
    say: 'Now me: the colour of Player 2.',
    cell: 'Cell 1, please. That one is mine.',
  },
  cards: {
    go: 'A nice table. But no cards! The next page is new too: Deck.',
    talk: talks({
      title: 'The Deck', say: 'All cards of the game are on this page. When a game starts, they lie on top of each other.', picture: {kind: 'cards', cards: ['back', 'A♠', 'K♥', '2♣']}, more: 'deck.decks',
    }),
    say: 'A deck without cards. Very funny. Decks has some that are ready.',
    use: '52 cards, ace to king. Take these!',
    some: 'Some cards are missing. We need all 52.',
  },
  deck: {
    go: 'What a nice pile! But where does it lie on the table? Back to the Board!',
    talk: talks(
      {
        title: 'Every deck has to start somewhere!', say: 'Look for the small word “Deck” on the board. When a game starts, all 52 cards lie there. In the middle of the table! The corner is better: cell 0.',
        picture: {kind: 'board', cols: 3, rows: 3, cells: {0: {say: 'Deck?', whose: 'nobody'}, 1: {say: 'Sam', whose: 'his'}, 7: {say: 'You', whose: 'mine'}}},
      },
      {
        title: 'You do it, I check', say: 'Pick is new: click a cell with it, and beside the board you see “Deck starts here”. The rest you know already! When you think it is right, let me check it. No idea? Ask for a hint. Nothing can break!',
        mood: 'laugh', about: ['board.tool:Pick', 'board.picked', 'board.deck-here'], more: 'board.tool:Pick',
        picture: {kind: 'list', lines: [{icon: 'fact_check', say: 'Check my work: what is right, and what is not'}, {icon: 'lightbulb', say: 'Give me a hint: the next thing to press'}]},
      },
    ),
    say: 'This time you do it alone, {name}!',
    lines: [{word: 'Deck', say: 'it starts in the corner, on cell 0'}, {word: 'Who sees it', say: 'nobody may look into it'}],
    good: 'Perfect! The deck lies in its corner, and nobody can peek.',
    place: {
      mine: 'The deck lies on YOUR place. All the cards for you? No, no!', his: 'The deck lies on my place. All the cards for me! I like it… but no.',
      middle: 'The deck still lies in the middle of the table. It is in our way!', other: 'The deck lies on cell {cell} now. We want it in the corner, on cell 0.',
      tool: 'Take Pick. With it you click a cell.', cell: 'Now click cell 0, the corner.', here: 'Beside the board it says “Deck starts here”. Press it!',
    },
    seen: {
      everyone: 'Everybody can look into the deck! Where is the fun?', mine: 'Now you can look into the deck, and I can’t. That is cheating!',
      his: 'Now only I can look into the deck. Thank you! But that isn’t fair.',
      tool: 'Take Who sees it, like before.', who: 'Who may see the cards of the deck? No Players!', cell: 'And now click cell 0.',
    },
  },
  button: {
    go: 'Cards: done! Now you need something to press. That page is called Player actions.',
    talk: talks({
      title: 'Player actions', say: 'What can a player do? Every button that somebody can press at the table is made here. One line, one button. The first line waits for you already!', more: 'buttons.add',
    }),
  },
  fields: {
    tells: tells(
      {at: 'buttons.name', say: 'Name: what stands on the button.'},
      {at: 'buttons.description', say: 'Description: the small help, when the mouse waits on the button. For us it is a note.'},
      {at: 'buttons.visible-to', say: 'Visible to: who has this button. Player 1 is picked already. So it is only yours!'},
      {at: 'buttons.add', say: 'Add an action: one more line, one more button. Today you need only one.'},
    ),
    say: 'Shall I write the name and the description? I have nice handwriting.',
    fill: 'Yes, write it',
    description: 'Plays the top card of the deck',
    apply: 'A button, just for you. Apply keeps it.',
  },
  rule: {
    go: 'Your button does nothing yet. What happens when you press it? Rules say that!',
    talk: talks(
      {
        title: 'A rule has two parts', say: 'When: what starts it.\nDo: what happens then. Like this one:', picture: {kind: 'rule', when: 'it rains', does: 'open the umbrella'},
        about: ['rules.add-when', 'rules.add-do', 'rules.trigger', 'rules.step'], more: 'rules.add',
      },
      {
        title: 'A Do has options', say: 'A move needs to know from where, and to where. You say which cells: every cell has a number. You make the rule, I check it!',
        picture: {kind: 'rule', when: 'the button is pressed', does: 'Move Cards · From … · To …'},
        about: ['rules.setting', 'rules.value', 'rules.remove-step', 'rules.delete', 'rules.name', 'rules.add'],
      },
    ),
    say: 'Your turn, {name}! Make this rule:',
    lines: [
      {word: 'When', say: 'your button “Play a card” is pressed'},
      {word: 'Do', say: 'move a card from the deck (cell 0) to your place (cell 7)'},
    ],
    grid: 'See? The engine is already helping you: it puts in what this step always needs. Press the grid and click the cell. Or write its number, as you like.',
    good: 'Perfect! You press, and a card comes to you.',
    name: 'Do you want me to give our rule a name?',
    otherButton: 'That is not your button.',
    lands: {
      0: 'From the deck into the deck. Nice trick! But nobody sees a card move.',
      1: 'That is my place! Thank you for the card, but yours goes to cell 7.',
      other: 'Your card goes to cell {cell}. Nobody sits there!',
    },
  },
  sit: {
    go: 'That is a game! Do you want to try it? I put a button up there for you: Save & play.',
    say: 'Before a game starts, everybody takes a seat. Sit down, {name}!',
  },
  start: {say: 'Player 2, that is my seat. But I’m not here yet… Start anyway, and I watch you.', again: 'Start anyway, once more!'},
  first: {say: 'Your table, your button. Play your first card!', again: 'Your card, once more!'},
  look: {
    say: 'The {mine}! Your button, your rule, your card. It works!', ace: 'An ace! What a start! And it is your button, your rule, your card. It works!', next: 'Finish the chapter',
  },
  end: '{name}, you made that yourself! But you play alone. Next time I come to your table. You have to let me in!',
};

/** Chapter 2: Sam joins. */
export const JOINS = {
  parts: {comes: 'Sam comes in', button: 'Sam’s button', seats: 'Where we sit'},
  hello: talks({
    title: 'Today I come to you', say: 'Last time I only watched. Today I sit at your table, and we both play a card.', mood: 'laugh', picture: {
      kind: 'list', lines: [
        {icon: 'link', say: 'You let me in, and give me a chair'}, {icon: 'touch_app', say: 'I get a button of my own'}, {icon: 'visibility', say: 'You look at the table through my eyes'},
      ],
    },
  }),
  sit: {go: 'First we go to your table. Save & play!', say: 'Take your seat, {name}. I’m on my way.'},
  invite: {
    say: 'Knock, knock! I’m outside. Press Invite: it copies the link to your table. In a real game your friends come in with it. Today only I do!',
    again: 'Knock, knock! It’s me again. Press Invite, please.',
    give: 'You have the link now. Paste it here for me (Ctrl + V). Or press the button, then I take it.',
  },
  chair: {
    say: 'Here I am! But I stand. You are the host, so you give the chairs: press Seat players.', again: 'Where is my chair? Seat players, please!',
    list: 'Here is everybody in the room. Open the list beside my name.',
    seat: 'Player 2, please!',
    save: 'Thank you! Now Save & Apply.',
  },
  start: {
    tells: tells({at: 'table.players', say: 'What a nice chair. And look what I brought: this list says who sits where.'}),
    say: 'Now we are two. Start the game!', again: 'Ahh, my chair. Now start!',
  },
  you: {say: 'You first, {name}!'},
  nothing: {
    say: 'My turn! Hm… You have a button. And me? I have nothing to press! You made it only for yourself.',
    next: 'Oh. Sorry, Sam!',
  },
  button: {
    go: 'Let’s make a button for me. Press Build.',
    page: 'My button is almost like yours. Player actions!',
    say: 'Make one like yours for me. I gave you something for that: Duplicate, it makes a copy.',
    lines: [
      {word: 'Copy', say: 'a second button, like yours'},
      {word: 'Visible to', say: 'only Player 2 (that is me)'},
    ],
    good: 'My own button!',
    name: 'Both have the same name now. Do you want me to give mine a new one?',
    description: 'Sam plays the top card of the deck',
    apply: 'Yours and mine. Apply keeps them.',
    none: {say: 'I still have no button.', hint: 'Duplicate makes a copy of yours.'},
    same: {say: 'Two buttons, and both are yours! Greedy…', hint: 'In the new one, open Visible to. Pick Player 2, and take Player 1 out.'},
    both: {say: 'Now you can press my button too. No, no! Only me.', hint: 'Open Visible to again, and take Player 1 out.'},
    open: {say: 'Nobody is picked, so nobody can press it.', hint: 'Open Visible to, and pick Player 2.'},
    many: {say: 'So many buttons! One for you, one for me. Take the others away.', hint: 'The bin takes a button away.'},
  },
  rule: {
    tells: tells({at: 'rules.duplicate:0', say: 'My button needs a rule too. I brought Duplicate to this page as well: it copies a rule, and then you change the copy.'}),
    say: 'Make my rule! New rule, or a copy of yours. You know how it goes.',
    lines: [
      {word: 'When', say: 'my button “Sam plays” is pressed'},
      {word: 'Do', say: 'move a card from the deck (cell 0) to my place (cell 1)'},
    ],
    good: 'Now I can play too!',
    name: 'And this rule? Shall I write a name for it?',
    otherButton: 'This one starts when YOU press. I want to press my own button!',
    lands: {
      0: 'From the deck into the deck. I’m still without a card!',
      7: 'That is your place! Two cards for you, none for me. Mine goes to cell 1.',
      other: 'My card goes to cell {cell}. I’m not sitting there!',
    },
  },
  again: {go: 'I can’t wait. Save & play!', say: 'Our chairs are still warm. Start!'},
  youAgain: {say: 'You first, {name}.'},
  sam: {say: 'And now… I press my own button!'},
  own: {say: 'You can’t see my card. So I tell you what it is: a king! A big, beautiful king.', next: 'Is that true?'},
  playAs: {
    say: 'You don’t believe me? Then sit on my chair for a moment! I gave you the Host panel. In Play as, pick Player 2.',
    more: 'You are the host, so you can look from every seat.',
  },
  caught: {
    say: 'Oh. Now you see what I see: the back of your card, and mine. Yes, yes, it is only {a-his}. But a king in my heart!',
    king: 'Now you see what I see: the back of your card, and mine. A king! I never lie. Well… not today.',
    next: 'Haha, Sam!',
  },
  odd: {
    say: 'And look where my card lies. Up there! I have to stretch every time. My poor arms.',
    next: 'That looks odd',
  },
  boxes: {say: 'And what are all those empty boxes? Nobody ever lies there!', next: 'You are right'},
  back: {say: 'We repair all of that. First go back to your own chair: Play as, Player 1.'},
  perspective: {
    go: 'It is about how I look at the table. Press Build.',
    page: 'Then the page Players. There my seat is.',
    say: 'Player 2, that is me. I sit at the Top.',
    tells: tells({at: 'players.perspective:1', say: 'I helped you a little: a new column! Perspective is the side a player looks from. We both sit at the Bottom now. No wonder!'}),
    apply: 'You at the bottom, me at the top. Like at a real table! Apply keeps it.',
    mine: 'And now you sit at the top? One of us at the Bottom, that is you.',
  },
  open: {
    go: 'And one more thing. When both cards lie there, everybody should see them. Board!',
    say: 'We never know who has the higher card. No more secrets! Take Who sees it, and then All Players.',
    all: 'All Players: everybody sees these cards.',
    cells: 'Your cell and my cell.',
  },
  unused: {
    tells: tells({at: 'board.tool:Not used', say: 'And the empty boxes? One more tool for you: Not used. A cell with this mark is not on the table any more.'}),
    say: 'Clean up our table! Click the cells that nobody needs, or hold the mouse button and draw over them.',
    lines: [{word: 'Not used', say: 'the six cells where nobody ever lies'}, {word: 'Still there', say: 'the deck, your place and my place'}],
    good: 'Perfect! Now only what we need is on the table.',
    none: 'I still see all the empty boxes!', some: 'Good! But I still see {count} empty boxes.', one: 'Almost! Only cell {cell} is still there.',
    tool: 'Take Not used.', hint: 'Click the cells that light up. Nobody ever lies there.',
    mine: {say: 'You took YOUR place away! Where will your card lie?', hint: 'Click cell 7 again, and your place is back.'},
    his: {say: 'Hey, my place is gone! Do you want to play alone?', hint: 'Click cell 1 again, and my place is back.'},
  },
  last: {go: 'Ready? Save & play!', say: 'Start! No more secrets, and a clean table.'},
  youLast: {say: 'You first, {name}!'},
  samLast: {say: 'And my card is…'},
  both: {say: 'Your {mine}, my {his}. Now we both see both!', next: 'And your arms?'},
  playAsLast: {say: 'Look for yourself! Play as, Player 2.'},
  better: {say: 'Ahh. My card lies in front of me, and yours is up there. That is a chair with a view!', next: 'Finish the chapter'},
  end: 'A game for two, {name}! But psst… what happens when you press your button twice? I would never do that. Or would I?',
};

/** What can be wrong with the Usable of a button (chapters/usable.ts), by the player who has it. `more`: said when he is asked again. */
export const USABLE_SAYS: Readonly<Record<number, Readonly<Record<string, { say: string, hint: string }>>>> = {
  [-1]: {
    empty: {say: 'Usable is still empty in your line. So your button always works.', hint: 'Click into Usable, in the line of your button “Play a card”.'},
    word: {say: 'I don’t know “{word}”. The word is cards, and then the number of the cell in brackets.', hint: 'It begins with cards(7). That counts the cards on cell 7.'},
    unfinished: {say: 'That is not a whole question yet.', hint: 'First how many cards lie there, then =, then the number.'},
    other: {say: 'That counts the cards on MY place. Yours is cell 7!', hint: 'Your place is cell 7. So the number in the brackets is 7.'},
    backwards: {say: 'That is backwards! Now your button works only when a card lies there already.', hint: 'Your place has to be empty. How many cards lie there then?'},
    wrong: {say: 'That asks something else. We want to know whether cell 7 is empty.', hint: 'Count the cards on cell 7. It has to be 0.'},
    more: {say: '', hint: 'Write: cards(7) = 0'},
  },
  [-2]: {
    empty: {say: 'Usable is still empty in my line. I can play all day, hihi!', hint: 'In the line of my button “Sam plays”: click into Usable. It is like yours, but with my place.'},
    word: {say: 'I don’t know “{word}”. The word is cards, and then the number of the cell in brackets.', hint: 'It begins like yours: cards, and then my cell in brackets.'},
    unfinished: {say: 'That is not a whole question yet.', hint: 'First how many cards lie there, then =, then the number.'},
    other: {say: 'That counts the cards on YOUR place. Mine is cell 1!', hint: 'My place is cell 1. So the number in the brackets is 1.'},
    backwards: {say: 'Backwards! Now my button works only when I have a card already.', hint: 'My place has to be empty. How many cards lie there then?'},
    wrong: {say: 'That asks something else. We want to know whether cell 1 is empty.', hint: 'Count the cards on cell 1. It has to be 0.'},
    more: {say: '', hint: 'Write: cards(1) = 0'},
  },
};

/** What can be wrong with a line of the page Move permissions (chapters/permissions.ts). By player: the player's own line, and Sam's. */
type Told = { readonly say: string, readonly hint: string };
/** What Sam finds wrong, and what to do next. */
type Finds = Readonly<Record<'say' | 'hint', string>>;
type By<T> = Readonly<Record<number, T>>;
export const LINE_SAYS = {
  open: {say: 'The door is open again! Now everybody may do what no line speaks of.', hint: 'Press Deny every move.'},
  none: {
    [-1]: {say: 'There is no line yet. So you may not move one single card!', hint: 'Press Add Line.'},
    [-2]: {say: 'I look for my line. There is none! So I sit here and watch you play.', hint: 'Copy your line: the small copy button beside it.'},
  } as By<Told>,
  many: {say: 'One line too many! Nobody needs that one, it only gets in the way.', hint: 'It can go: the bin beside it.'},
  deny: {say: 'The line says Deny. But everything is denied already! We want to allow something.', hint: 'Open Effect, and pick Allow.'},
  players: {
    [-1]: {
      everyone: {say: 'Nobody is picked, and that means everyone. Then I may take cards out of YOUR hand, hihi!', hint: 'Open Players, and pick Player 1. That is you.'},
      both: {say: 'It is for both of us. Then I may play your cards too! That is not a good idea.', hint: 'Open Players, and click Player 2 once more, so that only Player 1 is left.'},
      other: {say: 'The line is for Player 2. That is me! Thank you, but it should be yours.', hint: 'Open Players. Take Player 2 away, and pick Player 1.'},
    },
    [-2]: {
      everyone: {say: 'Nobody is picked, and that means everyone. You too!', hint: 'Open Players, and pick Player 2. That is me.'},
      both: {say: 'It is for both of us. But this line is only mine!', hint: 'Open Players, and click Player 1 once more, so that only Player 2 is left.'},
      other: {say: 'The copy is still for you, Player 1. And I am Player 2!', hint: 'Open Players. Pick Player 2, and click Player 1 once more, so that it goes away.'},
    },
  } as By<Readonly<Record<string, Told>>>,
  take: {say: 'One may take a card there, but not put it down again. How tiring!', hint: 'Open Moving, and pick Taking from or putting onto.'},
  drop: {say: 'One may put a card down there, but not take one. From where, then?', hint: 'Open Moving, and pick Taking from or putting onto.'},
  cells: {
    [-1]: {
      every: {say: 'No cell is picked, and that means every cell. Then you can take the whole deck!', hint: 'Press the button under Cells, and click 7 and 8 on the small board.'},
      hand: {say: 'You may put a card on your place. But you may not take it out of your hand!', hint: 'Your hand is cell 8. Press the button under Cells, and click it.'},
      place: {say: 'You may take a card out of your hand. But where to? Your place is missing.', hint: 'Your place is cell 7. Press the button under Cells, and click it.'},
      extra: {say: 'Cell {cell} is not yours! You need only your hand and your place.', hint: 'Click it once more on the small board, and it is gone.'},
    },
    [-2]: {
      every: {say: 'No cell is picked, and that means every cell. Even your hand! I like it, but no.', hint: 'Press the button under Cells, and click 1 and 2 on the small board.'},
      copied: {say: 'Those are your cells. If I may move YOUR cards, I play them all at once, hihi!', hint: 'On the small board click 7 and 8 once more, so they are gone. And then 1 and 2.'},
      hand: {say: 'I may put a card on my place. But I may not take it out of my hand!', hint: 'My hand is cell 2. Press the button under Cells, and click it.'},
      place: {say: 'I may take a card out of my hand. But where to? My place is missing.', hint: 'My place is cell 1. Press the button under Cells, and click it.'},
      extra: {say: 'Cell {cell} is not mine! I need only my hand and my place.', hint: 'Click it once more on the small board, and it is gone.'},
    },
  } as By<Readonly<Record<string, Told>>>,
  when: {
    any: {
      bracket: {say: 'A bracket is missing! They always come in two: one opens, and one closes.', hint: 'Look at every bracket. After the number of a cell there has to be a )'},
      word: {say: 'I don’t know “{word}”. The word is cards, and then the number of the cell in brackets.', hint: 'cards(7) counts the cards on your place, and cards(1) those on mine.'},
      unfinished: {say: 'That is not a whole question yet.', hint: 'First how many cards lie there, then =, then the number.'},
    } as Readonly<Record<string, Told>>,
    [-1]: {
      empty: {say: 'There is no question in it, so it counts always. Then you can put down one card after the other!', hint: 'Click into Only when. Your place has to be empty: how many cards lie on cell 7 then?'},
      other: {say: 'That asks for MY place. Yours is cell 7!', hint: 'Your place is cell 7. So the number in the brackets is 7.'},
      backwards: {say: 'That is backwards! Now you may play only when a card lies there already.', hint: 'Your place has to be empty. How many cards lie there then?'},
      wrong: {say: 'I tried it with many tables. It is not right yet.', hint: 'Count the cards on cell 7. It has to be 0.'},
      more: {say: '', hint: 'Write: cards(7) = 0'},
    },
    [-2]: {
      empty: {say: 'There is no question in it, so I may play whenever I like. That was the trouble!', hint: 'Click into Only when. Two things: my place is empty, and your card lies there.'},
      copied: {say: 'That is still your question. Now I may play only as long as you did NOT play. Hihi, me first again!', hint: 'My place is cell 1, and it has to be empty. And on yours, cell 7, lies one card.'},
      early: {say: 'One card a round, good. But I still don’t have to wait for you!', hint: 'Write the word and behind it. Then the second question: does one card lie on cell 7?'},
      often: {say: 'I wait for you, good. But then I put down two cards, or three!', hint: 'The word and, and one more question: is my place, cell 1, still empty?'},
      or: {say: 'With “or” one of the two is enough for me. Both have to be true!', hint: 'Write and instead of or.'},
      wrong: {say: 'I tried it with many tables. It is not right yet.', hint: 'My place, cell 1, has 0 cards. And yours, cell 7, has 1.'},
      more: {say: '', hint: 'Write: cards(1) = 0 and cards(7) = 1'},
    },
  } as By<Readonly<Record<string, Told>>> & { readonly any: Readonly<Record<string, Told>> },
};

/** Chapter 3: No cheating! */
export const CHEATING = {
  parts: {mix: 'The shuffle', mine: 'Your button', his: 'Sam’s button'},
  hello: talks({
    title: 'One more round?', say: 'Hello {name}! My new chair is wonderful. Do you remember our last round? Let’s play again. This time I win for sure!', mood: 'laugh',
    picture: {kind: 'cards', cards: ['back', 'back']},
  }),
  coming: 'Wait for me!',
  sit: {go: 'To the table! Save & play.', say: 'Your chair is free, {name}. Sit down!'},
  start: {say: 'We both sit. Start!'},
  you: {say: 'You first, {name}!'},
  sam: {say: 'My turn…'},
  why: {
    say: 'Your {mine}, my {his}. Hm. In our game the cards always come in the same order. Do you know why?',
    same: 'Again the ace? And again my 2! It is the same as last time. Do you know why?',
    choices: [
      {label: 'Magic!', say: 'I’m a card, I know everything about magic. No, it’s not magic.', mood: 'laugh'},
      {label: 'Nobody shuffled', right: true},
      {label: 'You did it, Sam', say: 'Me? I only sit here and look beautiful!', mood: 'wow'},
    ] as readonly Choice[],
  },
  mix: {
    go: 'Exactly! Nobody shuffled the deck. We make a rule for that. Press Build.',
    way: 'Rules are on the page Rules.',
    talk: talks({
      title: 'A rule that starts by itself', say: 'You know the When of a button. There are others too! Game Start is the moment when the game begins. Nobody has to press anything.',
      picture: {kind: 'rule', when: 'the game starts', does: 'shuffle the deck'}, more: 'rules.add-when',
    }),
    say: 'New rule, {name}! You know how it goes: When, and Do.',
    lines: [{word: 'When', say: 'the game starts'}, {word: 'Do', say: 'shuffle the deck (cell 0)'}],
    good: 'Now nobody knows which card comes. Not even me!',
    name: 'Shall I write its name?',
    when: {
      missing: {say: 'Your rule has no When. Nothing ever starts it.', hint: 'Press When. That is what starts the rule.'},
      open: {say: 'There is a When, but it is still empty.', hint: 'Open the list after When, and pick Game Start.'},
      other: {say: 'This one waits for a button. But the deck should be shuffled before anybody plays!', hint: ''},
    },
    missing: {say: 'The game starts… and nothing happens. Your rule has no Do.', hint: 'Press Do. That is what happens then.'},
    moves: {say: 'That moves a card. We want to shuffle them!', hint: 'Open the list after Do, and pick Shuffle Deck.'},
    noPlace: {say: 'Shuffle, yes! But where are the cards?', hint: 'Press + Option. We say where the cards lie.'},
    empty: {say: 'At Positions is empty. Where do the cards lie?', hint: 'The deck lies on cell 0. Press the grid and click it, or write: 0'},
    wrong: {say: 'The deck doesn’t lie there!', hint: 'The deck lies on cell 0. Press the grid and click it, or write: 0'},
  },
  startMixed: {go: 'And now? Save & play!', say: 'Start! What comes this time?'},
  youMixed: {say: 'Not the ace, please, not the ace…'},
  twice: {say: 'The {mine}! Psst, {name}… nobody is looking. Press your button once more!', again: 'Psst… and once more!', faster: 'You repaired your button already? You are faster than me!'},
  hey: {say: 'Hey! Two cards? That is cheating!', next: 'But you said it!'},
  formula: {
    go: 'Yes, yes. But the game let you do it! Your button has to learn when to stop. Press Build.',
    way: 'Buttons are on the page Player actions.',
    talk: talks(
      {
        title: 'When may you press?', say: 'Your button always works. That is the problem! It should work only while your place is empty. After your card it sleeps.',
        picture: {kind: 'rule', words: ['While', 'Then'], when: 'your place is empty', does: 'the button works'},
      },
      {
        title: 'Say it with numbers', say: 'The game doesn’t know the word “empty”. But it can count very well! Your place is cell 7. So we ask it, in three small pieces:',
        picture: {kind: 'formula', parts: [{code: 'cards(7)', say: 'how many cards lie on cell 7'}, {code: '=', say: 'is that the same as'}, {code: '0', say: 'zero, no card at all?'}]},
      },
      {
        title: 'That is a formula', say: 'Put together, it is one question. The game answers yes or no. Yes: your button works. No: it sleeps.',
        picture: {kind: 'formula', parts: [{code: 'cards(7) = 0', say: 'Is there no card on cell 7?'}]}, more: 'buttons.usable',
      },
    ),
    say: 'Let’s try it in our heads. One card lies on cell 7. What does the game answer to cards(7) = 0?',
    choices: [
      {label: 'Yes', say: 'Count again! One card lies there. And 1 is not 0.', mood: 'think'},
      {label: 'No', right: true},
    ] as readonly Choice[],
  },
  usable: {
    tells: tells({at: 'buttons.usable:0', say: 'Right: 1 is not 0, so the button sleeps. And here is the field for it: Usable. While it is empty, a button always works.'}),
    handsOff: 'Hands off! MY button is fine. Really!',
    say: 'Write our formula into Usable, in the line of your button.',
    lines: [{word: 'Usable', say: 'cards(7) = 0, for “Play a card”'}],
    good: 'One card, and then it sleeps!',
    apply: 'One card, and then it sleeps! Apply keeps it.',
  },
  startHonest: {go: 'Let’s see whether it really sleeps. Save & play!', say: 'Start!'},
  youHonest: {say: 'One card for you, {name}.'},
  sleeps: {say: 'Look, your button is grey. It sleeps! Go on, try to press it.', next: 'It really sleeps'},
  samTwice: {say: 'Good. Now me…', hm: 'Only {a-his}? Hm, hm, hm…', faster: 'What? You repaired MY button already? You are faster than me!'},
  hihi: {say: 'And one more! Now I have {a-his}. Hihi, you only repaired YOUR button!', next: 'Sam!!'},
  usableHis: {
    go: 'All right, all right. Mine has to sleep too. But this time you write it alone! Press Build.',
    way: 'My button is on Player actions too.',
    say: 'You know the formula of your button. How does it go for mine?',
    lines: [{word: 'Usable', say: '“Sam plays” works only while no card lies on my place (cell 1)'}],
    good: 'Oh no. Now I have to be honest too!',
    apply: 'Oh no. Now I have to be honest too! Apply.',
  },
  startFair: {go: 'One more round, a fair one. Save & play!', say: 'Start!'},
  youFair: {say: 'Your card, {name}.'},
  samFair: {say: 'And mine. Only one, I promise!'},
  fair: {say: 'One card for you, one for me. And both buttons sleep!', next: 'Finish the chapter'},
  end: 'Nobody can cheat in your game any more, {name}. Not even me! But… who won? The game didn’t say a word. Next time we teach it to count.',
};

type Said = Readonly<Record<string, { say: string, hint: string, more?: string }>>;

/** What can be wrong with the variables (chapters/points.ts). */
export const VARIABLE_SAYS: Readonly<Record<string, Said>> = {
  Score: {
    none: {say: 'There is no variable yet.', hint: 'Press Add Variable.'},
    'no-name': {say: 'It has no name yet. How should we call it?', hint: 'Click into Name. Write: Score'},
    name: {say: 'It has a name already, but we want to call it Score.', hint: 'Click into Name. Write: Score'},
    whose: {say: 'Now we both share one number. But I want points of my own!', hint: 'Open Belongs to, and pick Each player.'},
    start: {say: 'Somebody starts with points already? We both start with nothing!', hint: 'Click into Starting value. Write: 0'},
    many: {say: 'I see two new variables. One is enough.', hint: 'The bin takes a variable away.'},
  },
  Round: {
    none: {say: 'I only see Score. Round is not there yet.', hint: 'Press Add Variable.'},
    'no-name': {say: 'It has no name yet.', hint: 'Click into Name. Write: Round'},
    name: {say: 'It has a name already, but we want to call it Round.', hint: 'Click into Name. Write: Round'},
    whose: {say: 'We both play the same round! So there is only one number, for the whole game.', hint: 'Open Belongs to, and pick Game.'},
    start: {say: 'What is the first round called? Round 1!', hint: 'Click into Starting value. Write: 1'},
    many: {say: 'I see two new variables. One is enough.', hint: 'The bin takes a variable away.'},
  },
  Place: {
    none: {say: 'I see Score and Round. Place is not there yet.', hint: 'Press Add Variable.'},
    'no-name': {say: 'It has no name yet.', hint: 'Click into Name. Write: Place'},
    name: {say: 'It has a name already, but we want to call it Place.', hint: 'Click into Name. Write: Place'},
    whose: {say: 'Now there is only one place for all of us. Then all our cards lie in one pile!', hint: 'Open Belongs to, and pick Each player.'},
    start: {say: 'Let it start with 0. The right numbers come soon, from a rule.', hint: 'Click into Starting value. Write: 0'},
    many: {say: 'I see two new variables. One is enough.', hint: 'The bin takes a variable away.'},
  },
};

/** What can be wrong with who sees the points. */
export const SEEN_SAYS = {
  nobody: {say: 'Nobody is picked there. So nobody sees the points!', hint: 'Open the list, and pick Everyone.'},
  owner: {say: 'Now everybody sees only their own points. But I want to see yours too!', hint: 'Open the list, and pick Everyone.'},
  some: {say: 'Not everybody can see the points yet.', hint: 'Open the list, and pick Everyone.'},
};

const ME = -1, SAM = -2, MIA = -3;

/** What can be wrong in the rules about points, rounds and the end (chapters/points.ts). */
export const POINTS_SAY = {
  when: {
    missing: {say: 'Your new rule has no When. Nothing ever starts it.', hint: 'Press When.'},
    open: {say: 'There is a When, but it is still empty.', hint: 'Open the list after When, and pick Condition.'},
    other: {say: 'This starts at another moment. We want to look when both cards are there.', hint: ''},
  },
  bothThere: {
    none: {say: 'A Condition, good! But which one?', hint: 'Press + Option. There we write our formula.'},
    empty: {say: 'The Condition is still empty.', hint: 'Two questions, and the word “and” between them. The first one: is there one card on cell 7?', more: 'Write: cards(7) = 1 and cards(1) = 1'},
    word: {say: 'I don’t know “{word}”.', hint: 'You need only cards(7), cards(1), = and the word and.'},
    unfinished: {say: 'Something is missing there. A question has two sides and a sign between them.', hint: 'Two whole questions, and the word “and” between them.'},
    mine: {say: 'You only look at your own place. And my card?', hint: 'There is a second question: is there one card on cell 1? The word “and” comes between them.'},
    his: {say: 'You only look at my place. And your card?', hint: 'There is a second question: is there one card on cell 7? The word “and” comes between them.'},
    or: {say: 'With “or”, one card is enough. We need both!', hint: 'The small word in the middle is “and”.'},
    wrong: {say: 'I tried it with cards and without. It is not yes at the right moment.', hint: 'It should be yes when one card lies on cell 7, and also one on cell 1.'},
    more: {say: '', hint: 'Write: cards(7) = 1 and cards(1) = 1'},
  } as Said,
  noIf: {
    [ME]: {say: 'Both cards are there… and nobody looks who is higher. We need an If.', hint: 'Press If (inner rule).'},
    [SAM]: {say: 'You get points when you are higher. And I get nothing? One more If, please!', hint: 'Copy your If: the small copy button beside it. Then you change what is different.'},
  } as Readonly<Record<number, { say: string, hint: string }>>,
  noCondition: {say: 'Your If has no question yet. Then it never runs.', hint: 'Press Condition, inside the If.'},
  conditionOpen: {say: 'The question of your If is still empty.', hint: 'Open the list, and pick Condition.'},
  higher: {
    [ME]: {
      none: {say: 'A Condition, good! But what does it ask?', hint: 'Press + Option inside the If. There we write the question.'},
      empty: {say: 'The Condition of your If is still empty.', hint: 'Your card first, then >, then my card.', more: 'Write: cell(7).top.rank > cell(1).top.rank'},
      word: {say: 'I don’t know “{word}”. A card on a cell goes like this: cell(7).top.rank', hint: 'cell(7).top.rank is your card, and cell(1).top.rank is mine.'},
      unfinished: {say: 'Something is missing there. We compare two cards!', hint: 'Your card first, then >, then my card.'},
      lower: {say: 'The other way round! Now the lower card gets the point.', hint: 'Yours has to be bigger: your card, then >, then my card.'},
      same: {say: 'Almost! But when both are the same, you get a point too.', hint: 'Only the > sign, without =.'},
      wrong: {say: 'I tried it with a few cards. The point doesn’t go to the higher one.', hint: 'cell(7).top.rank is your card, and cell(1).top.rank is mine.'},
      more: {say: '', hint: 'Write: cell(7).top.rank > cell(1).top.rank'},
    },
    [SAM]: {
      none: {say: 'A Condition, good! But what does it ask?', hint: 'Press + Option inside the If. There we write the question.'},
      empty: {say: 'The Condition of my If is still empty.', hint: 'Now my card comes first, then >, then yours.', more: 'Write: cell(1).top.rank > cell(7).top.rank'},
      word: {say: 'I don’t know “{word}”. A card on a cell goes like this: cell(1).top.rank', hint: 'cell(1).top.rank is my card, and cell(7).top.rank is yours.'},
      unfinished: {say: 'Something is missing there. We compare two cards!', hint: 'My card first, then >, then yours.'},
      lower: {say: 'That still asks whether YOUR card is higher. This If is mine!', hint: 'Turn it round: my card first, then >, then yours.'},
      same: {say: 'Almost! But when both are the same, I get a point too. I like it, but it isn’t fair.', hint: 'Only the > sign, without =.'},
      wrong: {say: 'I tried it with a few cards. The point doesn’t go to the higher one.', hint: 'cell(1).top.rank is my card, and cell(7).top.rank is yours.'},
      more: {say: '', hint: 'Write: cell(1).top.rank > cell(7).top.rank'},
    },
  } as Readonly<Record<number, Said>>,
  noPoint: {say: 'The question is good. But when the answer is yes, nothing happens!', hint: 'Press Do, inside this If.'},
  noPointYet: {say: 'Something happens, but nobody gets a point.', hint: ''},
  noVariable: (name: string) => ({say: 'It adds something. But to what?', hint: `Press + Option. We say that it is ${name}.`}),
  whichVariable: (name: string) => ({say: 'The Variable is still empty.', hint: `Open the list beside Variable, and pick ${name}.`}),
  otherVariable: (name: string) => ({say: `That is not ${name}!`, hint: `Open the list beside Variable, and pick ${name}.`}),
  noPlayers: {
    [ME]: {say: 'Now we BOTH get a point, every time! Only you should get this one.', hint: 'Press + Option. We say who gets the point: For players.'},
    [SAM]: {say: 'Now we BOTH get a point, every time! Only I should get this one.', hint: 'Press + Option. We say who gets the point: For players.'},
  } as Readonly<Record<number, { say: string, hint: string }>>,
  everybody: {
    [ME]: {say: 'For players is still empty. Who gets the point?', hint: 'Open the list beside For players, and pick Player 1. That is you.'},
    [SAM]: {say: 'For players is still empty. Who gets the point?', hint: 'Open the list beside For players, and pick Player 2. That is me.'},
  } as Readonly<Record<number, { say: string, hint: string }>>,
  both: {
    [ME]: {say: 'We both get a point there. Only you!', hint: 'Open For players, and take Player 2 out.'},
    [SAM]: {say: 'We both get a point there. Only me!', hint: 'Open For players, and take Player 1 out.'},
  } as Readonly<Record<number, { say: string, hint: string }>>,
  otherPlayer: {
    [ME]: {say: 'Your card is higher, and somebody else gets the point? That is not fair!', hint: 'Open For players. Pick Player 1, that is you, and take Player 2 out.'},
    [SAM]: {say: 'MY card is higher, and YOU get the point? No, no, no!', hint: 'Open For players. Pick Player 2, that is me, and take Player 1 out.'},
  } as Readonly<Record<number, { say: string, hint: string }>>,
  amount: {say: 'One at a time is enough!', hint: 'Write: 1'},
  noAmount: {say: 'And how many points? Let’s say it: 1.', hint: 'Press + Option, and pick Amount. That is how many points.'},
  emptyAmount: {say: 'Amount is still empty. How many points?', hint: 'Write: 1'},
  noPause: {say: 'The cards fly away at once, and nobody sees who was higher. First a Pause!', hint: 'Press Do, at the end of our rule.'},
  noSeconds: {say: 'It waits, but only for one second. That is too short for my old eyes.', hint: 'Press + Option. We say how many seconds.'},
  seconds: {say: 'How many seconds shall it wait?', hint: 'Write: 2'},
  otherSeconds: {say: 'Let’s take 2 seconds. Not too short, not too long.', hint: 'Write: 2'},
  backMine: {
    missing: {say: 'Your card still lies on your place. So your button sleeps for ever.', hint: 'Press Do, at the end of our rule.'},
    noFrom: {say: 'A card goes back. But from where?', hint: 'Press + Option. We say from where the card comes.'},
    from: {say: 'Your card lies on cell 7.', hint: 'From your place. Write: 7'},
  },
  backHis: {
    missing: {say: 'And my card? It still lies on my place.', hint: 'Copy the Do that moves your card: the small copy button beside it. Then only the 7 changes.'},
    noFrom: {say: 'A card goes back. But from where?', hint: 'Press + Option. We say from where the card comes.'},
    from: {say: 'My card lies on cell 1.', hint: 'From my place. Write: 1'},
  },
  noTo: {say: 'The card leaves its place. And where does it land?', hint: 'Press + Option. We say where the card goes.'},
  toDeck: {say: 'It should go back to the deck.', hint: 'The deck lies on cell 0. Press the grid and click it, or write: 0'},
  noShuffle: {say: 'Our two cards lie on top of the deck now. Next round we would get the same ones!', hint: 'Press Do, at the end of our rule.'},
  shuffleWhere: {say: 'Shuffle, yes! But where are the cards?', hint: 'Press + Option. We say where the cards lie.'},
  shuffleDeck: {say: 'The deck lies on cell 0.', hint: 'Press the grid and click cell 0, or write: 0'},
  noRound: {say: 'A new round begins, but Round still says the old number.', hint: 'Press Do, at the end of our rule.'},
  order: {
    pause: {say: 'First the cards go away, and then it waits. The other way round! Pull the Pause up, before them.', hint: 'Take the Pause at its dots, and pull it up, before the cards go back.'},
    points: {say: 'The cards are gone before we look who is higher! The Ifs come first.', hint: 'Take this step at its dots, and pull it down, below the Ifs.'},
    mix: {say: 'It shuffles, and then our two cards come on top. Now everybody knows them!', hint: 'Take Shuffle Deck at its dots, and pull it down, below the two moves.'},
  },
  win: {
    when: {
      missing: {say: 'Your new rule has no When.', hint: 'Press When.'},
      open: {say: 'There is a When, but it is still empty.', hint: 'Open the list after When, and pick Variable.'},
      other: {say: 'That is another moment. We want to look at the points.', hint: ''},
    },
    noVariable: {say: 'It looks at a variable. But at which one?', hint: 'Press + Option. We say that it is Score.'},
    noNumber: {say: 'Now the game is over after the very first point! We want to play up to 3.', hint: 'Press + Option. We say which number.'},
    number: {say: 'Equal To is still empty. How many points do you need?', hint: 'Write: 3'},
    otherNumber: {say: 'We said 3 points!', hint: 'Write: 3'},
    noEnd: {say: 'Somebody has 3 points… and nothing happens.', hint: 'Press Do.'},
    who: {say: 'The game is over. And who won? It doesn’t say!', hint: 'Beside Who won?, open the list and pick Players.'},
    winner: {say: 'Players, good. But which one?', hint: 'The one whose Score just changed.', more: 'Write: changed'},
    formula: 'Press the small ƒ in the box. Then we can write a word there instead of picking one.',
    always: {say: 'Now always the same player wins, whoever has 3 points!', hint: 'We need the one whose Score just changed.', more: 'Write: changed'},
    otherWinner: {say: 'That is not the word. We need the player whose Score just changed.', hint: 'The word is changed.', more: 'Write: changed'},
  },
};

/** Chapter 4: Who won? */
export const WON = {
  parts: {score: 'The points', rule: 'The rule', round: 'The first point', seen: 'Who sees the points?'},
  hello: talks({
    title: 'Who won?', say: 'Hello {name}! Last time you had the 10, and I had the 8. You know who won. I know it too, sadly. But the game doesn’t! Today it learns to count points.', picture: {kind: 'cards', cards: ['10♠', '8♦']},
  }),
  features: {
    go: 'I added something for you! Look, down there in the menu: More features.',
    tells: tells({at: 'features.feature:variables', say: 'Features are extra tools. A game gets only those that it needs. And here is your first one: Variables!', missed: 'You are faster than me! It is on already. That was a feature: an extra tool, and a game gets only those that it needs.'}),
    say: 'Switch it on yourself, {name}. It is a big moment!',
  },
  addScore: {
    go: 'There is a new page in the menu: Variables.',
    talk: talks(
      {
        title: 'Variables', say: 'A variable is something the game remembers. It has a name, and there is a number in it. Like the points that you write on a piece of paper.',
        picture: {kind: 'list', lines: [{icon: 'edit_note', say: 'Score: 0'}, {icon: 'edit_note', say: 'Round: 1'}]}, more: 'variables.add',
      },
      {
        title: 'There are three kinds', say: 'A variable belongs to the game, to a player, or to a card. Points belong to a player: you have yours, and I have mine. Card variables come later!',
        picture: {kind: 'list', lines: [{icon: 'public', say: 'Game: one number for everybody'}, {icon: 'person', say: 'Each player: everybody has their own'}, {icon: 'style', say: 'Each card: later, I promise'}]},
      },
    ),
    say: 'Now our points. Add a variable!', again: 'Our variable is gone. Add it once more!',
  },
  score: {
    tells: tells(
      {at: 'variables.name', say: 'Name: how we call it. Rules find it by this name.'},
      {at: 'variables.belongs-to', say: 'Belongs to: the whole game, or each player. (What belongs to a card lives on another page. Later!)'},
      {at: 'variables.start', say: 'Starting value: the number in it when a game begins.'},
    ),
    say: 'Make our points out of it!',
    lines: [{word: 'Name', say: 'Score'}, {word: 'Belongs to', say: 'each player'}, {word: 'Starting value', say: '0'}],
    good: 'We both have a Score now!',
    apply: 'We both have a Score now! Apply keeps it.',
  },
  when: {
    go: 'And who writes the points down? A rule does that!',
    talk: talks(
      {
        title: 'When do we look?', say: 'No button this time! We look when both cards are on the table. There is a When for that, and it is called Condition: it starts when a formula becomes true.',
        picture: {kind: 'rule', when: 'both cards are on the table', does: 'look who is higher'},
      },
      {
        title: 'Two questions in one', say: 'You know how to ask whether a card lies on a cell. Now we ask about two cells. The small word “and” means: both answers have to be yes.',
        picture: {kind: 'formula', parts: [{code: 'cards(7) = 1', say: 'one card on your place'}, {code: 'and', say: 'and also'}, {code: 'cards(1) = 1', say: 'one card on my place'}]}, more: 'rules.add-when',
      },
    ),
    say: 'We make a new rule. First only its When!',
    lines: [{word: 'When', say: 'Condition: cards(7) = 1 and cards(1) = 1'}],
    good: 'Now the rule wakes up when both cards are there.',
  },
  mine: {
    talk: talks(
      {
        title: 'Now an If', say: 'Both cards are there, so now we look at them. An If is a small rule inside your rule. It asks something, and only when the answer is yes, it does something.',
        picture: {kind: 'rule', words: ['If', 'Do'], when: 'your card is higher', does: '1 point for you'},
      },
      {
        title: 'How high is a card?', say: 'Every card has a rank: the ace is 1, the 2 is 2, up to the king: 13. We find it in three small steps, with dots between them:',
        picture: {kind: 'formula', parts: [{code: 'cell(7)', say: 'your place'}, {code: '.top', say: 'the card on top'}, {code: '.rank', say: 'how high it is'}]},
      },
      {
        title: 'Which one is higher?', say: 'My card goes the same way, only on cell 1. And the sign > between them says “is bigger than”.',
        picture: {kind: 'formula', parts: [{code: 'cell(7).top.rank', say: 'your card'}, {code: '>', say: 'is bigger than'}, {code: 'cell(1).top.rank', say: 'my card'}]}, about: ['rules.add-if'], more: 'rules.add-if',
      },
    ),
    say: 'Put an If into the new rule. In it: a Condition, and a Do.',
    lines: [{word: 'If', say: 'your card is higher: cell(7).top.rank > cell(1).top.rank'}, {word: 'Do', say: 'Add To Variable: Score, for Player 1, Amount 1'}],
    extra: 'And here is something extra: + Option! With it you say more about a step: For players is who gets the points, Amount is how many. The × takes one out again.',
    good: 'A point for you when your card is higher!',
  },
  his: {
    copy: 'And when my card is higher? I want points too! This small button copies your whole If. Then you only change what is different.',
    say: 'Now an If for me. A copy of yours, or a new one.',
    lines: [{word: 'If', say: 'my card is higher than yours'}, {word: 'Do', say: 'Add To Variable: Score, for me (Player 2)'}],
    good: 'Fair! The higher card gets the point.',
    name: 'And the names? The rule needs one, and each If too. I have ideas!',
  },
  amount: {say: 'Did you know? This option says: default is 1. So it adds 1 by itself. Every option with a default is optional: you can take it out, or leave it.', next: 'Good to know'},
  start: {go: 'Now we play for points! Save & play.', say: 'Start! The higher card gets a point.'},
  you: {say: 'You first, {name}!'},
  sam: {say: 'Drumroll…'},
  hidden: {
    his: 'The {his} beats the {mine}. A point for me! … You don’t see it? Hihi, I hid the points. I thought I would lose.',
    mine: 'The {mine} beats the {his}. A point for you! … You don’t see it? Hihi, I hid the points. I thought I would lose.',
    same: 'Both the same, so nobody gets a point. But look: you see no points at all! Hihi, I hid them. I thought I would lose.',
    next: 'Sam!!',
  },
  see: {
    go: 'All right, all right, I show you where. Press Build, and then Variables.', way: 'Score lives on the page Variables.',
    tells: tells({at: 'variables.seen-by', say: 'Here it is: Who can see it. I took everybody out while you were busy with your rule. Hihi!'}),
    say: 'Show our points again, {name}!',
    lines: [{word: 'Who can see it', say: 'Everyone'}],
    good: 'Caught! Now everybody sees the points.',
    apply: 'Caught! Now everybody sees the points. Apply keeps it.',
  },
  startSeen: {go: 'And one more round, with points that we can see! Save & play.', say: 'Start! Now look at the list of players: our points stand there.'},
  youSeen: {say: 'Your card, {name}!'},
  samSeen: {say: 'And mine…'},
  point: {
    his: 'The {his} beats the {mine}. A point for ME! Do you see it beside my name?', mine: 'The {mine} beats the {his}. A point for you! Do you see it beside your name?', same: 'Both the same! Nobody gets a point.',
    next: 'And now?',
  },
  stuck: {say: 'The next round! Hm… The cards still lie there, and both buttons sleep. We are stuck!', next: 'Finish the chapter'},
  end: 'The game can count, {name}! But after one round it stops. Next time the cards go back by themselves, and whoever gets 3 points first, wins.',
};

/** Chapter 5: First to three. */
export const THREE = {
  parts: {round: 'The rounds', back: 'The cards go back', win: 'Three points', match: 'The match'},
  hello: talks({
    title: 'Round after round', say: 'One round is over so fast! Today the game goes on by itself, {name}. At the end somebody wins. Me, I think.', mood: 'laugh',
    picture: {kind: 'list', lines: [{icon: 'undo', say: 'The cards go back to the deck'}, {icon: 'repeat', say: 'The rounds are counted'}, {icon: 'emoji_events', say: 'First to 3 points wins'}]},
  }),
  round: {
    go: 'First something more to remember: which round is it? You know the page: Variables.',
    say: 'One more variable, {name}. You know how it goes!',
    lines: [{word: 'Name', say: 'Round'}, {word: 'Belongs to', say: 'the game: there is one round for both of us'}, {word: 'Starting value', say: '1'}],
    good: 'Round 1, here we come!',
    apply: 'Round 1, here we come! Apply keeps it.',
  },
  back: {
    go: 'Now our rule “Who gets the point?” goes on. Rules!',
    talk: talks({
      title: 'What comes after the point?', say: 'A rule does its steps from top to bottom. First the two Ifs give the point. Then Pause waits a little, so we can look at the cards. And then both cards go back to the deck.',
      about: ['rules.copy-step'], picture: {kind: 'list', lines: [{icon: 'star', say: 'The two Ifs: who gets the point?'}, {icon: 'hourglass_bottom', say: 'Pause: wait a little'}, {icon: 'undo', say: 'Two moves: the cards go back'}]}, more: 'rules.add-do',
    }),
    say: 'Three more Dos, at the end of “Who gets the point?”. A Do has a copy button now too!',
    lines: [{word: 'Do', say: 'Pause, 2 seconds'}, {word: 'Do', say: 'move your card back: from cell 7 to cell 0'}, {word: 'Do', say: 'move my card back: from cell 1 to cell 0'}],
    good: 'The table is empty again!',
  },
  next: {
    say: 'Two more Dos, and the next round can begin:',
    lines: [{word: 'Do', say: 'shuffle the deck (cell 0)'}, {word: 'Do', say: 'Add To Variable: Round'}],
    good: 'And again, and again, and again!',
  },
  win: {
    talk: talks(
      {
        title: 'And when does it stop?', say: 'Somebody has 3 points: then the game is over! There is a When for that too. It is called Variable, and it looks at a number that changes.',
        picture: {kind: 'rule', when: 'a Score is 3', does: 'End Game'},
      },
      {
        title: 'Who is it?', say: 'The rule has to know who won. The one who just got a point! For that player this rule has a word: changed. The small ƒ in the box lets you write it.',
        picture: {kind: 'formula', parts: [{code: 'changed', say: 'the player whose Score just changed'}]}, about: ['rules.formula'], more: 'rules.who-won',
      },
    ),
    say: 'One more new rule, and our game is a real game!',
    lines: [{word: 'When', say: 'Variable: Score, Equal To 3'}, {word: 'Do', say: 'End Game. Who won? Players: changed'}],
    good: 'Now there is something to win!',
    name: 'Shall I write a name for it?',
  },
  start: {go: 'It is done! Save & play!', say: 'Here we go. Start!'},
  hidden: {say: 'Which round is it? I can’t see it! Did you hide it?', choices: [{label: 'I show it', right: true}, {label: 'It stays a secret', to: 'panels'}] as Choice[]},
  showRound: {
    go: 'Good! Press Build, and then Variables.', way: 'Round lives on the page Variables.',
    say: 'Show me the round, {name}!',
    lines: [{word: 'Who can see it', say: 'Everyone'}],
    good: 'Now we all know which round it is.',
    apply: 'Now we all know which round it is. Apply keeps it.',
  },
  panels: {
    say: 'Wait, I want to see the points all the time! This button puts things on the table.', tick: 'Players and Variables: take both!',
    secret: 'All right, the round is our secret! But the points I want to see all the time. This button puts things on the table.', onlyPlayers: 'Players: take that one!',
  },
  arrange: {
    tells: [{at: 'table.widget:players', say: 'There they are: our points, and which round it is!'}] as Tell[], points: 'There they are: our points!',
    say: 'But do you like where they lie? The same button has Move and resize…',
  },
  tidy: {
    tells: tells(
      {at: 'table.widget:players', say: 'Now they can move! Take a panel, and pull it where you like.'},
      {at: 'table.widget-size', say: 'Pull at its corner, and it gets bigger or smaller.'},
      {at: 'table.widget-clear', say: 'The slider makes it see-through, like glass.'},
      {at: 'table.widget-off', say: 'And the × takes it off the table. (The same button brings it back.)'},
    ),
    say: 'And now you! Put them as you like.', next: 'Done, I like it',
  },
  there: {
    tells: tells({at: 'table.panels', say: 'This is only your own table. Everybody can put it as they like.'}),
    say: 'A game can also show points on the table for everybody, on the cards themselves. That comes later, in Power cards. Now we don’t forget anything!', next: 'Let’s play!',
  },
  match: {
    say: 'You first, {name}! And remember: first to 3.',
    his: ['A point for me! I told you, today I win.', 'Me again! {his-score} for me.'],
    point: ['Hey, a point for you! {score} to {his-score}.', 'Another one? {score} to {his-score}!', 'You again! {score} to {his-score}.'],
    same: ['Two the same! And… nothing happens. Hm! Nobody told the rule what to do then.', 'The same again? Still nobody!'],
  },
  letYou: {
    say: 'You win, {score} to {his-score}! Psst… I let you win, hihi. And now a real one? Play again!', other: 'What a game! And now a real one? Play again!',
  },
  real: {
    say: 'Now I don’t know the cards either. I promise! Play as long as you like.', next: 'Finish the chapter',
    his: ['Point for Sam! {his-score} to {score}.', 'Ha! {his-score} points for me.', 'Look at that beautiful card! Mine.'],
    point: ['Point for you! {score} to {his-score}.', 'Lucky you! {score} to {his-score}.', 'Pff. {score} to {his-score}.'],
    same: ['The same! Nobody gets a point.', 'Twins! No point.'],
    won: 'You won a real game, {name}! And this time I didn’t help you.', lost: 'I won! A real game! Do you want one more?',
  },
  end: 'Look what you made, {name}: a whole game, with points, rounds and a winner. Every rule in it is yours! Next time we make it beautiful.',
};

/** Chapter 6: Make it yours. */
export const YOURS = {
  parts: {look: 'The look', words: 'The rules in words', play: 'Our own table'},
  hello: talks(
    {
      title: 'Which table is ours?', say: 'Hello {name}! Yesterday I came home late. So many tables: all green, all with the same red cards! I sat down at the wrong one, and nobody noticed.', mood: 'sad',
      picture: {kind: 'cards', cards: ['back', 'back', 'back']},
    },
    {
      title: 'Today: make it yours', say: 'Our game gets a look of its own. And we write down how it goes, for everybody who is new here.', mood: 'laugh',
      picture: {kind: 'list', lines: [{icon: 'palette', say: 'Colours, a table, and the backs of the cards'}, {icon: 'menu_book', say: 'The rules, in words for people'}]},
    },
  ),
  theme: {
    go: 'There is a new page in the menu for that: Look & sound.',
    talk: talks({
      title: 'A look for everybody', say: 'Do you remember the painter’s palette, in our first chapter? That look is only yours. What you pick on THIS page is the look of the game: everybody at our table sees it.', more: 'look.theme',
      picture: {kind: 'list', lines: [{icon: 'person', say: 'The palette: only you'}, {icon: 'groups', say: 'Look & sound: everybody at our table'}]}, about: ['look.theme'],
    }),
    tells: tells({at: 'look.preview', say: 'This small picture is our game, as the others see it. It shows at once what you pick.'}),
    say: 'First the theme, that is all the colours together. Which one fits our game?',
    same: 'That one we have already. Take one of the others!',
    nice: 'Good! A theme brings its own table too, look. Do you want to try another one?', next: 'I like this one',
    own: 'Good! Look at the small picture: so the others see it. The rest of this page still has your own colours, from the palette. Do you want to try another one?',
  },
  table: {
    say: 'And now only the table. What shall our cards lie on?',
    same: 'That is the table of the theme, we have it already. Take one of the others!',
    nice: {
      'green-felt': 'Green felt. Like in the old card clubs!', 'blue-felt': 'Blue felt! As if we play on the sea.', walnut: 'Walnut! Like the kitchen table of my grandma.', midnight: 'Midnight stage! And I am the star.',
    } as Record<string, string>,
    more: 'Or do you want to try another one?', next: 'I like this one',
  },
  back: {
    say: 'And now something very important: my back! You see it every time I lie face down. Pick a nice one.',
    same: 'That one I have on already. Take one of the others!',
    nice: {
      burgundy: 'Burgundy. A classic, like me!', 'felt-gold': 'Gold! I feel rich.', sunburst: 'A sun on my back. How warm!', slash: 'Stripes! They make me look slim.', minimal: 'Simple and elegant. That is so me!',
    } as Record<string, string>,
    more: 'Or do you want to see me in another one?', next: 'That suits you, Sam',
  },
  door: {
    go: 'Come, we show it to the others! Save & play.',
    say: 'Our own table! Oh, somebody is at the door: my grandma. “How pretty!” she says. “And how does this game go?” Hm… She sees no rules here. Nobody wrote them down!', next: 'Then we write them',
  },
  words: {
    go: 'My grandma can’t read our rules on the page Rules. They are for the game, not for people! Press Build.', way: 'There is a page for people too: How to play.',
    talk: talks({
      title: 'Words for people', say: 'What stands on this page, everybody can read at our table. Here nothing happens in the game. It only tells how it goes.', about: ['about.what', 'about.how'], more: 'about.how',
      picture: {kind: 'list', lines: [{icon: 'rule', say: 'Rules: for the game'}, {icon: 'menu_book', say: 'How to play: for people'}]},
    }),
    tells: tells(
      {at: 'about.what', say: 'What the game is: a sentence or two for somebody who never heard of it.'},
      {at: 'about.how', say: 'How to play: what you do in a round, and how you win.'},
    ),
    say: 'Shall I write it? You know my nice handwriting.', fill: 'Yes, write it',
    what: 'A small card game for two. Both play a card, and the higher card gets the point.',
    how: 'Goal:\n- Be the first with **3 points**.\n\nA round:\n- Press **Play a card**: the top card of the deck goes to your place.\n- The other player plays a card too.\n- The higher card gets the point. The ace is the lowest card, the king is the highest.\n- Both the same? Nobody gets a point.\n\nThen the cards go back, the deck is shuffled, and the next round begins.',
  },
  seen: {say: 'And here you see how it will look for them. Even with a title! A short line with “:” at the end does that.', next: 'Very nice'},
  how: {go: 'My grandma is still waiting. Save & play!', say: 'Look, there is a button now that wasn’t here before: How to play. Press it!'},
  read: {say: '“Aha!” says my grandma. “The higher card gets the point. That I can do too!” Close it when you have read it.'},
  start: {say: 'And now we play at our own table. Start!'},
  real: {
    say: 'You first, {name}! No tricks today: I don’t know the cards. Play as long as you like.', next: 'Finish the chapter',
    his: ['Point for Sam! {his-score} to {score}.', 'Did you see my new back? And my point? {his-score} to {score}!', 'Mine! {his-score} points for me.'],
    point: ['Point for you! {score} to {his-score}.', 'On such a pretty table I even like to lose. {score} to {his-score}.', 'Pff. {score} to {his-score}.'],
    same: ['The same! Nobody gets a point.', 'Twins! No point.'],
    won: 'You won, {name}! And it looked so good. One more?', lost: 'I won! My grandma saw it! One more?',
  },
  end: 'Now everybody sees whose table this is, {name}! But do you know what my grandma asked? “And what do you decide in this game?” Hm. Nothing! Only luck decides. Next time we change that.',
};

/** Chapter 7: Only luck is boring. */
export const LUCK = {
  parts: {boom: 'Boom!', hand: 'Three cards', rules: 'Your hand', play: 'You choose'},
  /** Who sees a cell. */
  paint: {
    both: 'Two colours! Now we BOTH see the cards on cell {cell}. Every colour you click is added. Click cell {cell} once more with {colour} ({player}), and {colour} is gone.',
    out: {
      [ME]: 'Oh! Now only I see cell {cell}. It was for all players, and there a click with your colour takes you OUT. Click it once more with {colour} ({player}).',
      [SAM]: 'Oh! Now only you see cell {cell}. It was for all players, and there a click with my colour takes me OUT. Click it once more with {colour} ({player}).',
    } as Readonly<Record<number, string>>,
    /** (As the page shows them: the dots beside Player 1 and Player 2.) */
    colour: {[ME]: 'orange', [SAM]: 'blue'} as Readonly<Record<number, string>>,
    tool: 'First the tool: Who sees it.', pick: {[ME]: 'Your colour: Player 1.', [SAM]: 'My colour: Player 2.'} as Readonly<Record<number, string>>,
    off: 'Click the cell with this colour once more. Then the colour goes away.',
  },
  hello: talks(
    {
      title: 'Twins', say: 'Hello {name}! Do you remember our match? You had an 8, I had an 8, and… nothing happened. So boring! My grandma fell asleep.', mood: 'sad',
      picture: {kind: 'cards', cards: ['8♠', '8♥']},
    },
    {
      title: 'What if it goes Boom?', say: 'When both cards are the same, all points explode! But my grandma likes our game as it is. So we don’t touch it: we make a second way to play it.', mood: 'laugh',
      picture: {kind: 'list', lines: [{icon: 'style', say: 'High Card, as it is'}, {icon: 'local_fire_department', say: 'High Card, with a Boom!'}]},
    },
  ),
  features: {
    go: 'I have a new feature for that. You know the page: More features!',
    tells: tells({at: 'features.feature:variants', say: 'Variants! A variant is another way to play the same game.', missed: 'You are faster than me! That was the feature Variants. A variant is another way to play the same game.'}),
    say: 'Switch it on, {name}!',
  },
  add: {
    go: 'We build it on the page Rules.',
    say: 'Look up there, something new: + Variant. Press it!', fill: 'Yes, call it Boom!', ask: 'It wants a name. I know one!',
    create: 'Now press Add. At first it is the same as our game.', again: 'Our variant is gone. Once more, please: + Variant!',
  },
  ways: tells(
    {at: 'variants.open:boom', say: 'Here it is: Boom! It is open now. Whatever we change, we change only here.'},
    {at: 'variants.open:game', say: 'And this is our game, safe and sound. My grandma can sleep well.'},
    {at: 'variants.open:boom', say: 'One secret: Boom! remembers only what is different. Everything else comes from our game. So when we change our game, Boom! changes too!'},
  ),
  boom: {
    talk: talks(
      {
        title: 'The third question', say: 'Our rule “Who gets the point?” asks: is your card higher? Is mine higher? For twins both answers are no. So it needs a third question.',
        picture: {kind: 'formula', parts: [{code: 'cell(7).top.rank', say: 'your card'}, {code: '=', say: 'is as high as'}, {code: 'cell(1).top.rank', say: 'my card'}]},
      },
      {
        title: 'And then: Boom!', say: 'Add To Variable puts something on top of our points. Now we need another Do: Set Variable. It wipes the old number away, and writes a new one. We write 0!',
        picture: {kind: 'rule', words: ['If', 'Do'], when: 'both cards are the same', does: 'every Score is 0 again'}, more: 'rules.add-do',
      },
    ),
    say: 'One more If in “Who gets the point?”. A copy of my If is the fastest way!',
    lines: [{word: 'If', say: 'both are the same: cell(7).top.rank = cell(1).top.rank'}, {word: 'Do', say: 'Set Variable: Score, Value 0, for both of us'}],
    good: 'Now I am a little bit afraid of twins.',
    name: 'Shall I write a name for the new If?', note: 'Twins: Boom!',
    noIf: {say: 'I look for an If that waits for twins. There is none yet.', hint: 'Copy my If: the small copy button beside it. Then you change what is different.'},
    same: {
      none: {say: 'A Condition, good! But what does it ask?', hint: 'Press + Option inside the If. There we write the question.'},
      empty: {say: 'The Condition of the new If is still empty.', hint: 'Your card first, then =, then my card.', more: 'Write: cell(7).top.rank = cell(1).top.rank'},
      word: {say: 'I don’t know “{word}”. A card on a cell goes like this: cell(7).top.rank', hint: 'cell(7).top.rank is your card, and cell(1).top.rank is mine.'},
      unfinished: {say: 'Something is missing there. We compare two cards!', hint: 'Your card first, then =, then my card.'},
      higher: {say: 'That still asks who is higher. This If waits for twins!', hint: 'Take the sign away, and write = there.'},
      not: {say: 'Oh no! Now it goes Boom when the cards are NOT the same. That is almost always!', hint: 'Only the sign = between the two cards.'},
      also: {say: 'It finds the twins. But it goes Boom at other cards too!', hint: 'Only the sign = between the two cards.'},
      wrong: {say: 'I tried it with a few cards. It doesn’t find the twins.', hint: 'cell(7).top.rank is your card, and cell(1).top.rank is mine.'},
      more: {say: '', hint: 'Write: cell(7).top.rank = cell(1).top.rank'},
    } as Said,
    noDo: {say: 'Twins, yes! And then nothing happens.', hint: 'Press Do, inside this If.'},
    adds: {say: 'That still adds a point. We want to write a new number!', hint: 'After Do, pick Set Variable.'},
    noVariable: {say: 'It writes a number. But where?', hint: 'Press + Option. We say that it is Score.'},
    noValue: {say: 'Which number does it write?', hint: 'Press + Option. We say the Value.'},
    value: {say: 'Value is still empty. How many points are left after a Boom?', hint: 'Write: 0'},
    otherValue: {say: 'After a Boom there is nothing left!', hint: 'Write: 0'},
    onlyMe: {say: 'Now only YOUR points explode. I like it! But it isn’t fair.', hint: 'Open For players, and pick Player 2 too.'},
    onlySam: {say: 'Hey! Now only MY points explode!', hint: 'Open For players, and pick Player 1 too.'},
    order: {say: 'The cards are gone already when it looks for twins!', hint: 'Take the new If at its dots, and pull it up, above the Pause.'},
  },
  about: {
    say: 'Everybody at the table sees these names. So our old game gets its name too, and Boom! gets a few words.', ask: 'Here they go. Shall I write them?', fill: 'Yes, write them',
    game: 'High Card', what: 'Both cards the same? Boom! All points are gone.',
  },
  start: {
    go: 'Let’s try it! Save & play.', say: 'Everything is ready for the Boom. Start!',
    tells: tells({at: 'lobby.variant:boom', say: 'Look, now our table has two ways to play! Whoever opened the table picks one, before the game starts. That is you. Boom! is picked already.'}),
  },
  twins: {
    say: 'You first, {name}! And now we wait for twins…',
    his: ['A point for me. I hold it very tight!', 'One more for me! Please, no twins now…'],
    point: ['A point for you. Enjoy it, as long as you have it!', '{score} to {his-score}. Careful, careful…'],
    same: ['Boom!'],
  },
  bang: {
    say: 'Twins! BOOM! All our points are gone, hihi! Now that is not boring. Play on, if you like!', next: 'What comes next?', over: 'The game is over, and no twins came! They are rare. Play again, if you like!',
    won: 'You won, {name}! Not even the twins could stop you. One more?', lost: 'I won! Take that, twins! One more?', again: 'A new game! Maybe the twins come this time. Play as long as you like.',
    his: ['Point for Sam! {his-score} to {score}.', 'Mine! {his-score} points for me.'], point: ['Point for you! {score} to {his-score}.', 'Pff. {score} to {his-score}.'], same: ['BOOM! All gone, once more!'],
  },
  question: {
    say: 'My grandma likes it too. But she asks again: what do YOU decide in this game, {name}?',
    choices: [
      {label: 'Which card I play', say: 'No, no. You press the button, and the deck gives you a card. Any card!', mood: 'think'},
      {label: 'Nothing at all', right: true},
      {label: 'When I press the button', say: 'Hihi, that is true! But it is the same card, sooner or later.', mood: 'laugh'},
    ] as readonly Choice[],
  },
  three: {
    go: 'Right, only luck decides. And only luck is boring! We make one more way to play. In that one you choose. Press Build.', way: 'This time we begin with the board.',
    elsewhere: 'Wait! A new variant starts with what is on the screen, and that is Boom! now. This time we want no Boom. So first open our game itself: High Card.',
    talk: talks({
      title: 'Three cards in your hand', say: 'Everybody takes three cards. You see only yours, and I see only mine. And then YOU choose which one you play!', picture: {kind: 'cards', cards: ['4♦', 'Q♠', '9♥']},
    }),
    say: 'You know how it goes: + Variant!', ask: 'And this one I call Three cards. All right?', fill: 'Yes, please', create: 'And Add!', again: 'Three cards is gone. Once more, please: + Variant!',
  },
  hands: {
    say: 'Where do we hold our cards? Two of the cells that nobody uses! Paint them with “Who sees it”, and they are back on the table.',
    lines: [{word: 'Cell 8', say: 'your hand: only you see it (Player 1)'}, {word: 'Cell 2', say: 'my hand: only I see it (Player 2)'}],
    good: 'Now we both have a hand!',
    cell: {[ME]: 'And now click cell 8, beside your place.', [SAM]: 'And now click cell 2, beside my place.'} as Readonly<Record<number, string>>,
    asleep: {[ME]: {say: 'Cell 8 is still not used. You need a hand!', hint: ''}, [SAM]: {say: 'Cell 2 is still not used. And where do I hold my cards?', hint: ''}} as Readonly<Record<number, { say: string, hint: string }>>,
    open: {[ME]: {say: 'Everybody can look into your hand!', hint: ''}, [SAM]: {say: 'Everybody can look into MY hand!', hint: ''}} as Readonly<Record<number, { say: string, hint: string }>>,
    nobody: {[ME]: {say: 'Nobody sees your cards. Not even you!', hint: ''}, [SAM]: {say: 'Nobody sees my cards. Not even me!', hint: ''}} as Readonly<Record<number, { say: string, hint: string }>>,
    other: {[ME]: {say: 'I can see your cards there! I like that. But no.', hint: ''}, [SAM]: {say: 'You can see MY cards there! That is cheating!', hint: ''}} as Readonly<Record<number, { say: string, hint: string }>>,
    awake: {say: 'Cell {cell} is back on the table too. Nobody needs it!', hint: 'Not used, and then cell {cell}.'},
  },
  fan: {
    tells: tells({at: 'board.tool:Card layout', say: 'A new tool: Card layout. It says how the cards lie on a cell. Now they lie in a pile, and you see only the one on top.'}),
    say: 'But in your hand you want to see all of them, and take any one you like. So does my hand, please!',
    lines: [{word: 'Cards lie as a', say: 'Fan, on cells 8 and 2'}, {word: 'Players may take', say: 'Any card, on cells 8 and 2'}],
    good: 'Like a real hand!',
    tool: 'First the tool: Card layout.', pick: 'Open this list, and pick Fan.', any: 'And here pick Any card.', cells: 'And now click the cell.',
    pile: {say: 'On cell {cell} the cards still lie in another way.', hint: ''}, piles: {say: 'The cards of both hands still lie in a pile.', hint: ''},
    top: {say: 'From cell {cell} one can only take the top card. Then there is nothing to choose!', hint: ''}, tops: {say: 'From both hands one can only take the top card. Then there is nothing to choose!', hint: ''},
  },
  draw: {
    go: 'Now the buttons. They play a card at once. From now on they only take one, for your hand!', way: 'Buttons are on the page Player actions.',
    talk: talks({
      title: 'How many may you take?', say: 'Three! As long as you hold fewer, your button works. Then it sleeps. You know how to count cards. New is only the sign <. It says “is smaller than”.',
      picture: {kind: 'formula', parts: [{code: 'cards(8)', say: 'how many cards are in your hand'}, {code: '<', say: 'is smaller than'}, {code: '3', say: 'three?'}]}, more: 'buttons.usable',
    }),
    say: 'So both buttons need a new Usable. Yours first!',
    lines: [{word: 'Usable', say: 'your button: cards(8) < 3'}, {word: 'Usable', say: 'my button: the same, for my hand (cell 2)'}],
    good: 'Three for you, three for me!',
    name: 'And now they need new names. They don’t play a card any more, they draw one. May I?', mine: 'Draw a card', his: 'Sam draws',
    about: {[ME]: 'Takes the top card of the deck into your hand', [SAM]: 'Sam takes the top card of the deck into his hand'} as Readonly<Record<number, string>>,
    old: {
      [ME]: {say: 'Your button still asks for your place on the table. Now it should count your hand!', hint: 'Your hand is cell 8. The button works while fewer than 3 cards are there.'},
      [SAM]: {say: 'My button still asks for my place on the table. Now it should count my hand!', hint: 'My hand is cell 2. The button works while fewer than 3 cards are there.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    empty: {say: 'Usable is empty. Then one can draw the whole deck!', hint: 'Count the cards of the hand, then <, then 3.'},
    word: {say: 'I don’t know “{word}”. The word is cards, and then the number of the cell in brackets.', hint: 'Count the cards of the hand, then <, then 3.'},
    unfinished: {say: 'That is not a whole question yet.', hint: 'Count the cards of the hand, then <, then 3.'},
    other: {
      [ME]: {say: 'That counts MY hand. Yours is cell 8!', hint: 'Your hand is cell 8. So the number in the brackets is 8.'},
      [SAM]: {say: 'That counts YOUR hand. Mine is cell 2!', hint: 'My hand is cell 2. So the number in the brackets is 2.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    backwards: {say: 'That is the wrong way round! Now it sleeps while the hand is empty.', hint: 'The open side of the sign looks at the bigger number: <'},
    four: {say: 'Almost! But with 3 cards it still works, so you get a fourth one.', hint: 'Only the sign <, without =, and then 3.'},
    fewer: {say: 'Then there are never three cards in the hand.', hint: 'It works as long as there are fewer than 3.'},
    wrong: {say: 'I tried it with many hands. It is not right yet.', hint: 'Count the cards of the hand, then <, then 3.'},
    more: {[ME]: 'Write: cards(8) < 3', [SAM]: 'Write: cards(2) < 3'} as Readonly<Record<number, string>>,
  },
  moves: {
    go: 'And where does the card fly to? The rules say that. Rules!',
    say: 'Both rules still put the card on the table. It should come into the hand! Only one number changes in each.',
    lines: [{word: 'Your rule', say: 'To Position: your hand, cell 8'}, {word: 'My rule', say: 'To Position: my hand, cell 2'}],
    good: 'Now our cards come into our hands.', name: 'The names of the rules are old now. Shall I write new ones?',
    otherButton: 'This rule waits for another button.',
    mine: {7: 'Your card still flies to your place on the table. First it should come into your hand!', 2: 'That is MY hand. Thank you! But no.', other: 'The card flies to cell {cell}. Your hand is cell 8!'} as Readonly<Record<number | 'other', string>>,
    his: {1: 'My card still flies to my place on the table. First I want to hold it in my hand!', 8: 'That is YOUR hand. My cards are mine!', other: 'The card flies to cell {cell}. My hand is cell 2!'} as Readonly<Record<number | 'other', string>>,
  },
  words: {
    go: 'One thing is missing. My grandma will ask how this one goes! You know the page: How to play.',
    say: 'Every way to play has words of its own. Open this, and I write them.', ask: 'In High Card the old words stay. Here I write new ones, yes?', fill: 'Yes, write them',
    about: 'You hold three cards, and you choose which one you play.',
    what: 'A small card game for two. You hold three cards, and you choose which one you play. The higher card gets the point.',
    how: 'Goal:\n- Be the first with **3 points**.\n\nA round:\n- Press **Draw a card** until you hold three cards. Only you see them.\n- Choose one, and put it on your place.\n- The other player does the same.\n- The higher card gets the point. The ace is the lowest card, the king is the highest.\n- Both the same? Nobody gets a point.\n\nThen both cards go back, and the deck is shuffled. The other cards stay in your hand.',
  },
  startHand: {
    go: 'And now we play with a hand! Save & play.', say: 'Three cards for everybody. Start!',
    tells: tells({at: 'lobby.variant:three-cards', say: 'Three ways to play already! But not everything needs a variant. Do we play up to 3 points, or up to 5? For small things like that a game can have options. I show you another day.'}),
  },
  take: {say: 'Take three cards, {name}. Only you see them!', again: 'Your three cards, once more!'},
  samTakes: {say: 'And I take mine. One, two, three. Don’t look!'},
  /** Where to click at the table. */
  inHand: 'a card in your hand', myPlace: 'your place',
  choose: {say: 'And now YOU choose! But who begins? Nobody told us that, so I wait for you, hihi. Click the card that you want to play.', put: 'Good choice? Now click your place, and there it lies.', again: 'Choose a card, once more!'},
  samChooses: {say: 'Hm, hm, hm… Which one do I take?'},
  why: {
    say: 'A point for you! Psst, {name}… I had a KING in my hand. And I played my 2! Why, Sam, why?', next: 'Think first, Sam!',
    his: 'A point for me! I choose very well, don’t you think?', same: 'Twins, of all cards! Nobody gets a point.',
  },
  real: {
    say: 'All right, now I think first. Draw one, choose one! Play as long as you like.', next: 'Finish the chapter', put: 'Now click your place, and there it lies.',
    his: ['Point for Sam! I thought about it for a whole second.', 'Good choice, Sam! {his-score} to {score}.', '{his-score} points for me. It is all in the head!'],
    point: ['Point for you! {score} to {his-score}. You choose well.', 'Hm. And I thought so hard! {score} to {his-score}.', 'Pff. {score} to {his-score}.'],
    same: ['The same! Nobody gets a point.', 'Twins! And no Boom, hihi.'],
    won: 'You won, {name}! And it was not only luck. One more?', lost: 'I won! With my own head! One more?',
  },
  end: 'Now you decide, {name}, and not only luck! But tell me: who says that I play only one card? And who says that I wait for you? Hihi. I think about that until next time!',
};

/** Chapter 8: Sam plays twice. */
export const TWICE = {
  parts: {trick: 'Sam’s trick', yours: 'Your line', his: 'Sam’s line', play: 'Your turn, my turn', down: 'Face down'},
  hello: talks({
    title: 'I have a trick!', say: 'Hello {name}! I thought about Three cards all night. And I found a trick! No, no, I don’t tell you. You will see it at the table. Come, we play!', mood: 'laugh',
    picture: {kind: 'cards', cards: ['back', 'back', 'back']},
  }),
  start: {go: 'Save & play, as always!', elsewhere: 'Today we play Three cards. Pick it up there!', say: 'Everybody is here? Start!'},
  take: {say: 'Take your three cards, {name}!', again: 'Your three cards, once more!'},
  samTakes: 'And I take mine. Hihihi… I know already what I do!',
  first: 'Me first! Nobody said that I have to wait.',
  two: 'Hm, {a-his}? That is not much. I take one more!',
  you: {say: 'So! Now you, {name}. Choose a card!', again: 'Choose a card, once more!', put: 'And now click your place.'},
  why: {
    say: 'And…? Nothing happens! No point for you, and none for me. Why is that?',
    choices: [
      {label: 'My card is too small', say: 'Then I would have a point! Look, I don’t.', mood: 'think'},
      {label: 'The rule waits for ONE card each', right: true, say: 'Exactly! One of yours, and one of mine. But I put down two. My trick was not so clever, hihi.', mood: 'laugh'},
      {label: 'The cards are asleep', say: 'Hihi, no. Cards never sleep. Only my grandma does, at the table.', mood: 'laugh'},
    ] as readonly Choice[],
  },
  idea: talks(
    {
      title: 'Nobody said no!', say: 'A button asks before it works, with its Usable. But a card that you move by hand asks nobody! I could even take cards out of YOUR hand. I don’t, because I am nice.', mood: 'think',
      picture: {kind: 'list', lines: [{icon: 'style', say: 'Any card'}, {icon: 'place', say: 'To any place'}, {icon: 'schedule', say: 'At any time'}]},
    },
    {
      title: 'Like a door', say: 'So we make a door. First we close it: nobody may move a card. Then we write a list: who may come in, with which cards, and when.',
      picture: {kind: 'list', lines: [{icon: 'lock', say: 'Nobody may move a card'}, {icon: 'person', say: 'But you may: one card a round'}, {icon: 'person', say: 'And I may: one, after yours'}]},
    },
  ),
  features: {
    go: 'There is a feature for that. You know the page: More features!',
    tells: tells({at: 'features.feature:permissions', say: 'Move permissions! They say who may move which cards by hand, and when. Buttons and rules work as before.', missed: 'You are faster than me! That was Move permissions. They say who may move which cards by hand, and when.'}),
    say: 'Switch it on, {name}!',
  },
  closed: {
    go: 'It has a page of its own: Move permissions.',
    tells: tells({at: 'permissions.default', say: 'Here is our door. It is wide open: Allow every move. Everybody may do everything!'}),
    say: 'Close it, please! “Deny” is a hard word for “no”.', again: 'Close the door again, please!',
  },
  addLine: {say: 'Clack, closed! Now nobody may move a card, not even you. So you get a line. Add Line!', again: 'And a line for you, once more: Add Line!'},
  yours: {
    tells: tells(
      {at: 'permissions.effect:0', say: 'A line has five boxes. Effect: does it allow something, or does it deny it?'},
      {at: 'permissions.players:0', say: 'Players: who is it for? When nobody is picked, it is for everyone.'},
      {at: 'permissions.moving:0', say: 'Moving: taking a card away there, putting one down there, or both.'},
      {at: 'permissions.cells:0', say: 'Cells: where? This button opens a small board. There you click the cells.'},
      {at: 'permissions.when:0', say: 'And Only when: a question, as in Usable. The line counts while the answer is yes.'},
    ),
    say: 'Now your line, {name}! You may play one card a round, from your hand to your place.',
    lines: [
      {word: 'Effect, Players', say: 'allow it, and only for you: Player 1'}, {word: 'Moving, Cells', say: 'taking and putting, in your hand (8) and on your place (7)'},
      {word: 'Only when', say: 'no card lies on your place yet'},
    ],
    two: 'Two lines? One is enough for now. The bin beside the other one, “Delete line”, throws it away.',
    good: 'One card a round, and only your own!',
  },
  his: {
    talk: talks({
      title: 'When is it my turn?', say: 'And me? Now I may not move one single card! I need a line too. I play after you: my place is empty, and your card lies there already. Two questions, with “and” between them.',
      picture: {kind: 'formula', parts: [{code: 'cards(1) = 0', say: 'my place is empty'}, {code: 'and', say: 'and'}, {code: 'cards(7) = 1', say: 'your card lies there'}]}, more: 'permissions.when',
    }),
    copy: 'You don’t have to write it all again. This little button makes a copy of your line!',
    say: 'Make a copy of your line. And then change in the copy what is different for me.',
    lines: [{word: 'Players', say: 'only me: Player 2'}, {word: 'Cells', say: 'my hand and my place: 2 and 1'}, {word: 'Only when', say: 'my place is empty, and your card lies there'}],
    extra: 'Look, two more boxes at the bottom! “When a card can’t be played, say”: that is what you read then. And a Note for us. I write them later!',
    good: 'So now I have to wait for you. Pff!', name: 'If one of us tries it anyway, the card shakes. Shall I write what it says then?',
    reason: {[-1]: 'Only one card a round!', [-2]: 'Wait for your turn!'} as By<string>,
    note: {[-1]: 'Player 1 plays one card a round', [-2]: 'Player 2 plays one card, after Player 1'} as By<string>,
  },
  startLines: {go: 'And now I try my trick again, hihi. Save & play!', say: 'The same game, with a door. Start!'},
  takeAgain: {say: 'Take your cards! The buttons still work, they have their own Usable.', again: 'Your three cards, once more!'},
  samTakesAgain: 'And mine! One, two, three.',
  tries: 'Ready? And… me first! Hihihi!',
  youFirst: {
    say: 'Hey! My card shakes its head! “Wait for your turn!” Who wrote that? … Oh. That was me. All right: you first, {name}!', other: 'You first, {name}!', again: 'Choose a card, once more!', put: 'And now click your place.',
  },
  second: 'And now you try it! Play a second card. Go on, just try!',
  hisTurn: {say: 'See? “Only one card a round!” Not even you can do it. And NOW it is my turn. I see your card: {a-mine}! So I take… hihi!'},
  whose: {
    his: 'A point for me! I see your card first, and THEN I choose. A small one is enough? Then I keep my big ones for later. Waiting is so good, hihi!',
    mine: 'A point for you! Pff. But next round I see your card first again, and THEN I choose. Waiting is good, hihi!', same: 'Twins! But next round I see your card first again, and THEN I choose. Waiting is good, hihi!',
    next: 'Hey, wait!',
  },
  unfair: {
    say: 'You first, then me, every round! My grandma counted it: who sees the other card first wins two matches out of three. What do you say, {name}?',
    choices: [
      {label: 'That is unfair!', right: true},
      {label: 'I play my best card, always', say: 'I see that too! Then I give you my smallest card, and I keep my king. Hihi.', mood: 'laugh'},
      {label: 'Then you begin!', say: 'Hihi! Then YOU see my card first. And then I say: that is unfair!', mood: 'laugh'},
    ] as readonly Choice[],
  },
  down: {
    go: 'Hm. You are right, {name}. Nobody may look! Come, we build that.', way: 'It begins with the board.',
    talk: talks({
      title: 'Face down', say: 'We both put our card face down on the table. You see only yours, and I see only mine. When both lie there, they turn over together!', picture: {kind: 'cards', cards: ['back', 'back']},
    }),
    say: 'Our two places are for All Players now. Click them once more with that colour, and it is gone. Then “Who sees it” as for our hands!',
    lines: [{word: 'Cell 7', say: 'your place: only you see the card (Player 1)'}, {word: 'Cell 1', say: 'my place: only I see it (Player 2)'}],
    good: 'Now I can look as long as I like: I see only the back of your card. Pff!',
    cell: {[ME]: 'And now click cell 7, your place.', [SAM]: 'And now click cell 1, my place.'} as Readonly<Record<number, string>>,
    asleep: {[ME]: {say: 'Cell 7 is not used any more. And where do you put your card?', hint: ''}, [SAM]: {say: 'Cell 1 is not used any more. And where do I put my card?', hint: ''}} as By<Finds>,
    open: {[ME]: {say: 'I can still see your card there. Everybody can!', hint: ''}, [SAM]: {say: 'You can still see MY card there. Everybody can!', hint: ''}} as By<Finds>,
    nobody: {[ME]: {say: 'Nobody sees your card there. But you know it already: you may look at it!', hint: ''}, [SAM]: {say: 'Nobody sees my card there, not even me. And I forget so quickly what I played!', hint: ''}} as By<Finds>,
    other: {[ME]: {say: 'I see your card there, and that was the trick! I like it. But no.', hint: ''}, [SAM]: {say: 'You see MY card there, before you choose! Hey!', hint: ''}} as By<Finds>,
  },
  turn: {
    go: 'But now nobody sees who won! When both cards lie there, they have to turn over. Rules!',
    say: 'The rule “Who gets the point?” runs when both cards lie there. So that is the right place! It needs a new Do: Change Visibility. Then All Players see them!',
    lines: [{word: 'Do', say: 'Change Visibility: At Positions 7, 1, Visible to All Players'}, {word: 'Where', say: 'in “Who gets the point?”, above the Pause'}],
    good: 'Both at the same time. Nobody is first any more!',
    missing: {say: 'Both cards lie there, and nobody turns them over.', hint: 'Press Do, at the bottom of “Who gets the point?”. Then pick Change Visibility.'},
    noCells: {say: 'It turns cards over. But which ones?', hint: 'Press + Option. We say where they lie: At Positions.'},
    empty: {say: 'At Positions is still empty. Which cards turn over?', hint: 'Yours and mine: cell 7 and cell 1.', more: 'Write: 7, 1'},
    only: {[ME]: {say: 'Only your card turns over. And mine?', hint: 'Both of them: cell 7 and cell 1.', more: 'Write: 7, 1'}, [SAM]: {say: 'Only my card turns over. And yours?', hint: 'Both of them: cell 7 and cell 1.', more: 'Write: 7, 1'}} as By<Finds>,
    others: {say: 'That turns over other cards, too. Only the two on the table!', hint: 'Only cell 7 and cell 1.', more: 'Write: 7, 1'},
    hidden: {say: 'They turn over, and we still don’t see them both. Everybody should!', hint: 'Pick All Players there.'},
    order: {say: 'They turn over after the Pause. And then they fly away at once, and nobody saw them!', hint: 'Take Change Visibility at its dots, and pull it up, above the Pause.'},
  },
  wordsDown: {
    go: 'My grandma has to know that, too. You know the page: How to play.', say: 'Shall I write that the cards lie face down?', fill: 'Yes, please',
  },
  /** (Chapter 7 wrote them: LUCK.words.how.) */
  downLines: [
    {was: '- Choose one, and put it on your place.', is: '- Choose one, and put it face down on your place.'},
    {was: '- The higher card gets the point.', is: '- Then both cards turn over. The higher card gets the point.'},
  ],
  startDown: {go: 'And now a real match! Save & play.', say: 'Nobody sees anything. Start!'},
  real: {
    say: 'You, then me, and then they turn over! First to 3. Try to cheat, if you like. The cards don’t let you.', next: 'Finish the chapter', put: 'And now click your place.',
    his: ['They turn over, and… point for Sam!', 'Mine! {his-score} to {score}. And I didn’t see your card!', '{his-score} points for me. I have a good nose!'],
    point: ['They turn over, and… point for you! {score} to {his-score}.', 'Pff. {score} to {his-score}. And I may not even look!', '{score} points for you. Very good!'],
    same: ['The same! Nobody gets a point.', 'Twins again, hihi.'],
    won: 'You won, {name}! And I couldn’t look, not once. One more?', lost: 'I won! And I didn’t see your cards! Not once! One more?',
  },
  end: 'Now our game knows whose turn it is, and nobody can look, {name}. I can’t cheat any more! But I have another idea. Next time I break our game, just for fun. And you find out what I did. Hihi!',
};

/** Chapter 9: Break it on purpose. */
export const BREAK = {
  parts: {first: 'The first mistake', second: 'The second mistake', alone: 'All alone', secret: 'The secret mistake', play: 'Like new'},
  hello: talks(
    {title: 'Today I break our game!', say: 'Hello {name}! Every game breaks one day: a wrong number, a bracket that is gone, a rule that somebody deleted. That is not bad at all! You only have to find it.', mood: 'laugh'},
    {
      title: 'Hide and seek', say: 'So we play hide and seek. I hide a mistake in our game, and you find it. Two of them together with me. And the last one: all alone!',
      picture: {kind: 'list', lines: [{icon: 'visibility_off', say: 'I hide a mistake'}, {icon: 'search', say: 'You find it'}, {icon: 'build', say: 'You repair it'}]},
    },
  ),
  hide: {say: 'Close your eyes, {name}! No peeking! … Ready! Now something is broken in Three cards. Hihihi.', next: 'Eyes open!'},
  start: {go: 'Everything looks as always, doesn’t it? Come, we play! Save & play.', say: 'Nothing to see here, hihi. Start!'},
  press: {say: 'Take a card, {name}. As always!', again: 'Press it once more!', faster: 'You repaired it already? But I only just hid it!'},
  nothing: {say: 'Oh! You press, and no card comes. What is broken there? A rule, a button, a cell? It can be anywhere!', next: 'I look for it!'},
  checks: {
    go: 'You could read our whole game, from top to bottom. But somebody reads faster than both of us. A new page: Checks!', way: 'A new page: Checks!',
    talk: talks({
      title: 'Checks', say: 'This page reads our whole game, all the time: every rule, every button, every line. And when something can’t be right, it says so.',
      picture: {kind: 'list', lines: [{icon: 'error', say: 'Red: this can’t work', like: 'error'}, {icon: 'warning', say: 'Orange: maybe you forgot something', like: 'warning'}]}, more: 'checks.finding',
    }),
    tells: tells({at: 'checks.finding', say: 'There it is, in red! Read it: which rule it is, and what is wrong there. Cell 88! Our board ends at cell 8.'}),
    say: 'And you don’t have to search for that rule. “Go to” brings you there!',
  },
  fix: {go: 'It is in the rules. Come!', say: '“To Position”: 88. One 8 too many! Your card should go to your hand, cell 8. Write 8!'},
  clean: tells({at: 'builder.checks', say: 'Found, and repaired! And this little button is with you on every page. Green means: all is good. When something breaks, you see it there at once.'}),
  hideTwo: {say: 'That was too easy! Now number two. Eyes closed! A little bit here, a little bit there… Ready!', next: 'Eyes open!'},
  findTwo: {say: 'Where is it this time? The little button up there is red already. Press it!', there: 'That is a strange one. “Go to”, and we look at it!', name: 'the Checks button'},
  fixTwo: {
    say: 'It is your own line! Read its question slowly, letter by letter. Something tiny is gone.',
    lines: [{word: 'Only when', say: 'no card lies on your place yet'}],
    good: 'A bracket! So tiny, and without it you may not play one single card.',
  },
  hideThree: {say: 'Two of two! You are good at this. Now the last one. And this time I don’t help you, not with one word! Eyes closed! … Ready!', next: 'Eyes open!'},
  alone: {
    say: 'Something is broken! And I sit here and say nothing. Hm-hm-hmmm…',
    lines: [{word: 'Find', say: 'what I broke'}, {word: 'Repair', say: 'it, so that all works again'}],
    gone: {
      say: 'Not yet! Something is still broken. More I don’t say.',
      hint: {
        any: 'No, no, no! I say nothing. But somebody else does. It is small, it is orange, and it is always with you.', checks: 'I still say nothing. But there it stands! Read it, and then: “Go to”.',
        buttons: 'Yes, that is the button! And where do we write what happens when somebody presses it?', rules: 'Look which rules are there. One is gone! But I didn’t say that.',
      },
      more: 'All right, all right! I deleted the rule of MY button. “Sam draws”: a card goes from the deck to my hand, cell 2.',
    },
    page: 'You are on the right way! The rule isn’t finished yet.',
    good: 'All alone! And I was as quiet as a mouse. Well, almost.',
  },
  named: {go: 'Come back to the rule for a moment!', say: 'My rule needs its name again. Shall I write it?', fill: 'Yes, please'},
  hideFour: {say: 'Did I say “the last one”? Oops! I have one more. My very best one! Eyes closed! … Ready!', next: 'Eyes open!'},
  green: {say: 'Look at the little button: it is still green! Checks finds nothing. So did I break nothing at all?', next: 'We will see!'},
  startFour: {go: 'Only one thing helps now: we play it! Save & play.', say: 'I know nothing, hihi. Start!'},
  pressFour: {say: 'Take a card, {name}!', again: 'Take a card, once more!'},
  why: {
    say: 'Oh! That card should be in your hand, and it lies on your place! And Checks found nothing. Why not?',
    choices: [
      {label: 'Checks is broken, too', say: 'No, no! I didn’t touch it. I promise!', mood: 'sad'},
      {label: 'It can’t know what I want', right: true},
      {label: 'My hand is there now', say: 'Hihi! And where do you play your cards then? Under the table?', mood: 'laugh'},
    ] as readonly Choice[],
  },
  mind: talks({
    title: 'Checks can’t read your mind', say: 'For Checks this is a good game: a card may land on your place, why not? Only you know that you want it in your hand. So always play your own game!',
    picture: {kind: 'list', lines: [{icon: 'fact_check', say: 'Checks knows: does the game work?'}, {icon: 'style', say: 'Only you know: is it the game you want?'}]},
  }),
  fixFour: {
    go: 'And now you find it! Who says where your card lands?', way: 'Who says where your card lands? The rules!', say: 'One of these rules is wrong. Checks can’t help you now. But you saw what happened!',
    lines: [{word: 'Find', say: 'the rule that brings your card'}, {word: 'Repair', say: 'it, so that the card comes into your hand'}],
    wrong: {
      say: 'Not yet! Your card still lands on your place.', hint: 'You pressed your button, and a card came. Which rule waits for that button? Open it, and read where the card lands!',
      more: '“To Position” says 7. That is your place on the table. Your hand is cell 8. Write: 8',
    },
    good: 'You found what Checks can’t find! Now your card comes into your hand again.',
  },
  startEnd: {go: 'And now we look whether it really works. Save & play!', say: 'All repaired? Then start!'},
  real: {
    say: 'You take your cards, and I take mine. Like new! First to 3?', next: 'Finish the chapter', put: 'And now click your place.',
    his: ['Point for Sam! That works too.', 'Mine! {his-score} to {score}.', '{his-score} points for me. Nothing is broken here!'],
    point: ['Point for you! {score} to {his-score}.', 'Yours again. {score} to {his-score}. Shall I break something? No, no.', '{score} points for you!'],
    same: ['The same! Nobody gets a point.', 'Twins! That is not a mistake, hihi.'],
    won: 'You won, {name}! You repair well, and you play well. One more?', lost: 'I won! With a game that you repaired. Thank you! One more?',
  },
  end: 'You found every mistake, {name}! Checks tells you whether a game works. And whether it is YOUR game, you see when you play it. Next time I need a little time for my turn. I have to think! … And think. … And think…',
};

/** What can be wrong with the clock and its three rules (chapters/clock.ts). `{word}`: what Sam can't read. */
export const CLOCK_SAYS = {
  none: {say: 'There is no clock yet. I looked everywhere!', hint: 'Start with New timer.'},
  many: {say: 'I see more than one clock. I only have one head! One is enough.', hint: 'The other clock can go: the bin beside its name.'},
  time: {
    empty: {say: 'How long does it run? Nothing stands there.', hint: 'In the box How long, write 5.'},
    odd: {say: 'I can’t read “{word}”. Write only a number.', hint: 'Only the number of seconds. In the box How long, write 5.'},
    short: {say: 'Only {word}? Then I can’t even look at my cards!', hint: 'In the box How long, write 5.'},
    long: {say: '{word} seconds! Oh, I like that. But then you wait forever again.', hint: 'In the box How long, write 5.'},
  } as Said,
  where: {
    'turn bar': {say: 'Up there in the bar? I will say that I didn’t see it, hihi.', hint: 'Where: press The middle of the table.'},
    player: {say: 'Beside my name? I will say that I didn’t see it, hihi.', hint: 'Where: press The middle of the table.'},
    cell: {say: 'On one cell? Then it lies on the cards!', hint: 'Where: press The middle of the table.'},
    hidden: {say: 'Nowhere? Then nobody sees it. That is not fair!', hint: 'Where: press The middle of the table.'},
  } as Said,
  when: {
    missing: {say: 'Your new rule has no When. Nothing ever starts it.', hint: 'Press When.'},
    open: {say: 'There is a When, but it is still empty.', hint: 'Open the list after When, and pick Condition.'},
    other: {say: 'This starts at another moment. We want to look at the place, and see whether a card lies there.', hint: ''},
    none: {say: 'A Condition, good! But which one?', hint: 'Press + Option. There we write our formula.'},
  },
  start: {
    empty: {say: 'The Condition is still empty.', hint: 'Is there one card on your place, cell 7? You wrote that before!', more: 'Write: cards(7) = 1'},
    word: {say: 'I don’t know “{word}”.', hint: 'You need only cards(7), = and a number.'},
    unfinished: {say: 'Something is missing there. A question has two sides and a sign between them.', hint: 'How many cards lie on cell 7? One!'},
    other: {say: 'That is MY place! The clock starts when YOUR card lies there.', hint: 'Your place is cell 7.'},
    backwards: {say: 'That is yes while your place is empty. Then the clock runs, and it isn’t even my turn!', hint: 'One card lies there, not none.'},
    both: {say: 'When both cards lie there, I have played already. That is too late for a clock!', hint: 'Only your card counts: cell 7.'},
    again: {say: 'Look at the end of a round: my card goes back first, and yours still lies there alone. Then the clock would start again!', hint: 'Ask only for your card, and not for mine.'},
    wrong: {say: 'I tried it with cards and without. It is not yes at the right moment.', hint: 'It should be yes when one card lies on cell 7.'},
    more: {say: '', hint: 'Write: cards(7) = 1'},
    noDo: {say: 'Your card lies there… and nothing happens.', hint: 'Press Do, and pick Start Timer.'},
    moves: {say: 'That moves a card. But we want to start the clock!', hint: ''},
    changes: {say: 'That is for a clock that runs already. Ours has to start first!', hint: ''},
  } as Said,
  noTimer: {say: 'A clock, yes. But which one?', hint: 'Press + Option. We say which clock.'},
  whichTimer: {say: 'Timer is still empty. Which clock?', hint: 'Open the list beside Timer, and pick Sam_Thinks.'},
  end: {
    missing: {say: 'Your new rule has no When. Nothing ever starts it.', hint: 'Press When.'},
    open: {say: 'There is a When, but it is still empty.', hint: 'Open the list after When, and pick “Sam_Thinks ends”.'},
    other: {say: 'That is another moment. This rule waits for the end of the clock!', hint: ''},
    noDo: {say: 'The clock is over… and nothing happens. Then I go on thinking!', hint: 'Press Do, and pick Move Cards.'},
    clocks: {say: 'And now the clock does something to a clock. But I still play no card!', hint: ''},
    noFrom: {say: 'A card moves, good. But from where?', hint: 'Press + Option. We say from where the card comes.'},
    from: {say: 'From Position is empty. From where does the card come?', hint: 'From my hand, cell 2. Press the grid and click it, or write: 2'},
    fromDeck: {say: 'From the deck? Then I play a card that I never saw! From my hand, please.', hint: 'From my hand, cell 2. Press the grid and click it, or write: 2'},
    fromYours: {say: 'That is YOUR hand! Do you want to play for me with your own cards? Thank you, but no.', hint: 'From my hand, cell 2. Press the grid and click it, or write: 2'},
    fromOther: {say: 'My cards are not there. They are in my hand!', hint: 'From my hand, cell 2. Press the grid and click it, or write: 2'},
    noTo: {say: 'The card leaves my hand… and where does it land?', hint: 'Press + Option. We say where the card goes.'},
    to: {say: 'To Position is empty. Where does the card land?', hint: 'On my place, cell 1. Press the grid and click it, or write: 1'},
    toYours: {say: 'That is YOUR place! My card belongs on mine.', hint: 'On my place, cell 1. Press the grid and click it, or write: 1'},
    toOther: {say: 'My place is not there!', hint: 'On my place, cell 1. Press the grid and click it, or write: 1'},
    count: {say: 'That plays more than one card. One is enough!', hint: 'Write: 1'},
  } as Said,
  stop: {
    empty: {say: 'The Condition is still empty.', hint: 'Is there one card on my place, cell 1?', more: 'Write: cards(1) = 1'},
    word: {say: 'I don’t know “{word}”.', hint: 'You need only cards(1), = and a number.'},
    unfinished: {say: 'Something is missing there. A question has two sides and a sign between them.', hint: 'How many cards lie on cell 1? One!'},
    other: {say: 'That is YOUR place! Then the clock stops before I begin to think. I like it, but no.', hint: 'My place is cell 1.'},
    backwards: {say: 'That is yes while my place is empty. The clock has to stop when my card is there!', hint: 'One card lies there, not none.'},
    wrong: {say: 'I tried it with cards and without. It is not yes at the right moment.', hint: 'It should be yes when one card lies on cell 1.'},
    more: {say: '', hint: 'Write: cards(1) = 1'},
    noDo: {say: 'My card lies there… and nobody tells the clock.', hint: 'Press Do, and pick Change Timer.'},
    starts: {say: 'Start Timer? Then it begins again from the start! It should stop.', hint: ''},
    moves: {say: 'That moves a card. But the clock still runs!', hint: ''},
    noWhat: {say: 'It changes the clock. But how?', hint: 'Press + Option, and pick What.'},
    what: {say: 'The box beside What is still empty. Shall the clock wait, or stop?', hint: 'Open the list beside What, and pick Stop.'},
    pause: {say: 'Pause? Then it stands there and looks at me all the time. It should go away!', hint: 'Open the list beside What, and pick Stop.'},
    continue: {say: 'It goes on all by itself. That is the problem!', hint: 'Open the list beside What, and pick Stop.'},
    add: {say: 'More time for me? Very nice of you! But I have played already.', hint: 'Open the list beside What, and pick Stop.'},
  } as Said,
};

/** Chapter 10: Sam takes forever. */
export const FOREVER = {
  parts: {wait: 'Sam thinks', clock: 'A clock', rules: 'Two rules', play: 'Tick, tick, tick'},
  hello: talks({
    title: 'Good players think!', say: 'Hello {name}! I read a book about cards. It says: good players think before they play. So today I think. A lot! Come, I show you.', mood: 'think',
  }),
  start: {go: 'Save & play! My head is ready.', elsewhere: 'We play Three cards. Pick it up there!', say: 'Everybody is here? Start!'},
  take: {say: 'Take your three cards, {name}!', again: 'Your three cards, once more!'},
  samTakes: 'And I take mine. Oh, look at them! So much to think about.',
  you: {say: 'You first. Choose a card!', again: 'Choose a card, once more!', put: 'And now click your place.'},
  thinks: {say: 'My turn! Hmmm. The big one? Or the small one? Let me think…', next: 'Sam?'},
  more: {say: 'Shhh, I’m thinking! My grandma once thought for three days. And then she won!', next: 'Sam! Play!'},
  forever: {
    say: 'Did you say something? Oh no, now I have to begin again. Hmmm… What do you do when somebody takes forever?',
    choices: [
      {label: 'I wait', say: 'Very good! Come back on Tuesday.', mood: 'laugh'},
      {label: 'I get a clock', right: true, say: 'A clock? Like on TV? Tick, tick, tick… Uh. Then I have to be quick!', mood: 'wow'},
      {label: 'I play without Sam', say: 'Without ME? But then who wins against you?', mood: 'sad'},
    ] as readonly Choice[],
  },
  idea: talks({
    title: 'A clock on the table', say: 'A timer is a clock that runs down. Alone it does nothing, it only runs. So it needs two rules: one that starts it, and one that says what happens when the time is over.',
    picture: {kind: 'list', lines: [{icon: 'play_arrow', say: 'A rule starts the clock'}, {icon: 'timer', say: 'It runs: 5, 4, 3, 2, 1'}, {icon: 'bolt', say: 'It is over: another rule runs'}]}, more: 'timers.add',
  }),
  features: {
    go: 'There is a feature for that. You know the page: More features!',
    tells: tells({at: 'features.feature:timers', say: 'Timers! Clocks for one turn, for one question, or for a whole game.', missed: 'You are faster than me! That was Timers: clocks for one turn, for one question, or for a whole game.'}),
    say: 'Switch it on, {name}!',
  },
  add: {
    go: 'It has a page of its own: Timers.', tells: tells({at: 'timers.add', say: 'Here live all the clocks of a game. Ours has none yet.'}),
    say: 'Make one: New timer!', again: 'A new clock, once more!', ask: 'It needs a name. Our rules will call it! I know a good one. May I?', fill: 'Yes, please',
  },
  clock: {
    tells: tells(
      {at: 'timers.time:0', say: 'How long: that many seconds, and then the time is over.'},
      {at: 'timers.where:0', say: 'Where: the place where everybody sees it. Or nobody, that works too.'},
      {at: 'timers.look:0', say: 'And Looks like: a ring, a candle, an hourglass… There are so many! Look what you like.', tries: true},
    ),
    say: 'Now make it a good clock for me!',
    lines: [
      {word: 'How long', say: '5 seconds: I can be quick when I have to'}, {word: 'Where', say: 'in the middle of the table, so I can’t say that I didn’t see it'},
      {word: 'Looks like', say: 'what you like best!'},
    ],
    two: 'Two clocks? One is enough for now. The bin beside a name, “Remove the timer”, throws that clock away.',
    good: 'Uh, that looks strict. Tick, tick, tick!',
  },
  starts: {
    go: 'And now the two rules. You know the page!',
    tells: tells({at: 'rules.add', say: 'In the list after Do there is something new now: Start Timer. It starts a clock.'}),
    say: 'The first rule! When your card lies there, it is my turn. So then the clock starts.',
    lines: [{word: 'When', say: 'your card lies on your place: one card on cell 7'}, {word: 'Do', say: 'start the clock Sam_Thinks'}],
    good: 'You play, and my clock runs. Poor me!', name: 'Shall I give our rule a name?', note: 'Sam has to hurry',
  },
  ends: {
    tells: tells({at: 'rules.add', say: 'And in the list after When there is now the end of our clock: “Sam_Thinks ends”.'}),
    say: 'The second rule! When the time is over, the game plays for me: one card from my hand.',
    lines: [{word: 'When', say: 'the clock Sam_Thinks ends'}, {word: 'Do', say: 'move a card from my hand (2) to my place (1)'}],
    good: 'It doesn’t even ask me which card. Any card! Oh dear, oh dear.', name: 'Shall I give this one a name too?', note: 'Too slow!',
  },
  startClock: {go: 'So, who is faster: the clock or me? Save & play!', say: 'The same game, with a clock. Start!'},
  takeAgain: {say: 'Take your cards, {name}!', again: 'Your three cards, once more!'},
  samTakesAgain: 'And mine. One, two, three.',
  youAgain: {say: 'You first! And then…', again: 'Choose a card, once more!', put: 'And now click your place.'},
  ticks: 'Hmmm. The big one? Or the small one? And what is that thing there…',
  bang: {
    same: 'HEY! I was still thinking! The clock played for me!', his: 'HEY! I was still thinking! The clock played for me… and I get the point? Good clock!', mine: 'HEY! I was still thinking! The clock played for me, and it took the wrong card!',
    next: 'Too slow, Sam!',
  },
  next: {say: 'All right! Next time I am as fast as the wind. Choose a card, {name}!', again: 'Choose a card, once more!', put: 'And now click your place.'},
  fast: 'THERE! That was fast! The clock has no chance against me.',
  still: 'But… why does it still run? I’m finished! Hello? Clock?',
  why: {
    say: 'HEY! Now it played one more card of mine! And I was so fast! Why did it do that?',
    faster: 'Pff, that clock! It never stops, also when I have played already. Why does it do that?',
    choices: [
      {label: 'Nobody stopped the clock', right: true, say: 'Oh! It doesn’t look at the table. It only runs, until somebody says stop. And nobody did!', mood: 'wow'},
      {label: 'Sam was too slow', say: 'Slow? ME? I was as fast as the wind!', mood: 'sad'},
      {label: 'The clock doesn’t like Sam', say: 'Everybody likes me! Even clocks. I think.', mood: 'laugh'},
    ] as readonly Choice[],
  },
  stop: {
    go: 'So it needs a third rule: one that stops it. Come!',
    tells: tells({at: 'rules.add', say: 'For that I have one more step: Change Timer. It can pause a clock, let it go on, give it more time, or stop it.'}),
    say: 'When my card lies on my place, the clock stops. You know how it goes!',
    lines: [{word: 'When', say: 'my card lies on my place: one card on cell 1'}, {word: 'Do', say: 'Change Timer: stop Sam_Thinks'}],
    good: 'Now I only have to be faster than the clock!', name: 'And its name? I have one!', note: 'Sam was fast enough',
  },
  startReal: {go: 'And now a real match, with a clock. Save & play!', say: 'Everybody is here? Start!'},
  real: {
    say: 'You take your cards, and I take mine. First to 3! And I think only a little bit, promised.', next: 'Finish the chapter', put: 'And now click your place.',
    his: ['Point for Sam! That was a good card, wasn’t it?', 'Mine! {his-score} to {score}.', '{his-score} points for me. Tick, tick!'],
    point: ['Point for you! {score} to {his-score}.', 'Pff. {score} to {his-score}. I had no time to think!', '{score} points for you. Very good!'],
    same: ['The same! Nobody gets a point.', 'Twins! And nobody had to think.'],
    thinks: ['Hmmm… wait… this one? Or that one…', 'Now I really have to think. Hmmm…'],
    won: 'You won, {name}! I need a slower clock. One more?', lost: 'I won! Fast like the wind! One more?',
  },
  end: 'Now nobody has to wait for me any more. And you, {name}? You have no clock. Think as long as you like, you are my guest! Next time I bring my best card. Nobody beats it. Nobody! Hihihi.',
};

/** Chapter 11: The ace lost! */
export const ACE = {
  parts: {lost: 'Sam’s best card', number: 'What a card counts', play: 'Aces for everybody'},
  hello: talks({
    title: 'My best card', say: 'Hello {name}! Today I brought my best card. My grandma gave it to me. Nobody beats it, not even you! Come, we play. Only one card each, that is enough for me.', mood: 'laugh',
  }),
  start: {go: 'Save & play! I can’t wait.', elsewhere: 'Today only one card each: High Card. Pick it up there!', say: 'Everybody is here? Start! Hihihi.'},
  you: {say: 'You first, {name}. Play a card!', again: 'Play a card, once more!'},
  sam: 'Your card is {a-mine}. Oh, poor you! And now look, here comes my best card…',
  lost: {same: 'So? Did you see my ace? The point is mine!', say: 'WHAT?! YOU get the point? With a 2? Against my ACE?!', next: 'I won!'},
  why: {
    say: 'But the ace is the best card! Everybody knows that. My grandma knows that! Why did it lose?',
    choices: [
      {label: 'My 2 was faster', say: 'Faster? We play cards, we don’t run!', mood: 'laugh'},
      {label: 'The ace counts as 1', right: true, say: 'As ONE? My beautiful ace? Then even a 2 beats it! Oh no…', mood: 'sad'},
      {label: 'It was upside down', say: 'An ace looks the same from both sides. Look! See?', mood: 'think'},
    ] as readonly Choice[],
  },
  numbers: talks({
    title: 'Every card has a number', say: 'You know the word rank from our formula. For the game, the rank of a card is only a number. And look what my ace has!',
    picture: {kind: 'formula', parts: [{code: 'A', say: '1'}, {code: '2', say: '2'}, {code: '10', say: '10'}, {code: 'J', say: '11'}, {code: 'Q', say: '12'}, {code: 'K', say: '13'}]},
  }, {
    title: 'It is our game!', say: 'In some games the ace is the lowest card, in others it is the highest. The computer can’t know that. But we can say it! So we give my ace a better number.', mood: 'laugh',
  }),
  features: {
    go: 'There is a feature for that, too. More features!',
    tells: tells({
      at: 'builder.checks', say: 'First look up there: orange! In High Card the door is still open, and nobody has a hand. For our small game that is all right.',
    }, {
      at: 'features.feature:cardValues', say: 'Values on cards! With it we say what every card counts as.', missed: 'You are faster than me! That was Values on cards. With it we say what every card counts as.',
    }),
    say: 'Switch it on, {name}. For my ace!',
  },
  number: {
    go: 'It belongs to a page you know: Deck.',
    tells: tells(
      {at: 'deck.parts', say: 'The page Deck has parts now. Cards, you know them. And new is Values: what every card has.'},
    ),
    part: 'Open the part Values.', open: 'Rank! That is what our rule looks at: ace, 2, 3, up to the king. Open it.',
    say: 'There is my ace: it counts as 1! And the king counts as 13. Give my ace a number that is higher than that.', rank: 'Rank',
    king: 'As much as the king? Then nobody gets a point. A little bit more!', low: 'That is better than 1. But a king still beats it! It has to be more than 13.',
  },
  words: {
    go: 'YES! Now nobody beats my ace! And my grandma? What does she read on the page How to play?',
    say: 'Look: “The ace is the lowest card”. That is not true any more! Shall I write it new?', fill: 'Yes, please',
    was: 'The ace is the lowest card, the king is the highest.', is: 'The ace is the highest card, then comes the king.',
  },
  startHigh: {go: 'Now I want to see it! Save & play.', say: 'Everybody is here? Start!'},
  youHigh: {say: 'You first, {name}!', again: 'Play a card, once more!'},
  samHigh: 'Uh, {a-mine}! That is a strong one. But is it stronger than THIS?',
  won: {same: 'Did you see my ace? Isn’t it beautiful?', say: 'THE ACE! It even beats a king! The point is mine! I told you: nobody beats my best card.', next: 'Good card, Sam!'},
  wordsThree: {
    go: 'Do you remember? A variant remembers only what is different. We changed our game, so Three cards has the strong ace now, too! Only its words are its own. Come!',
    say: 'The ace is the lowest card here, too. And my clock is missing! Shall I write both?', fill: 'Yes, write both',
    was: '- The other player does the same.', is: '- The other player does the same, in **5 seconds**. Too slow? Then the game plays a card.',
  },
  startThree: {go: 'And now a match with three cards. Everybody can have an ace! Save & play.', say: 'Everybody is here? Start!'},
  take: {say: 'Take your three cards, {name}!', again: 'Your three cards, once more!'},
  samTakes: 'And I take mine. Oh! You look so happy. Do you have… an ace?',
  real: {
    say: 'Your best card: do you play it at once, or do you keep it for later? You choose! First to 3.', next: 'Finish the chapter', put: 'And now click your place.',
    his: ['Point for Sam! My cards like me.', 'Mine! {his-score} to {score}.', '{his-score} points for me. Did you keep your ace?'],
    point: ['Point for you! {score} to {his-score}.', 'Uh, a good one! {score} to {his-score}.', '{score} points for you. Do you have more of them?'],
    same: ['The same! Nobody gets a point.', 'Twins! Nobody gets a point.'],
    won: 'You won, {name}! With MY best card? One more?', lost: 'I won! Did you keep your ace too long? One more?',
  },
  end: 'Now the ace is the best card, because we said so. It is our game! Oh, and my sister asks me every day: “May I play too?” But there are only two chairs. What do we do?',
};

/** Chapter 12: Sam brings his sister */
export const SISTER = {
  parts: {chair: 'A chair for Mia', button: 'One button for all', points: 'Points for three', play: 'Three at the table'},
  hello: talks(
    {title: 'My sister!', say: 'Hello {name}! Look who came with me. This is Mia, my sister. She asks me every day: “May I play too?” And today she may!', mood: 'laugh'},
    {
      title: 'Two chairs, three people', say: 'But High Card has only two chairs. And when Mia goes home, we two want to play it again. So we don’t touch it. We make a new variant, for three!',
      picture: {kind: 'list', lines: [{icon: 'group', say: 'High Card: you and me'}, {icon: 'groups', say: 'Three players: you, me and Mia'}]},
    },
  ),
  add: {
    go: 'We begin with the chairs. They are on the page Players.', elsewhere: 'Wait! A new variant starts with what is on the screen. Mia wants High Card. So first open our game itself!',
    say: 'You know how it goes: + Variant!', ask: 'And this one I call Three players. All right?', fill: 'Yes, please', create: 'And Add!', again: 'Three players is gone. Once more, please: + Variant!',
  },
  chair: {
    say: 'Mia needs a chair. Add Player!', side: 'She wants to sit on the left side. So her Perspective is Left.', many: 'So many sisters? I have only one!',
    apply: 'The chair is ready. Apply keeps it.',
  },
  place: {
    go: 'And where does her card lie? To the board!', say: 'Cell 3 is in front of her chair. But we switched it off, long ago. Take the tool Not used.', cell: 'One click on cell 3, and it is back on the table.',
  },
  where: {
    go: 'Now her button. But wait! For that we go to the page Variables.',
    talk: talks(
      {
        title: 'One more button?', say: 'We could copy my button for Mia, and my rule too. But then comes my cousin. And my grandma! So many buttons, so many rules… No! We make ONE button for everybody.',
        mood: 'think',
      },
      {
        title: 'And where does the card go?', say: 'To the place of the player who pressed it. So the game has to remember a number for each of us: the cell where our card lies.',
        picture: {kind: 'board', cols: 3, rows: 3, cells: {0: {say: 'Deck', whose: 'nobody'}, 7: {say: 'You', whose: 'mine'}, 1: {say: 'Sam', whose: 'his'}, 3: {say: 'Mia'}}},
      },
    ),
    say: 'You know how the game remembers something: with a variable!',
    lines: [{word: 'Name', say: 'Place'}, {word: 'Belongs to', say: 'each player'}, {word: 'Starting value', say: '0'}, {word: 'Who can see it', say: 'nobody: it is only for our rules'}],
    good: 'Now everybody has a Place!',
    seen: {say: 'Everybody sees it at the table. But it is only for our rules, nobody wants to read it.', hint: 'Open Who can see it, and take Everyone out.'},
    some: {say: 'Somebody can still see it. But it is only for our rules.', hint: 'Open Who can see it, and take out what is picked.'},
  },
  places: {
    go: 'All three numbers are 0 now. A rule writes the right ones!', say: 'When the game starts, everybody gets their place. Make the Do for you first. Then copy it, for me and for Mia!',
    lines: [
      {word: 'When', say: 'the game starts'}, {word: 'Do', say: 'Set Variable: Place, for Player 1, Value 7'}, {word: 'Do', say: 'the same for Player 2: Value 1'}, {word: 'Do', say: 'the same for Player 3: Value 3'},
    ],
    good: 'Now the game knows where our cards lie.', name: 'Shall I write a name for this rule?', note: 'Everybody has a place',
    when: {say: 'This one waits for something else. But we need our places before anybody plays!', hint: ''},
    missing: {
      [ME]: {say: 'You have no place yet.', hint: 'Press Do, and pick Set Variable.'},
      [SAM]: {say: 'And me? I have no place yet!', hint: 'Copy your Do: the small copy button beside it. Then you change the player and the number.'},
      [MIA]: {say: 'Mia asks: “And my place?”', hint: 'Copy a Do once more. Then you change the player and the number.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    adds: {say: 'That adds something. We want to write a number!', hint: 'Open the list after Do, and pick Set Variable.'},
    noVariable: {say: 'It writes a number. But where?', hint: 'Press + Option. We say that it is Place.'},
    noPlayers: {say: 'For whom is this number? It doesn’t say!', hint: 'Press + Option. We say for whom it is: For players.'},
    everybody: {
      [ME]: {say: 'For players is still empty. For whom is this number?', hint: 'Open the list beside For players, and pick Player 1. That is you.'},
      [SAM]: {say: 'For players is still empty. For whom is this number?', hint: 'Open the list beside For players, and pick Player 2. That is me.'},
      [MIA]: {say: 'For players is still empty. For whom is this number?', hint: 'Open the list beside For players, and pick Player 3. That is Mia.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    other: {
      [ME]: {say: 'One of them has to be for you!', hint: 'Open For players. Pick Player 1, that is you, and take the other one out.'},
      [SAM]: {say: 'One of them has to be for me!', hint: 'Open For players. Pick Player 2, that is me, and take the other one out.'},
      [MIA]: {say: 'One of them has to be for Mia!', hint: 'Open For players. Pick Player 3, that is Mia, and take the other one out.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    several: {
      [ME]: {say: 'One number for more than one of us? But everybody has a place of their own!', hint: 'Open For players, and take the others out. Only Player 1 stays: you.'},
      [SAM]: {say: 'One number for more than one of us? But everybody has a place of their own!', hint: 'Open For players, and take the others out. Only Player 2 stays: me.'},
      [MIA]: {say: 'One number for more than one of us? But everybody has a place of their own!', hint: 'Open For players, and take the others out. Only Player 3 stays: Mia.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    value: {
      [ME]: {say: 'That is not your place.', hint: 'Your card lies on cell 7. Write: 7'},
      [SAM]: {say: 'That is not MY place!', hint: 'My card lies on cell 1. Write: 1'},
      [MIA]: {say: 'That is not the place of Mia.', hint: 'Her card lies on cell 3. Write: 3'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
  },
  shared: {
    talk: talks({
      title: 'A very small word', say: 'In a formula there is a small word: me. It is always the one who pressed the button. You press it? Then me is you. Mia presses it? Then me is Mia!',
      picture: {kind: 'formula', parts: [{code: 'me', say: 'who pressed the button'}, {code: '.Place', say: 'the Place of this player'}]},
    }),
    say: 'So your card doesn’t fly to 7 any more: it flies to me.Place. Then one rule is enough for all of us, and mine can go!',
    lines: [{word: 'Your rule', say: 'To Position: me.Place'}, {word: 'My rule', say: '“Sam plays” can go'}],
    good: 'One rule for three people!',
    seven: {say: 'Your rule still puts the card on cell 7. Also when Mia presses!', hint: 'Click into To Position, take the 7 away, and write: me.Place'},
    empty: {say: 'To Position is empty. Where does the card land?', hint: 'On the place of who pressed the button. Write: me.Place'},
    wrong: {say: 'I tried it with you, with me and with Mia. The card doesn’t find our places.', hint: 'In To Position, write: me.Place'},
    gone: {say: 'The card doesn’t move. We need our rule!', hint: 'Your rule moves one card from cell 0 to me.Place.'},
    his: {say: 'My old rule is still there. Nobody needs it now!', hint: 'My rule “Sam plays” can go.'},
  },
  button: {
    go: 'And now the button. Player actions!', say: 'Your button will be OUR button. And when it works for everybody, my old one can go!',
    lines: [{word: 'Visible to', say: 'all three players'}, {word: 'Usable', say: 'there is no card on the place of who presses: cards(me.Place) = 0'}, {word: 'My button', say: '“Sam plays” can go'}],
    good: 'One button for you, for me and for Mia. And one day for my grandma!',
    who: {
      [ME]: {say: 'Now YOU can’t see the button any more!', hint: 'Open Visible to, and pick Player 1, too.'},
      [SAM]: {say: 'I can’t see your button yet.', hint: 'Open Visible to, and pick Player 2, too.'},
      [MIA]: {say: 'Mia can’t see the button yet.', hint: 'Open Visible to, and pick Player 3, too.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    usable: {
      empty: {say: 'Usable is empty. Then everybody can play all day!', hint: 'Count the cards on the place of who presses: that is me.Place. It has to be 0.'},
      word: {say: 'I don’t know “{word}”. The words are cards, and me.Place in the brackets.', hint: 'It is like before, only me.Place stands where the number was.'},
      unfinished: {say: 'That is not a whole question yet.', hint: 'First how many cards lie there, then =, then the number.'},
      old: {say: 'That looks only at cell {word}. But everybody has a place of their own!', hint: 'Take the number of the cell away, and write me.Place there.'},
      backwards: {say: 'That is backwards! Now it works only for somebody who has a card already.', hint: 'The place has to be empty. How many cards lie there then?'},
      wrong: {say: 'I tried it with you, with me and with Mia. It is not right yet.', hint: 'Count the cards on me.Place. It has to be 0.'},
      more: {say: '', hint: 'Write: cards(me.Place) = 0'},
    } as Said,
    his: {say: 'My old button is still there. Nobody needs it now!', hint: 'My button “Sam plays” can go.'},
    many: {say: 'One button is enough for all of us.', hint: 'This one can go.'},
  },
  start: {go: 'Mia can’t wait any more. Save & play!', say: 'Three chairs, three people. Start!'},
  coming: 'One moment, Mia is looking for her chair…',
  you: {say: 'You first, {name}. Press OUR button!'},
  sam: 'Now I press the same button. Look where my card lands!',
  hey: {say: 'Mia says: “And ME?!” Oh no! The round is over, and she had no card yet. Our rule waits only for two cards: yours and mine.', next: 'Sorry, Mia!'},
  points: {
    go: 'Come, we help her. To the rules!',
    talk: talks({
      title: 'The highest of three', say: 'Your card has to beat my card AND the card of Mia. There is a short word for that: max. It looks at some numbers, and takes the highest one.',
      picture: {kind: 'formula', parts: [{code: 'cell(7).top.rank', say: 'your card'}, {code: '>', say: 'is higher than'}, {code: 'max(cell(1).top.rank, cell(3).top.rank)', say: 'the higher one of our two cards'}]},
    }),
    say: 'Look at “Who gets the point?”. Two things in it have to change: the When, and your If.',
    lines: [{word: 'When', say: 'one card lies on cell 7, one on cell 1 and one on cell 3'}, {word: 'If', say: 'your card is higher than max(cell(1).top.rank, cell(3).top.rank)'}],
    good: 'Now you have to beat both of us. Hihi!',
    when: {
      empty: {say: 'The Condition is empty.', hint: 'Three questions, and the word “and” between them.'},
      word: {say: 'I don’t know “{word}”.', hint: 'You need only cards(7), cards(1), cards(3), = and the word and.'},
      unfinished: {say: 'Something is missing there. A question has two sides and a sign between them.', hint: 'Three whole questions, and the word “and” between them.'},
      two: {say: 'That waits only for your card and mine. And Mia?', hint: 'Write one more question behind them, after the word “and”: is there one card on cell 3?'},
      some: {say: 'Somebody is missing there! It has to wait for all three of us.', hint: 'Three questions, and the word “and” between them: one for cell 7, one for cell 1, and one for cell 3.'},
      or: {say: 'With “or”, one card is enough. We need all three!', hint: 'The small word between the questions is “and”.'},
      wrong: {say: 'I tried it with cards and without. It is not yes at the right moment.', hint: 'It should be yes when one card lies on cell 7, one on cell 1 and one on cell 3.'},
      more: {say: '', hint: 'Write: cards(7) = 1 and cards(1) = 1 and cards(3) = 1'},
    } as Said,
    higher: {
      empty: {say: 'The Condition of your If is empty.', hint: 'Your card first, then >, then the higher one of our two cards.'},
      word: {say: 'I don’t know “{word}”. The new word is max, and our two cards in brackets.', hint: 'max(cell(1).top.rank, cell(3).top.rank) is the higher one of our two cards.'},
      unfinished: {say: 'Something is missing there. Did you close all the brackets?', hint: 'Your card first, then >, then max and our two cards in brackets, with a comma between them.'},
      brackets: {say: 'After max come brackets, with our two cards in them. And a comma between the cards!', hint: 'max(cell(1).top.rank, cell(3).top.rank) is the higher one of our two cards.'},
      two: {say: 'That looks only at my card. But Mia has one too!', hint: 'After the > comes max, and our two cards in brackets: max(cell(1).top.rank, cell(3).top.rank)'},
      mia: {say: 'That looks only at the card of Mia. And mine?', hint: 'After the > comes max, and our two cards in brackets: max(cell(1).top.rank, cell(3).top.rank)'},
      one: {say: 'Now you get a point when you beat only ONE of us. Nice try!', hint: 'You have to beat the higher one: max takes it.'},
      lower: {say: 'The other way round! Now you get a point when somebody is higher than you.', hint: 'Yours has to be bigger: your card, then >, then max and our two cards.'},
      same: {say: 'Almost! But when two are the same, you get a point too.', hint: 'Only the > sign, without =.'},
      wrong: {say: 'I tried it with a few cards. The point doesn’t go to the highest one.', hint: 'Your card first, then >, then max(cell(1).top.rank, cell(3).top.rank).'},
      more: {say: '', hint: 'Write: cell(7).top.rank > max(cell(1).top.rank, cell(3).top.rank)'},
    } as Said,
  },
  rest: {
    say: 'Now the same for me, and once more for Mia. And her card has to go back to the deck, too. You know how that goes, so I do it for you. All right?', fill: 'Yes, please, Sam!',
    his: 'Sam’s card is higher', hers: 'Mia’s card is higher',
  },
  look: {say: 'See? Three Ifs now, one for each of us. And all three cards go back to the deck.', next: 'Well done, Sam!'},
  words: {
    go: 'And my grandma? She reads the page How to play!', say: 'Here are still the words for two. Open this, and I write new ones.', ask: 'Here I write how it goes with three. All right?', fill: 'Yes, write them',
    about: 'For three: everybody plays a card, and the highest one gets the point.',
    what: 'A small card game for three. Everybody plays a card, and the highest card gets the point.',
    how: 'Goal:\n- Be the first with **3 points**.\n\nA round:\n- Press **Play a card**: the top card of the deck goes to your place.\n- The other two players play a card too.\n- The highest card gets the point. The ace is the highest card, then comes the king.\n- Is the highest card there twice? Nobody gets a point.\n\nThen the cards go back, the deck is shuffled, and the next round begins.',
  },
  startThree: {go: 'And now a real match, for three! Save & play.', say: 'You, me and Mia. Start!'},
  real: {
    say: 'You first, then I, then Mia. The highest card gets the point. First to 3!', next: 'Finish the chapter',
    his: ['Point for Sam! I beat you both.', 'Mine! I have {his-score} points now.', '{his-score} points for me. Look, Mia, that is how it goes!'],
    point: ['Point for you, {name}!', 'You beat us both! {score} points for you.', '{score} points for you. Mia looks at you with big eyes.'],
    hers: ['Point for Mia! She jumps on her chair.', 'Mia beats us both! {her-score} points for her.', '{her-score} points for Mia. Who taught her that? Oh. I did.'],
    same: ['The highest card is there twice! Nobody gets a point.', 'Twins at the top! Nobody gets a point.'],
    won: 'You won, {name}! Against the two of us! One more?', lost: 'I won! Mia, did you see that? One more?', mia: 'Mia won! Now she will tell it to everybody at home. One more?',
  },
  end: 'One button for everybody, {name}! Now my whole family can come. Only my finger hurts a little bit. In Three cards I press and press and press… Can’t the game do that?',
};

/** Chapter 13: Sam's finger hurts */
export const DEALS = {
  parts: {start: 'Cards at the start', missing: 'A full hand', buttons: 'No more buttons', play: 'Nothing to press'},
  hello: talks({
    title: 'Ouch, ouch, ouch!', say: 'Hello {name}! Mia went home, so today we play Three cards again, you and me. But look at my finger! It hurts. I press “Draw a card” all day!', mood: 'sad',
  }),
  who: {
    say: 'Three times when the game starts. And once more after every round. Press, press, press! And you have to press, too. Who could do that for us?',
    choices: [
      {label: 'Mia', say: 'I asked her. She says her finger hurts, too!', mood: 'laugh'},
      {label: 'The game', right: true, say: 'The GAME! It has no finger. So nothing can hurt! That is a very good idea.', mood: 'wow'},
      {label: 'Your other hand', say: 'My other hand holds my cards. Shall I hold them with my foot?', mood: 'think'},
    ] as readonly Choice[],
  },
  /** From where the cards come, and to whom they go: the same words at the start and after a round. */
  cards: {
    noFrom: {say: 'Cards fly. But from where?', hint: 'Press + Option. We say from where the cards come.'},
    from: {say: 'The cards have to come from the deck!', hint: 'The deck lies on cell 0. Press the grid and click it, or write: 0'},
    noTo: {say: 'The cards leave the deck… and where do they land?', hint: 'Press + Option. We say where the cards go.'},
    to: {
      [ME]: {say: 'One Do has to bring cards to YOU!', hint: 'Your hand is cell 8. Press the grid and click it, or write: 8'},
      [SAM]: {say: 'And one Do has to bring cards to ME!', hint: 'My hand is cell 2. Press the grid and click it, or write: 2'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
  },
  deal: {
    go: 'Come, we tell the game what to do!', elsewhere: 'We do it in Three cards. Open it up there!',
    talk: talks({
      title: 'When the game starts', say: 'One of our rules runs when the game starts: “Shuffle the deck”. That is just the right moment! First it shuffles, and then it gives out the cards.',
      picture: {kind: 'rule', when: 'the game starts', does: 'shuffle the deck, and give three cards to everybody'},
    }, {
      title: 'How many cards?', say: 'Move Cards moves one card. But I have a new option for you: Card Count. That is how many cards fly. So we need only one Do for a full hand!',
    }),
    say: 'Go on with our rule “Shuffle the deck”. After the shuffle everybody gets three cards!',
    lines: [{word: 'Do', say: 'move three cards from the deck (0) to your hand (8)'}, {word: 'Do', say: 'move three cards from the deck (0) to my hand (2)'}],
    good: 'Three for you, three for me. And nobody has to press anything!', name: 'But it is still called “Shuffle the deck”, and now it does more. Shall I write a new name?', note: 'Shuffle and deal',
    missing: {
      [ME]: {say: 'The deck is mixed. But your hand is still empty!', hint: 'Press Do, at the end of this rule, and pick Move Cards.'},
      [SAM]: {say: 'And me? My hand is still empty!', hint: 'Copy the Do for your cards: the small copy button beside it. Then only the 8 changes: I have cell 2.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    count: {
      none: {say: 'That brings one card. But a full hand has three!', hint: 'Press + Option, and pick Card Count. That is how many cards.'},
      empty: {say: 'Card Count is still empty. How many cards?', hint: 'Write: 3'},
      wrong: {say: 'That is not a full hand. Everybody gets three cards!', hint: 'Write: 3'},
    },
    order: {say: 'First the cards, and then the shuffle? Then we get the same cards in every game! Pull Shuffle Deck up, before them.', hint: 'Take Shuffle Deck at its dots, and pull it up, to the top.'},
  },
  start: {go: 'Now I want to see it. My finger, too! Save & play.', elsewhere: 'We play Three cards. Pick it up there!', say: 'Everybody is here? Press Start. And after that: no more pressing!'},
  look: {say: 'There they come, look! Three for you, and three for me. And my finger did nothing. Nothing at all!', next: 'Like magic!'},
  choose: {say: 'You first, {name}. Choose a card!', again: 'Choose a card, once more!', put: 'And now click your place.'},
  samChooses: 'And I take… this one! Now look what comes after the round.',
  missing: {
    same: 'The round is over. But look: you have two cards, and I have two cards. Do we have to press again? My poor finger! How many cards should the game give us now?',
    mine: 'The point is yours. But look: you have two cards, and I have two cards. Do we have to press again? My poor finger! How many cards should the game give us now?',
    his: 'The point is mine! But look: you have two cards, and I have two cards. Do we have to press again? My poor finger! How many cards should the game give us now?',
    choices: [
      {label: 'Three', say: 'Then you have FIVE cards! That doesn’t even fit into my hand.', mood: 'wow'},
      {label: 'One', say: 'One, yes, that is right now. But is it always one? I think there is an even better answer!', mood: 'think'},
      {label: 'As many as are missing', right: true, say: 'That is very clever! Then it is right every time, with one card or with three.', mood: 'wow'},
    ] as readonly Choice[],
  },
  refill: {
    go: 'Come, we go to our rules. There I show you a trick.',
    talk: talks({
      title: 'What is missing?', say: 'A full hand has three cards. Take away the cards that you have, and you know what is missing. Two cards in your hand? 3 - 2 is 1!',
      picture: {kind: 'formula', parts: [{code: '3', say: 'a full hand'}, {code: '-', say: 'without'}, {code: 'cards(8)', say: 'the cards that you have'}]},
    }, {
      title: 'A formula for a number', say: 'Until now our formulas said yes or no. This one says a number! So it can stand in every box where a number belongs. In Card Count, too.', mood: 'laugh',
    }),
    say: 'Go on with our rule “Who gets the point?”. When the deck is mixed again, at the very end, we both get what is missing.',
    lines: [
      {word: 'Do', say: 'move cards from the deck (0) to your hand (8), as many as are missing: three minus your cards'}, {word: 'Do', say: 'the same for my hand (2): three minus MY cards'},
    ],
    good: 'Now a hand is always full. And my finger has holidays!',
    missing: {
      [ME]: {say: 'The round is over, and you don’t get a new card.', hint: 'Press Do, at the very end of our rule, and pick Move Cards.'},
      [SAM]: {say: 'And me? I want a new card, too!', hint: 'Copy the Do for your card: the small copy button beside it. Then change the cells: my hand is cell 2, in both boxes.'},
    } as Readonly<Record<number, { say: string, hint: string }>>,
    count: {
      none: {say: 'One new card: that is right today. But we write what is always right: three minus the cards in the hand.', hint: 'Press + Option, and pick Card Count.'},
      empty: {say: 'Card Count is still empty. How many cards are missing?', hint: 'A full hand, minus the cards that are there. You know the word for them!'},
      one: {say: 'One: that is right today. But we write what is always right: three minus the cards in the hand.', hint: 'A full hand, minus the cards that are there. You know the word for them!'},
      three: {say: 'Three NEW cards after every round? Then the hand gets bigger and bigger!', hint: 'Take away the cards that are there already.'},
      other: {say: 'That looks into the wrong hand! It should count the cards of the hand that gets the new ones.', hint: 'Look at the number in the brackets. Your hand is cell 8, and mine is cell 2.'},
      have: {say: 'That is how many cards are there. But we want to know how many are missing!', hint: 'A full hand, minus the cards that are there.'},
      backwards: {say: 'The other way round! First the three, then minus.', hint: 'A full hand, minus the cards that are there.'},
      unfinished: {say: 'Your formula is not finished.', hint: 'A full hand, minus the cards that are there.'},
      word: {say: 'I don’t know the word “{word}”.', hint: 'You need the word for the cards on a cell. You know it from the buttons!'},
      wrong: {say: 'That is not always right. Try it with two cards in the hand: then one is missing.', hint: 'A full hand, minus the cards that are there.'},
    } as Readonly<Record<string, { say: string, hint: string }>>,
    more: {[ME]: 'Write: 3 - cards(8)', [SAM]: 'Write: 3 - cards(2)'} as Readonly<Record<number, string>>,
    order: {say: 'New cards, and only then the shuffle? Then you get the card back that you just played! Pull this step down.', hint: 'Take this step at its dots, and pull it down, below Shuffle Deck.'},
  },
  rulesGo: {
    say: 'And now? Nobody needs our two buttons any more! First we throw away their rules, “Draw a card” and “Sam draws”. Press the bin beside the first one!',
    one: 'Bye-bye! And now the other one.', apply: 'Both are gone. Now Apply!',
  },
  buttonsGo: {
    go: 'Look up there: Checks is orange! It says: “Button "Draw a card" has no rule, so it does nothing.” So the buttons go, too!',
    say: 'Here they are. My finger doesn’t want to see them any more! Press the bin.', one: 'One more!', apply: 'No buttons at all! Apply, and my finger is happy.',
  },
  words: {go: 'And what does my grandma read on the page How to play? “Press Draw a card”! She will look for that button all day.', say: 'There is no button any more. Shall I write it new?', fill: 'Yes, please'},
  lines: [
    {was: '- Press **Draw a card** until you hold three cards. Only you see them.', is: '- You hold three cards. Only you see them.'},
    {was: 'and the deck is shuffled. The other cards stay in your hand.', is: 'and the deck is shuffled. You keep your other cards, and you get a new one.'},
  ],
  startReal: {go: 'And now a whole match without one button. Save & play!', say: 'Everybody is here? Start!'},
  real: {
    say: 'Look at the table: no button anywhere! Only cards, you and me. First to 3!', next: 'Finish the chapter', put: 'And now click your place.',
    his: ['Point for Sam! And a new card, just like that.', 'Mine! {his-score} to {score}.', '{his-score} points for me. My finger says thank you!'],
    point: ['Point for you! {score} to {his-score}.', 'Uh, a good one! {score} to {his-score}.', '{score} points for you. And a new card, too!'],
    same: ['The same! Nobody gets a point.', 'Twins! Nobody gets a point. But everybody gets a card.'],
    won: 'You won, {name}! And you didn’t press one button. One more?', lost: 'I won! With a finger that hurts! One more?',
  },
  end: 'No buttons, and the cards come by themselves! That is how good card games work. Oh, and Mia has an idea for the next time: “Why is a card only high or low? I want a card that DOES something!” Hm…',
};

/** Chapter 14: Power cards */
export const POWER = {
  parts: {value: 'The third kind', points: 'Who gets how many?', more: 'More than 2', play: 'A lucky match'},
  hello: talks({
    title: 'A letter from Mia', say: 'Hello {name}! Mia wrote to us: “Why is a card only high or low? I want a card that DOES something!” She is right. So today we make a card with a power!', mood: 'wow',
  }, {
    title: 'My lucky number', say: 'I know which one: the 7! It is my lucky number. Whoever wins a round with a 7 gets TWO points. With every other card it is one, as always.', picture: {kind: 'cards', cards: ['7♥', '7♠', '7♦', '7♣']},
  }),
  add: {
    elsewhere: 'A new variant starts with what is on the screen. This time that should be Three cards. Open it up there!',
    say: 'We make one more way to play, and it starts with our Three cards. You know how it goes: + Variant!', ask: 'And this one I call Power cards. All right?', fill: 'Yes, please', create: 'And Add!', again: 'Power cards is gone. Once more, please: + Variant!',
  },
  value: {
    go: 'Now every card needs a number of its own. That lives on the page Deck!', elsewhere: 'We do it in Power cards. Open it up there!',
    talk: talks({
      title: 'The third kind', say: 'Do you remember? A variable belongs to the game, to a player, or to a card. “Later, I promise”, I said. And now is later!',
      picture: {kind: 'list', lines: [{icon: 'public', say: 'Game: one number for everybody, like Round'}, {icon: 'person', say: 'Each player: everybody has their own, like Score'}, {icon: 'style', say: 'Each card: every card has its own!'}]},
    }, {
      title: 'Which cards?', say: 'First we say what every card gets. And then, which cards get something else. For that we ask a card a question. “this” is the card that we ask.',
      picture: {kind: 'formula', parts: [{code: 'this', say: 'the card itself'}, {code: '.Rank', say: 'how high it is'}, {code: '= 7', say: 'is it a 7?'}]},
    }),
    tells: tells({at: 'deck.add-value', say: 'Here! It gives every card something new: a number that belongs to it.'}),
    boxes: 'There they are, our Points! “Value for every card” is for all of them. And “Add Exception” is for the cards that get something else.',
    say: 'Give every card its points, {name}!',
    lines: [{word: 'Points', say: 'a new value for the cards'}, {word: 'Value for every card', say: '1'}, {word: 'Exception', say: 'cards where this.Rank = 7 get 2'}],
    good: 'Every card has one point now, and every 7 has two!',
    none: {say: 'The cards have no new value yet.', hint: 'Press Add a value.'},
    many: {say: 'Now every card has two new numbers. One is enough!', hint: 'Press the bin of the one that we don’t need.'},
    name: {say: 'This one is called {name}. But our rule will ask for Points!', hint: 'Press its bin. Then add it once more, and it gets the right name.'},
    part: 'The numbers of the cards are in the part Values. Open it!',
    first: {say: 'Which cards get something else? Ask the card whether it is a 7.', more: 'Write: this.Rank = 7'},
    every: {say: 'It says {number} for every card. But every card should give one point!', hint: 'Write what every card has: one point.', more: 'Write: 1'},
    empty: {say: 'How many points has a card? It doesn’t say.', hint: 'Write what every card has: one point.', more: 'Write: 1'},
    noSeven: {say: 'And the 7? It has one point, like all the others.', hint: 'Press Add Exception. An exception is for cards that get something else.'},
    when: {
      empty: {say: 'The exception doesn’t say which cards it is for.', hint: 'Ask the card whether it is a 7.'},
      unfinished: {say: 'That is not a whole question yet.', hint: 'Ask the card whether it is a 7.'},
      word: {say: 'I don’t know the word “{word}”.', hint: 'The card that we ask is called “this”. And its height is “.Rank”.'},
      other: {say: 'Those are other cards! My lucky number is 7.', hint: 'Ask the card whether it is a 7.'},
      not: {say: 'That is every card, only not the 7!', hint: 'Ask the card whether it is a 7.'},
      wrong: {say: 'I asked all the cards, and not only the 7 said yes.', hint: 'Ask the card whether it is a 7.'},
    } as Readonly<Record<string, { say: string, hint: string }>>,
    ask: 'Write: this.Rank = 7',
    gets: {say: 'And what does a 7 get? It doesn’t say.', hint: 'Two points!', more: 'Write: 2'},
    getsOther: {say: 'A 7 should get two points, not {number}!', hint: 'Two points!', more: 'Write: 2'},
    extra: {say: 'There is one exception too many.', hint: 'Press the × beside the one that we don’t need.'},
  },
  show: {
    say: 'Hm, but nobody can see it! Do you remember? I promised you points on the table, for everybody, on the cards themselves. Press “Show it on the card”!', tab: 'Our Points are in the part Values.', open: 'Open our Points again.',
    pick: 'So many! Each one plays on your own card. Which one do you like best?',
  },
  placed: {
    tells: tells({at: 'deck.on-card', say: 'There it is! You can pull it to another place on the card. But in your hand, the next card lies on its right side!'}, {at: 'deck.change-look', say: 'And if you want another look: here!'}),
    say: 'Make it as you like. From now on, everybody sees how much a card is worth!', next: 'Done, I like it', tab: 'Your card is in the part On the card.',
  },
  points: {
    go: 'The cards know their points. But our rule doesn’t! It still gives one point, always. Come, to Rules!',
    talk: talks({
      title: 'How many points?', say: 'You know this formula already: it found out how high a card is. At its end you can write our new word, and it says how many points the card has!',
      picture: {kind: 'formula', parts: [{code: 'cell(7)', say: 'your place'}, {code: '.top', say: 'the card that lies on top'}, {code: '.Points', say: 'its points'}]},
    }),
    say: 'In “Who gets the point?” there are two Ifs. In both of them, the Amount should be the points of the card that won!',
    lines: [{word: 'Your card is higher', say: 'Amount: the points of your card, on cell 7'}, {word: 'My card is higher', say: 'Amount: the points of my card, on cell 1'}],
    good: 'Now a lucky card brings luck!',
    none: {[ME]: {say: 'You still get one point, whatever card won.', hint: 'In your If: press + Option, and pick Amount.'}, [SAM]: {say: 'And I still get one point, whatever card won.', hint: 'In my If: press + Option, and pick Amount.'}} as Readonly<Record<number, { say: string, hint: string }>>,
    wrong: {
      empty: {say: 'Amount is empty.', hint: 'Ask the card that won for its points.'},
      one: {say: 'That gives one point, whatever card won.', hint: 'Ask the card that won for its points.'},
      two: {say: 'Two points for EVERY card? Only the 7 is lucky!', hint: 'Ask the card that won for its points.'},
      other: {say: 'Those are the points of the other card! It lost.', hint: 'Look at the number in the brackets. Your card is on cell 7, and mine is on cell 1.'},
      rank: {say: 'Then a king gives thirteen points! That is how high it is. We want its Points.', hint: 'At the end comes our new word: .Points'},
      unfinished: {say: 'Your formula is not finished.', hint: 'Ask the card that won for its points.'},
      word: {say: 'I don’t know the word “{word}”.', hint: 'First the cell, then the card on top, and then our new word: .Points'},
      wrong: {say: 'I tried it with a few cards, and that is not how many points the card has.', hint: 'Ask the card that won for its points.'},
    } as Readonly<Record<string, { say: string, hint: string }>>,
    more: {[ME]: 'Write: cell(7).top.Points', [SAM]: 'Write: cell(1).top.Points'} as Readonly<Record<number, string>>,
  },
  start: {go: 'I want to see it! Save & play.', elsewhere: 'We play Power cards. Pick it up there!', say: 'Everybody is here? Press Start!'},
  look: {say: 'Look at your cards: two points for the 7! And as soon as a card lies on the table, everybody can see what it gives. I promised it!', next: 'You did!'},
  choose: {say: 'And you have a 7, {name}! Lucky you. Play it, and we see what happens!', again: 'Choose a card, once more!', put: 'And now click your place.'},
  samChooses: 'Hm. My cards are so small today… I take this one.',
  two: {
    same: 'Nobody gets a point! Keep your 7 for a good moment.', mine: 'TWO points! With ONE card! That is a real power card, {name}.', one: 'One point for you. And your 7 is still in your hand. That one gives two!',
    his: 'The point is mine! But your 7 is still in your hand. That one gives two!', next: 'I like my 7!',
  },
  four: {
    say: 'And now think with me. You have 2 points, and you win with a 7 once more. How many points do you have then?',
    choices: [
      {label: 'Three', say: 'Two, and then two more… My grandma takes her fingers for that. Try it!', mood: 'laugh'},
      {label: 'Four', right: true, say: 'FOUR! And when does our game end? When a Score IS 3. But 4 is not 3! Nobody wins, and we play until tomorrow.', mood: 'wow'},
      {label: 'Twenty-two', say: 'Hihi! That is a 2 beside a 2. I want that, too!', mood: 'laugh'},
    ] as readonly Choice[],
  },
  more: {
    go: 'Quick, we repair it before my grandma needs her bed. Rules!',
    say: 'Our rule “First to 3 wins” waits until a Score is 3. Make it win with MORE than 2. Then 3 is good, and 4 is good, too!',
    lines: [{word: 'When', say: 'Variable: Score, Greater Than 2'}],
    good: 'With 3 or with 4, now somebody wins!',
    equal: {say: 'It still waits for a 3, and only for a 3.', hint: 'Open the list where Equal To stands, and pick Greater Than.'},
    none: {say: 'Now it waits for nothing. Every new point ends the game!', hint: 'Press + Option, and pick Greater Than.'},
    empty: {say: 'Greater than what? The box is empty.', hint: 'More than 2. Then 3 is enough!', more: 'Write: 2'},
    three: {say: 'More than 3? Then 3 points are not enough!', hint: 'More than 2. Then 3 is enough!', more: 'Write: 2'},
    other: {say: 'We said: 3 points, or more.', hint: 'More than 2. Then 3 is enough!', more: 'Write: 2'},
  },
  words: {
    go: 'And somebody has to tell my grandma about the 7. How to play!', say: 'The lucky 7 is not in the words yet. Shall I write it?', fill: 'Yes, please',
    about: 'Like Three cards, but whoever wins with a 7 gets two points.',
  },
  what: [{was: 'The higher card gets the point.', is: 'The higher card wins, and a 7 gives two points.'}],
  lines: [
    {was: '- Be the first with **3 points**.', is: '- Be the first with **3 points** or more.'},
    {was: 'The higher card gets the point.', is: 'The higher card gets the points that stand on it: **one**, and on a 7 **two**.'},
  ],
  startReal: {go: 'Done! And now a whole match. Save & play!', say: 'Everybody is here? Start!'},
  real: {
    say: 'Do you play your 7 at once, or do you wait until my card is small? You choose! First to 3.', next: 'Finish the chapter', put: 'And now click your place.',
    his: ['Mine! {his-score} to {score}.', 'Thank you very much! {his-score} points for Sam.', 'Hihi, {his-score} for me and {score} for you.'],
    point: ['Yours! {score} to {his-score}.', 'Uh, a good one! {score} to {his-score}.', '{score} for you, and {his-score} for me.'],
    same: ['The same! Nobody gets a point.', 'Twins! Nobody gets a point, not even a lucky one.'],
    won: 'You won, {name}! Are you lucky, or are you clever? One more?', lost: 'I won! My lucky number… One more?',
  },
  end: 'A card with a power, and you made it, {name}! You know variables, rules, buttons, clocks, variants… I can’t teach you much more. So next time YOU are the boss: we make your own game!',
};

/** Chapter 15: Your own game. In a room of his own, with all of the builder: Sam has ideas, and nothing to check. */
export const OWN = {
  parts: {begin: 'You are the boss', build: 'Whatever you like', play: 'We play it'},
  hello: talks({
    title: 'You are the boss!', say: 'I have nothing left to teach you, {name}. Now you know all that my grandma told me! So today we make YOUR game. You say what happens, and I only watch.', mood: 'wow',
  }, {
    title: 'The real builder', say: 'From now on, all of it is there, also what I never showed you. Just try it!',
    picture: {kind: 'list', lines: [{icon: 'bolt', say: 'More features: teams, questions, functions …'}, {icon: 'menu_book', say: 'The ? up there: the guide knows every word'}, {icon: 'group', say: 'Invite: now your friends can come in, too'}]},
  }),
  start: {
    say: 'What do we begin with?',
    choices: [
      {label: 'High Card', right: true, starts: {chapter: 14}, say: 'Good old High Card! One card for you, one for me. And now it is yours.', mood: 'laugh'},
      {label: 'Power cards', right: true, starts: {chapter: 14, variant: 'power-cards'}, say: 'With the lucky 7! Three cards in the hand, a clock, and all of it is yours now.', mood: 'laugh'},
      {label: 'An empty table', right: true, starts: {chapter: 0}, say: 'Nothing on it, not one card! You are brave. And I have a lot of ideas, if you need one.', mood: 'wow'},
    ] as readonly Choice[],
  },
  name: {say: 'Every game needs a name. How do you call yours? Write it up there!', named: '“{game}”! I want to play that at once.', next: 'Go on', builder: 'The name stands in the builder. Press Build.'},
  build: {
    say: 'And now it is your turn. Change whatever you like! I have time. And when you need an idea, ask me.', next: 'I want to play it!',
    table: 'You can play, and then build some more. That is how every game is made!',
  },
  /** What he says of something new in the game. (The lines take turns.) */
  sees: {
    rule: ['A new rule! What does it do? No, don’t tell me. I want to see it!', 'One more rule! My grandma would be proud of you.'],
    fewer: ['Fewer rules? Good! Then I can remember them.'],
    deck: ['Other cards! I want to see who wins now.'],
    chair: ['One more chair! For my sister?', 'And one more! It will be loud here.'],
    board: ['So much room! What comes there?'],
    look: ['Ooh, pretty! Almost as pretty as me.', 'That looks good!'],
    variable: ['A new variable! You remember something, and I forget it.'],
    button: ['A new button! Can I press it?'],
    timer: ['A clock? Not again! Hihi.'],
    permission: ['Oh, now I can’t do what I want any more.'],
    feature: ['That one I never tried. Tell me how it is!'],
  } as Readonly<Record<string, readonly string[]>>,
  /** In this order, each only when there is something for it in the game. */
  ideas: {
    board: 'First the board: how big is your table? And where does the deck lie?',
    deck: 'Which cards are in your game? All 52, or only the red ones?',
    seats: 'You play alone so far. Who sits there, too?',
    act: 'What can a player do? Make a button for it. Or he moves the cards by hand!',
    rule: 'And when a card lies on the table, what happens then? That is a rule.',
    longer: 'Is the match over too fast? In “First to 3 wins” you can write another number!',
    hands: 'What if everybody has five cards? Look for the 3 in “Shuffle and deal”. And then in the rule that fills up the hands!',
    power: 'What if the king is a power card, too? One more exception, and he gives three points!',
    small: 'What if the smaller card wins? Then my 2 is the best card of all!',
    secret: 'What if nobody knows who is winning? Make the Score a secret!',
    cards: 'What if the same card is there twice? Add some cards once more!',
    look: 'And how does it look? Another table, another back, another color: it is your game!',
    more: 'Look into More features! There are things in it that I never showed you.',
    guide: 'You don’t know a word? The guide knows all of them.',
    checks: 'Does all of it work? The checks up there know!',
    how: 'And how does a friend know what to do? Write it in How to play!',
  },
  play: {say: 'Then let us play it! Save & play. And it stays in My games, on the first page.'},
  seats: {
    say: 'These chairs are for your friends: press Invite, and send them the link. And when nobody has time, play against bots! They are my cousins, and they can play every game. Yours, too.',
    alone: 'Only one chair, and it is yours! So you play alone, and I watch.', all: 'Nobody is missing. Start the game!', back: 'Your game waits at the table. Come!',
  },
  match: {
    say: 'Your own game, {name}! And I am so curious. Show me how it goes!', next: 'Finish the chapter',
    won: 'You won, in your own game! You know the rules best.', lost: 'Hihi, they beat you in your own game! That happens to me, too.', over: 'That was it! And how was it?',
    builder: 'Something is not good yet? Then repair it, and Save & play once more. That is how every game is made!',
  },
  end: 'Here is the Joker, {name}! A Joker can be everything, just like a game of yours. I am so proud of you. And when you miss me, I am on the first page!',
  /** Instead of the words of the other chapters, where he could stop or begin again: here it is his room, and his game. */
  leaving: 'Do you want to go on without me? Your game stays as it is.', stay: 'Stay with me!', alone: 'I go on alone', goOn: 'Go on with my game',
};

/** The part of the first page, and the card after a chapter. */
export const HOME = {
  title: 'Learn with Sam',
  begin: "Hi! I'm Sam. Let's make a card game together. It takes a few minutes, and you can't break anything.",
  goOn: 'Welcome back! Next is chapter {chapter}: {title}',
  waiting: 'You did all my chapters! When you miss me, press one of the cards.',
  gone: 'Oops, our table is gone! No problem, we just begin chapter {chapter} again: {title}',
  full: 'So many players are learning right now that all my tables are taken! Try again in a few minutes.',
  closed: "I can't open a new table for a moment. Try again in a few minutes!",
  phone: 'Making games needs a big screen. Come back on a computer, and we make one together!',
  /** (Whoever goes on with a later chapter isn't asked for the name again.) */
  seen: 'The maker of this app sees your name and how far you come.',
  whatWeKeep: 'What we keep',
  soon: 'Coming soon',
  start: 'Start',
  next: 'Go on',
  anew: 'Begin again',
  again: 'Play it again',
  done: 'Chapter {chapter} is done',
  oneCard: 'Your first card!',
  cards: '{count} cards already!',
  allCards: 'All {count} cards are yours!',
  home: 'To the first page',
};
