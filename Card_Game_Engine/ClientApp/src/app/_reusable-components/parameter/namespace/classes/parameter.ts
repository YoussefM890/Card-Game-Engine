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
