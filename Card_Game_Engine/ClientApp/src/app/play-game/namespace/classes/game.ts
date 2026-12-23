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

export enum CardMotionKind {
  Move = 0,
  Shuffle = 1,
  /** A Pause action: the board holds still for `seconds`. */
  Pause = 2,
  /**
   * Turn Cards (v0.38): the card at place `index` of cell `from` turns over where it lies. Only sent to viewers
   * whose view of it changes; `faceUp` is how they see it afterwards, `card` its face.
   */
  Flip = 3,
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
  /** Flip: the card's place in its cell (0 = the top card). */
  index?: number | null;
  /** Flip: whether this viewer sees the card's face afterwards. */
  faceUp?: boolean | null;
}

/** A cell's cards as this viewer sees them: the same three fields as on the board (GridItem). */
export interface CellCards {
  id: number;
  topCard?: Card | null;
  cards?: Card[] | null;
  count?: number;
}

/** v0.55: the table after one step: the cells that changed for this viewer, complete. `sorted`: cards changed places among themselves. */
export interface TableStepView {
  step: number;
  cells: CellCards[];
  sorted: boolean;
  /** How long the board gives the values changing on its cards before it goes on, in ms at normal speed (0: none change). */
  values?: number;
}

export interface UserPlayerAssignment {
  userId: string;
  userName: string;
  playerId: number | null;
  isRoomOwner: boolean;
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
}

export class Game {
  grid: GridItem[];
  width?: number
  height?: number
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
  paused?: boolean // The host's debugger stopped the rules partway: nobody can act until it steps or continues
  allowUndo?: boolean // Game setting: moves and button presses can be taken back
  canUndo?: string | null // What this viewer can undo now ("Seat 1 pressed "Draw""), or null
  appearance?: Appearance | null // The game's default look
  board?: BoardSettings | null // v0.39: how the table is sized (outer ring, fill the table); null = as before
  motions?: CardMotion[] // Moves and shuffles since the last update, to animate
  steps?: TableStepView[] // v0.55: the table after each step since the last update, to play them on
  picking?: PickingView | null // v0.38: what this player can pick now (null: the game has no action with picks)
  options?: AskField[] // v0.41: the game's options (asked at the start) with their chosen values
  variants?: { id: string; name: string; description?: string | null }[] // v0.43: the ways to play (the game itself first, id ""); empty: none
  variantId?: string // the variant the room plays ("" = the game itself)
  variantsLabel?: string | null // what the choice is called ("Players")
  hasHowToPlay?: boolean // v0.54: the game says how it is played (the words are asked for when opened)
  question?: QuestionView | null // v0.41: the question the rules wait on (Ask), as this viewer sees it

  constructor(grid: GridItem[] = [], players: Player[] = [], width: number = 0, height: number = 0) {
    this.grid = grid;
    this.players = players;
    this.width = width;
    this.height = height;
    this.manualTriggers = [];
    this.userAssignments = [];
  }
}
