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

export class Game {
  rules: Rule[]
  startingDeck: Card[]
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
  /** Players may undo their last move or button press (the host anyone's). */
  allowUndo?: boolean
  /** The creator's tests, checked when the game is simulated (Test page). */
  tests?: GameTest[]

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
