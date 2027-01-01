/**
 * v0.63: how a chapter of the tutorial is written down. A chapter is data: steps with what Sam says (in the middle or from his
 * strip), what he hands out, the place that lights up, when the step is done, and what the player builds himself and Sam checks.
 * walk.ts decides from it what is shown; the tutorial component shows it.
 */

/** Sam's face. */
export const MOODS = ['smile', 'laugh', 'wow', 'think', 'sad'] as const;
export type Mood = typeof MOODS[number];

/** A card as it lies on top of a cell, as the player sees it. */
export interface SeenCard {
  name: string;
  faceUp: boolean;
}

/** The table as it is now, from the seat the player looks from. */
export interface TableNow {
  /** The builder's game changed since it was sent here (or it was never sent): Save & play brings the new one. */
  old: boolean;
  started: boolean;
  /** Which way we play: the variant's id ('': the game itself). */
  variant: string;
  /** The game is over, and the last cards came to rest. */
  ended: boolean;
  /** Nothing can be played for the moment, whoever's turn it is: cards still move, a rule has a pause, or the game is over. */
  busy: boolean;
  /** Which game of this room it is: another number, a new one began. */
  game: number;
  /** The seat the player sits on (null: none). */
  seat: number | null;
  /** Sam is in the room, and on this seat (null: he stands, or somebody plays from his seat). */
  sam: { seat: number | null } | null;
  /** So is his sister Mia. */
  mia: { seat: number | null } | null;
  won: readonly number[];
  cards(cell: number): number;
  top(cell: number): SeenCard | null;
  /** How many cards lie in every cell, and all that is counted: two tables that say the same lie the same. */
  lay(): string;
  /** The player holds a card of this cell: picked up with a click, or on its way with the pointer. */
  picked(cell: number): boolean;
  /** What a variable shows; `player`: whose. */
  value(name: string, player?: number): number;
  /** A panel's copy lies on the table ("Players", "Variables"). */
  shown(title: string): boolean;
  /** The panels on the table can be moved now. */
  arranging: boolean;
  /** A clock runs. */
  clock: boolean;
  /** This player (the player, or Sam) tried to move a card by hand in this step, and the game didn't let him. */
  refused(player: number): boolean;
}

/** What the app shows and holds now: a step is done when this is as it should be, never because a button was pressed. */
export interface State {
  /** The player's name. */
  player: string;
  /** Open now: a page of the builder (its id in the menu) or "table". */
  page: string;
  /** The game as applied, and as it would be with the edits of the open page. */
  game: any;
  draft: any;
  /** The open page has edits that are not applied. */
  edited: boolean;
  /** The variant that is open in the builder ('': the game itself): `game` is then the full game of that one. */
  variant: string;
  table: TableNow;
  theme: string;
  /** A dialog is open. */
  dialog: boolean;
  /** The player pressed this place in this step. */
  pressed(ref: string): boolean;
}

export type Check = (now: State, before: State) => boolean;

/** Something lights up. Of a step's lights the first one that has its turn does. */
export interface Light {
  /** A place (shared/places), or several at once. */
  at: string | readonly string[] | ((now: State) => string | readonly string[]);
  /** Its turn (left out: always). */
  when?: Check;
  /** Its turn only while it is on the page (what a dialog or a menu shows). */
  there?: boolean;
  /** Its turn only while the list or the board of this box hangs open (and not another one's). */
  of?: string | ((now: State) => string);
  /** Its turn only until this is on the page ("board.lies:fan": what a list has now). */
  unless?: string;
  /** A tool to hold: once it is pressed in, the next light has its turn. */
  hold?: boolean;
  /** Until it was pressed once. */
  once?: boolean;
  /** To look at, not to press. */
  look?: boolean;
  /** What Sam says while it is lit (left out: what the step says). */
  say?: string;
  /** In a task, asked for another hint while it is lit. */
  more?: string;
  /** What he calls it (left out: the name of the place). */
  name?: string;
}

/** One thing the click on "Fill it in" does on the page, as a hand would. */
export type Filling =
  | { type: string, text: string }
  /** The list then has just these picked. */
  | { pick: string, options: readonly string[] };

/** One click at Sam that does the typing: a name or a description. What the game does, the player makes himself. */
export interface Fill {
  label: string;
  /** Only while this holds (the fields are there, and not filled yet). */
  when?: Check;
  fields: readonly Filling[] | ((now: State) => readonly Filling[]);
  /** To press when the first of the fields isn't on the page. */
  without?: string;
  /** Written, once this can be pressed: then the lights have their turn. */
  until?: string;
  /** What Sam says while it is offered (left out: what the step says). */
  say?: string;
  /** He does it in the game itself, as the player did it just before (the same once more, for the others). Then he writes nothing. */
  makes?(game: any): void;
}

/** An answer to Sam's question. A wrong one only gets a joke. */
export interface Choice {
  label: string;
  right?: boolean;
  /** As good as the right one: the chapter then goes on with this step. */
  to?: string;
  say?: string;
  mood?: Mood;
  /** The player's own game then begins with this one of ours: as this chapter left it, and as this variant of it is played (0: with an empty table). */
  starts?: { chapter: number, variant?: string };
}

/** Something the player could try in a game of his own. Each press on "Give me an idea" brings the next one that fits. */
export interface Idea {
  /** Where he would do that: lit until he is there. */
  at: string;
  say: string;
  /** There is something for it in this game (left out: always). */
  when?(game: any): boolean;
}

/** Said instead of the step's own words, while it holds. */
export interface Aside {
  when: Check;
  say: string;
  mood?: Mood;
  light?: readonly Light[];
}

/** Said when it happens, until something else is said. The lines take turns. */
export interface Remark {
  when: Check;
  /** Said this much later (ms): the table knows before the cards have landed. */
  after?: number;
  say: readonly string[];
  /** Each of them only once. */
  once?: boolean;
  mood?: Mood;
}

/** A small picture beside what Sam says in the middle. */
export type Picture =
  /** Cards: "7♥", "back". */
  | { kind: 'cards', cards: readonly string[] }
  /** `like`: in the colour that the page Checks gives it. */
  | { kind: 'list', lines: readonly { icon: string, say: string, like?: 'error' | 'warning' }[] }
  /** A board with its cell numbers; `cells`: what lies where, and in which of the players' colours. */
  | { kind: 'board', cols: number, rows: number, cells: Readonly<Record<number, { say: string, whose?: 'mine' | 'his' | 'nobody' }>> }
  /** `words`: what stands over its two halves (left out: When and Do). */
  | { kind: 'rule', when: string, does: string, words?: readonly [string, string] }
  /** A formula in its pieces, with what each says in words under it. */
  | { kind: 'formula', parts: readonly { code: string, say: string }[] };

/** One page of what Sam says in the middle, big, with the app dimmed behind him. */
export interface Talk {
  title?: string;
  /** (A line that begins with a word of the rule in the picture, "When: ...", has it in its colour.) */
  say: string;
  mood?: Mood;
  picture?: Picture;
  /** The places these words explain (tests/tutorial.test.mjs: nothing is handed out that nobody explains). */
  about?: readonly string[];
  /** "Read more" opens the guide at the part about this place. */
  more?: string;
}

/** One line about something on the page, with a ring around it. */
export interface Tell {
  at: string | ((now: State) => string);
  say: string;
  /** Said instead while this holds. */
  or?: { when: Check, say: string };
  mood?: Mood;
  /** Sam invites him to try it: what the step needs works already while he speaks of it. */
  tries?: true;
  /** Still worth saying when the player was faster and had done the step by then: a page more in the next talk. */
  missed?: string;
}

/** Something that is not right yet in what the player makes, with the place to press next. */
export interface Finding {
  /** What it is: while it is the same one, the player hasn't mended it. */
  key: string;
  /** The line of the task it belongs to. */
  line: number;
  /** After "Check my work": what is wrong. */
  say: string;
  /** After "Give me a hint": what to do next. */
  hint: string;
  /** Asked for another hint about the same thing: what to write, letter by letter. */
  more?: string;
  light: readonly Light[];
}

/** What the player makes himself with the real controls, and Sam checks. */
export interface Task {
  /**
   * The rule of the finished game this task goes on with: its own parts stay as they are, more can be added. (Every other thing
   * that was there when the step began is finished: finished.ts.)
   */
  goesOn?(game: any): any;
  /** Cells that were used before, and that this task changes. */
  cells?: readonly number[];
  /** What it should do: "When" the button is pressed, "Do" move a card. */
  lines: readonly { word: string, say: string }[];
  /** What isn't right yet in the game with the edits of the open page; the first is the next to mend. */
  check(now: State): Finding[];
  /** What Sam says by himself the moment it is so on the page, and as long as it is: what the page did there, and the way out of it. */
  notes?: readonly Aside[];
  /** Said when all is right; then Sam asks whether he may give it a name (when it has one), and does it whatever the answer is. */
  good: string;
  name?: {
    ask: string | ((game: any) => string);
    choices: readonly Choice[];
    has(game: any): boolean;
    fields(now: State): readonly Filling[];
  };
}

/** Handed out within a step, once the player has come to it. */
export interface Later {
  gives: readonly string[];
  when: Check;
  /** Said when it has landed. */
  say: string;
}

export interface Step {
  id: string;
  /** Where it happens: a page of the builder, "builder" (any page of it), "lobby" (the table before the game starts), "table", or anywhere. */
  on: string;
  /** In which variant, by its id (left out: the game itself): that one is open in the builder, or it is the one we play. */
  in?: string;
  /** Said while another one is open (left out: a short line with its name). */
  elsewhere?: string;
  /** It makes the variant with this id: done, whichever is open then. */
  opens?: string;
  /** {name}: the player; {mine} and {his}: the cards on the table; {round}, {score}, {his-score}. */
  say?: string;
  mood?: Mood;
  /** Said on the way to its page; `way`: in the builder already, when the way began at the table. */
  go?: string;
  way?: string;
  /** Said in the middle first, once its page is open. */
  talk?: readonly Talk[];
  /** What Sam hands out here: places, pieces of the lists, pages of the menu. It is there from now on, in later chapters too. */
  gives?: readonly string[];
  /** What he hands out while the player is at work here. */
  later?: readonly Later[];
  /** Then a line about each of these, one after the other. */
  tells?: readonly Tell[];
  light?: readonly Light[];
  /**
   * Said instead of `say` when the player comes through here a second time (redo): one short line. What was handed out, told or
   * explained the first time isn't again.
   */
  again?: string;
  /** What can be pressed here besides what lights up. (On a page where the player builds something, all of it but the finished things.) */
  works?: readonly string[] | ((now: State) => readonly string[]);
  /** What comes first, when the player presses something else: "Not now, first {first}!" (left out: what is lit, by its name). */
  first?: string;
  /** The game (or the table) is as it should be. Left out: the player reads and presses `next` (or the talk was all of it). */
  done?: Check;
  /**
   * What the step shows was repaired before he came to it, so there is nothing left to do or to see: it is left behind, with this
   * line (left out: without a word, for the steps after the one that said it). `before`: the game as it was when the step began.
   */
  mended?: { when: Check, say?: string };
  /** The one thing Sam keeps the player off here ("button:1", as the pages mark it), with words of his own. */
  handsOff?: { thing(now: State): string, say: string };
  /** Done with the edits of the open page already: the step after it brings the Apply. */
  unapplied?: boolean;
  /** What of it must stay, when that is less than `done`. */
  keeps?: Check;
  /**
   * What a step made in the builder stays, for the rest of the tutorial: when it is gone, Sam offers to put it back. `until`:
   * only up to this step, which changes it ("joins/open": of a later chapter).
   */
  until?: string;
  /**
   * What it made may go (an edit not applied yet, a card on a table that starts again): up to this step ("end": all of them) the
   * tutorial then goes back here to do it again.
   */
  redo?: string;
  next?: string;
  /** The player types their name here. */
  asksName?: boolean;
  /** Sam wants the invite link of this room. */
  asksLink?: boolean;
  fill?: Fill;
  /** A question first: only after the right answer the fill runs, and the step can be done. */
  choices?: readonly Choice[];
  task?: Task;
  asides?: readonly Aside[];
  /** Sam is caught here: that is heard with the step's own words. */
  caught?: boolean;
  /**
   * Something he changes in the game while the player looks elsewhere: once, when its page opens (not when it is done again).
   * `until`: he breaks it on purpose, and in this step the player repairs it. As long as nobody misses what he broke, and it is the
   * player's to change; all the rest stays as it is.
   */
  trick?: { when: Check, does(game: any): void, until?: string };
  /** The panels on the table can be moved here; when it is over they lie still again. */
  arranges?: boolean;
  remarks?: readonly Remark[];
  ideas?: readonly Idea[];
  /** What Sam says once the page is right and only Apply is missing. */
  apply?: string;
  /** It happens on another seat than the player's own (null: on any). */
  seat?: number | null;
  /** Sam comes into the room by himself and takes his seat, if he isn't there. 'again': only when he sat there before, and lost it. */
  samComes?: boolean | 'again';
  /** And Mia comes with him. */
  miaComes?: boolean;
  /** Sam presses this player action of his (its number), when it is there. */
  samPlays?: (now: State) => number | null;
  /** And Mia this one. */
  miaPlays?: (now: State) => number | null;
  /** Or he moves a card by hand (`card`: "2♦", if he has it; else any). `refused`: the words over his card when the game doesn't let him. */
  samMoves?: (now: State) => { from: number, to: number, card?: string, refused?: string } | null;
  /**
   * The cards on top of the deck from now on, until another step says others ([]: the deck as it comes). One entry a round, the
   * first card on top: "5♥ 9♠" is there when a game begins, the next entry after the next shuffle; after the last one every
   * shuffle is real. The player's own shuffle runs as always, they are laid on top after it. Sam's words still go by what really
   * lies there.
   */
  deck?: readonly string[];
  /** Milliseconds between done and the next step: time to see what happened (left out: a moment). */
  rest?: number;
}

export interface Chapter {
  /** Its name in the code (chapters.ts has its number, title and card). */
  key: string;
  /** In a real room, with a game of the player's own: nothing is hidden, held back or put back, others can come in, and nobody knows the cards. */
  own?: true;
  /** Said on the card at the end. */
  end: string;
  /** Its parts, each from the step it begins with: what "Do this part again" goes back to. */
  parts: readonly { from: string, name: string }[];
  steps: readonly Step[];
}

/** The app's looks, as its menu calls them (shared/services/theme.service.ts). */
export const LOOKS = ['Felt Lounge', 'Arcade Night', 'Paper'] as const;

/** The two seats of the tutorial's game, and the third one of the variant for three. */
export const ME = -1, SAM = -2, MIA = -3;
/** Who the app plays, as the room calls them. */
export const GUESTS = [{player: SAM, name: 'Sam'}, {player: MIA, name: 'Mia'}] as const;
