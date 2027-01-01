import {ClockView, TimerView} from "../../../shared/table-value/timers";
import {BoardSettings} from "../../../shared/functions/board-size";
import {GridItem} from "./grid-item";
import {ManualTrigger} from "../../../create-game/namespace/classes/manual-trigger";
import {Player} from "../../../create-game/namespace/classes/player";
import {Team} from "../../../create-game/namespace/classes/team";
import {VariableValue} from "../../../create-game/namespace/classes/variable";
import {BotIntention, MoveSource} from "./moves";
import {Appearance} from "../../../shared/services/theme.service";
import {Card} from "./card";
import {PickingView} from "./picking";
import {Refusal} from "./early-move";
import {EffectName} from "../../../shared/effects/library";
import {Ends} from "../../../shared/effects/timing";
import {GameMessage, VoteGiven} from "../../../shared/models/classes/game-message";

export enum CardMotionKind {
  Move = 0,
  Shuffle = 1,
  /** A Pause action: the board holds still for `seconds`. */
  Pause = 2,
  /**
   * Change Visibility (v0.38): the card at place `index` of cell `from` turns over where it lies. Only sent to viewers
   * whose view of it changes; `faceUp` is how they see it afterwards, `card` its face.
   */
  Flip = 3,
  /** v0.56: somebody looked at the card at place `index` of cell `from`, which this viewer can't see. */
  Peek = 4,
  /** v0.59: the step has an effect (`effect`); it moves no card. */
  Effect = 5,
}

/** v0.59: a spot an effect comes from or goes to: a card by its cell and place, a cell, a player's plate or a value. */
export interface EffectSpot {
  cell?: number | null;
  place?: number | null;
  player?: number | null;
  variable?: number | null;
  text?: string | null;
  /** A card in front: its face, when this player gets to see it. */
  card?: Card | null;
}

/** v0.59: a step's effect as this viewer sees it (shared/effects). */
export interface EffectView {
  kind: EffectName;
  from?: EffectSpot | null;
  targets: EffectSpot[];
  ends: Ends;
  color?: string | null;
  sound?: string | null;
  slower: number;
}

/** Something that just happened to the cards, for the board to animate (card = null: a face-down card). */
export interface CardMotion {
  kind: CardMotionKind;
  /** The action that did it: the board plays steps one after another. */
  step: number;
  seconds?: number;
  from: number;
  to: number | null;
  count: number;
  card: Card | null;
  /**
   * Moves onto a spread-out cell (fan, row, scatter, ...): every card of the move in the order it landed, face
   * down ones with id 0. Each flies to its own place in the layout.
   */
  cards?: Card[] | null;
  /** Move: the place (0 = top) each moved card had in the cell it left, in landing order, so a card back flies from its own place. */
  places?: number[] | null;
  /** Move onto a spread-out cell: the place each card has there after the step, in landing order (-1: gone again). */
  landsAt?: number[] | null;
  /** Move: how many cards are drawn flying (a move between two piles flies as a small stack). */
  flying?: number;
  /** Flip, peek: the card's place in its cell (0 = the top card). A peek without one: somebody looked into the cell. */
  index?: number | null;
  /** Flip: whether this viewer sees the card's face afterwards. */
  faceUp?: boolean | null;
  /** v0.56: how the maker wants the move to look (shared/card-moves/looks, 0 = the engine's own choice). */
  leaves?: number;
  travels?: number;
  lands?: number;
  /** The sound the step names, heard instead of the usual one of its look. */
  sound?: string | null;
  /** v0.61: how it is shown, the step's own way or the game's (shared/card-moves/animations.ts, SHOWN; 0 or left out: as usual). */
  animation?: number;
  /** v0.61: a card that glides: so many ms until the timer comes again that made it move (0 or left out: no timer did). */
  glideMs?: number;
  /** v0.61: it is heard with the deal it belongs to, not by itself. */
  hushed?: boolean;
  /** Which action of the step made it, when several play at the same time. */
  part?: number;
  /** The cell it leaves shows its cards one by one; or it is a pile with cards left under those that went. */
  spread?: boolean;
  offPile?: boolean;
  /** Each card's face on a way that shows the cards (picked up, shown big), in landing order; a card this viewer may not see has id 0. */
  faces?: Card[] | null;
  /** One card picks up the others of the step: it is this one of the move's cards, in landing order. */
  picker?: number | null;
  /** It changes places with a card that comes the other way. */
  swap?: boolean;
  effect?: EffectView | null;
}

/** A cell's cards as this viewer sees them: the same fields as on the board (GridItem). */
export interface CellCards {
  id: number;
  topCard?: Card | null;
  cards?: Card[] | null;
  under?: Card[] | null;
  count?: number;
}

/** v0.55: the table after one step: the cells that changed for this viewer, complete. `sorted`: cards changed places among themselves. */
export interface TableStepView {
  step: number;
  cells: CellCards[];
  sorted: boolean;
  /** v0.61: how those cards are shown (as CardMotion.animation), and what is heard then. */
  sorting?: number;
  sortSound?: string | null;
  /** How long the board gives the values changing on its cards before it goes on, in ms at normal speed (0: none change). */
  values?: number;
  /** v0.61: values on its cards change: once the cards have landed, also when nothing waits for it. */
  valuesChange?: boolean;
  /** v0.56: hands dealt from nothing in this step: their cards make room for each other as they come. */
  opens?: number[] | null;
  /** v0.59: the values outside the cards (scores, plates, the scoreboard) this step changed. */
  scores?: VariableValue[] | null;
}

export interface UserPlayerAssignment {
  userId: string;
  userName: string;
  playerId: number | null;
  isRoomOwner: boolean;
  /** v0.63: the app plays them (the tutorial's Sam): the host may look and play from their seat. */
  byApp?: boolean;
}

/** One value a player can choose (v0.41): stored value and what players read. */
export interface AskChoice {
  value: string;
  label: string;
}

/** What a player is shown to choose a variable's value: a list, a number box or Yes / No (v0.41). */
export interface AskField {
  variableId: number;
  name: string;
  kind: 'choice' | 'number' | 'yesno';
  choices: AskChoice[];
  min?: number | null;
  max?: number | null;
  value: string;
}

/** The question the rules wait on (Ask): the widget only for an asked player who hasn't answered yet. */
export interface QuestionView {
  text: string;
  field: AskField | null;
  waiting: string;
  number?: number; // v0.60: sent back with the answer
  timerId?: number | null; // v0.60: the timer that limits it
  vote?: boolean; // v0.60: a vote
  voteOn?: 'choices' | 'player' | null; // v0.60: a vote on own choices or players (left out: yes or no)
  votes?: VoteGiven[] | null; // v0.60: who voted what so far, where each vote is shown at once
  back?: boolean; // v0.59: this player may go back from it
  /** v0.59: a card is asked for: the cards to choose from, as this viewer may see them. */
  cards?: OfferedCard[] | null;
}

/** A card to choose: where it lies on the board (place null: not told), and its face, or a card back. */
export interface OfferedCard {
  cell: number;
  place: number | null;
  card: Card;
}

/** v0.62 (the backend KeyView): a key of this player's actions, and what it does as the game stands (none: nothing). */
export interface KeyView {
  key: string;
  now?: { actionId: number, cell?: number | null, index?: number | null, twice: boolean, confirms: boolean } | null;
}

/** Keys written on a cell of the table; `off`: their action can't be done now. */
export interface KeySign {
  cell: number;
  keys: string[];
  off: boolean;
}

export class Game {
  grid: GridItem[];
  width?: number
  height?: number
  built?: { columns: number, rows: number } // v0.58: the board's size as the game has it (width and height turn with the viewer)
  players: Player[]
  manualTriggers?: ManualTrigger[]
  userAssignments?: UserPlayerAssignment[] // User-to-player assignments
  teams?: Team[] // Every team, solo teams included
  modules?: string[] // Feature modules the game has on
  variables?: VariableValue[] // Variable values this user may see
  moves?: MoveSource[] // Hand moves this user may make now (everything else is greyed out)
  actingPlayerIds?: number[] // v0.42: the players who can act now (a move, a button or a question); the same for every viewer
  botPlayerIds?: number[] // Players whose seat a bot plays
  myBotIntention?: BotIntention | null // What the bot on my own seat would do next
  name?: string | null // The game's name
  started?: boolean // False until the host presses Start game (players see the lobby)
  ended?: boolean // The game ended (End Game action): show the win card
  endTitle?: string | null
  endText?: string | null
  won?: { kind: 'players' | 'teams' | 'draw' | 'nobody', playerIds: number[], teamIds: number[] } | null // v0.58: who won (null: End Game didn't say)
  ending?: 'confetti' | 'fireworks' | 'calm' | null // v0.59: what fills this viewer's screen at the end
  paused?: boolean // The host's debugger stopped the rules partway: nobody can act until it steps or continues
  allowUndo?: boolean // Game setting: moves and button presses can be taken back
  canUndo?: string | null // What this viewer can undo now ("Seat 1 pressed "Draw""), or null
  appearance?: Appearance | null // The game's default look
  board?: BoardSettings | null // v0.39: how the table is sized (outer ring, fill the table); null = as before
  motions?: CardMotion[] // Moves and shuffles since the last update, to animate
  steps?: TableStepView[] // v0.55: the table after each step since the last update, to play them on
  gameNumber?: number // v0.58: which game of this room it is: another number, a new game began (also by Restart)
  update?: number // v0.56: which update this is (EarlyMoves belong to one)
  refusals?: Refusal[] // v0.56: why some cards can't be played now
  keys?: KeyView[] // v0.62: every key this player's actions have, also of those that can't be used now
  keySigns?: KeySign[] // v0.62: the keys that stand on cells of the table
  picking?: PickingView | null // v0.38: what this player can pick now (null: the game has no action with picks)
  options?: AskField[] // v0.41: the game's options (asked at the start) with their chosen values
  variants?: { id: string; name: string; description?: string | null }[] // v0.43: the ways to play (the game itself first, id ""); empty: none
  variantId?: string // the variant the room plays ("" = the game itself)
  variantsLabel?: string | null // what the choice is called ("Players")
  hasHowToPlay?: boolean // v0.54: the game says how it is played (the words are asked for when opened)
  banner?: GameMessage | null // v0.61: what stands at the top of this viewer's table (without words: it was cleared; none: there was none)
  said?: number // v0.61: the number of the last message that counts: one after it was taken back (Undo)
  question?: QuestionView | null // v0.41: the question the rules wait on (Ask), as this viewer sees it
  timers?: TimerView[] // v0.60: the game's timers
  clocks?: ClockView[] // v0.60: the started ones, with what was left when this was sent
  goesOn?: boolean // v0.61: a short timer runs: the next update comes by itself in less than a second
  receivedAt?: number // v0.60: when this update came in (this device's clock)

  constructor(grid: GridItem[] = [], players: Player[] = [], width: number = 0, height: number = 0) {
    this.grid = grid;
    this.players = players;
    this.width = width;
    this.height = height;
    this.manualTriggers = [];
    this.userAssignments = [];
  }
}
