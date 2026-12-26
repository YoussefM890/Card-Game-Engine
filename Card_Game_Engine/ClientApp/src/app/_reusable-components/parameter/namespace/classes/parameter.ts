import {ActionParameterEnum, TriggerParameterEnum} from "../enums/parameter.enums";
import {ParameterValueTypeEnum} from "../enums/parameter-value-type.enum";
import {FilterEnum} from "../../filter-modal/_namespace/enums/filter.enum";
import {SelectOption} from "../../../../shared/models/classes/select-option";

export class Parameter {
  id: ActionParameterEnum | TriggerParameterEnum;
  display: string;
  description?: string;
  /** A short line shown under the box itself, from the engine's catalog (description is only a tooltip). */
  note?: string;
  value?: any;
  type?: ParameterValueTypeEnum;
  args?: SelectOption[] | FilterEnum;
  cannotBeUsedWith?: TriggerParameterEnum[] | ActionParameterEnum[];
  canBeDuplicated?: boolean;
  /** Id of the sibling parameter this one depends on (VariableValue: the variable parameter). */
  dependsOn?: number;
  /** Stable name used in sentences, e.g. "toPositions". */
  key?: string;
  /** Where its list comes from when the game fills it in ("variables", "players"...: OptionSources). */
  optionSource?: string;
  /** What the engine uses when the parameter is left out. */
  defaultValue?: string;
  /** A variable list: the variable types and scopes it takes (none: any). "+ New variable…" starts there (v0.49). */
  variableTypes?: number[] | null;
  variableScopes?: number[] | null;
  /** v0.53: the variable picker also takes a formula giving a variable (a Variable column read on a row: lane.Damage). */
  takesFormula?: boolean;
  /** v0.53: an optional box that only applies to variables of these scopes (VariableScopeEnum); null = any. */
  appliesToScopes?: number[] | null;
  /** v0.59: the same for the variable's type (VariableTypeEnum); null = any. */
  appliesToTypes?: number[] | null;
  /** v0.53: a box that takes one cell: it gets the board button, a click on a cell picks it. */
  oneCell?: boolean;
  /** v0.56: only how it looks on the table (shown under "Looks", see LooksComponent). */
  look?: boolean;
  /** v0.57: one of a list, or a formula giving one: "color", "icon" or "sound". */
  picker?: string;
  /** v0.59: a look of the step's effect: shown once there is one (and only where it means something). */
  ofEffect?: boolean;
  /** v0.59: a cells box that takes cards and players too. */
  takesPlayers?: boolean;
  /** v0.57: what such a setting is when nothing is picked ("No icon"). */
  whenLeftOut?: string | null;

  constructor(
    id: ActionParameterEnum | TriggerParameterEnum,
    display: string,
    description = null,
    type = ParameterValueTypeEnum.Text,
    args: SelectOption[] | FilterEnum = [],
    cannotBeUsedWith: TriggerParameterEnum[] | ActionParameterEnum[] = [],
    canBeDuplicated = false
  ) {
    this.id = id;
    this.display = display;
    this.value = description;
    this.description = description;
    this.type = type ?? ParameterValueTypeEnum.Text;
    this.args = args ?? [];
    this.cannotBeUsedWith = cannotBeUsedWith ?? [];
    this.canBeDuplicated = canBeDuplicated ?? false;
    this.value = null
  }
}
