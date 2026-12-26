import {BoardSettings} from "../../../shared/functions/board-size";
import {Appearance} from "../../../shared/services/theme.service";
import {Card} from "./card";
import {Rule} from "../../../_reusable-components/rule/namespace/classes/rule";
import {GridItem} from "./grid-item";
import {ManualTrigger} from "./manual-trigger";
import {Player} from "./player";
import {Team} from "./team";
import {VariableDefinition} from "./variable";
import {MovePermissionSettings} from "./move-permission";
import {GameTest} from "./game-test";
import {CardColumnSettings} from "./card-columns";
import {GamePictureSettings} from "./card-pictures";
import {CardShow} from "../../../shared/card-values/model";
import {TimerDefinition} from "../../../shared/table-value/timers";

export class Game {
  rules: Rule[]
  startingDeck: Card[]
  /** The game's changes to the card variables every game starts with (Rank, Suit, Color). */
  cardColumns?: CardColumnSettings | null
  /** The game's own card pictures (a deck card shows one with face "pic:id"). */
  pictures?: GamePictureSettings | null
  /** v0.55: the values drawn on the cards (shared/card-values). */
  cardShows?: CardShow[] | null
  /** The cell the starting deck is placed in when the game is created (often the draw pile). */
  startingPosition?: number
  grid: Record<number, GridItem>
  width: number
  height: number
  manualTriggers: ManualTrigger[]
  players: Player[]
  /** Feature module keys the game switches on; core is always on. */
  modules?: string[]
  /** Creator-made teams (teams module). */
  teams?: Team[]
  /** Game variables (variables module). */
  variables?: VariableDefinition[]
  /** Who may move cards by hand, where and when (permissions module). */
  permissions?: MovePermissionSettings
  /** The game's name, shown in the builder and on the table. */
  name?: string
  /** How the game looks by default: theme, table, card back and face (each player may change it for themselves). */
  appearance?: Appearance
  board?: BoardSettings | null // v0.39: how the table is sized (outer ring, fill the table); null = as before
  /** Players may undo their last move or button press (the host anyone's). */
  allowUndo?: boolean
  /** v0.58: people who join choose their own seat, also one a bot plays (the host can switch it for the room). */
  playersChooseSeats?: boolean
  /** v0.58: what counts for bots that think ahead: a formula, the higher the better for "me". */
  botGoal?: string | string[]
  /** The creator's tests, checked when the game is simulated (Test page). */
  tests?: GameTest[]
  /** The game's tables (v0.45). */
  tables?: any[]
  /** The game's own functions (v0.47): none = no field. */
  functions?: any[]
  /** The game's timers (v0.60): none = no field. */
  timers?: TimerDefinition[]

  constructor(
    rules: Rule[],
    width: number, height: number,
    startingDeck: Card[] = [],
    grid: Record<number, GridItem> = {},
    manualTriggers: ManualTrigger[] = []
  ) {
    this.rules = rules;
    this.width = width;
    this.height = height;
    this.startingDeck = startingDeck;
    this.grid = grid;
    this.manualTriggers = manualTriggers;
  }
}
