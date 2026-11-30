import {FilterConditionTemplate} from "../classes/filter-condition-template";
import {Operator} from "../classes/operator";
import {OperatorEnum} from "../enums/operator.enum";
import {ValueTypeEnum} from "../enums/value-type.enum";
import {SelectOption} from "../../../../../shared/models/classes/select-option";
import {
  VariableDefinition,
  VariableScopeEnum,
  VariableTypeEnum
} from "../../../../../create-game/namespace/classes/variable";

/** Id of the built-in [Color] card variable on the server (CardBuiltIns.ColorId). */
const COLOR_ID = -103;

const ordered = [
  OperatorEnum.EqualTo, OperatorEnum.NotEqualTo, OperatorEnum.GreaterThan, OperatorEnum.LessThan,
  OperatorEnum.GreaterThanOrEqualTo, OperatorEnum.LessThanOrEqualTo,
].map(o => new Operator(o));
const equality = [OperatorEnum.EqualTo, OperatorEnum.NotEqualTo].map(o => new Operator(o));

/**
 * Filter conditions on card variables: the game's own (Points > 5, Penalty <> 0) and the built-in Color.
 * Their ids are "v" + the variable id, which is how the server's filter text names them.
 */
export function cardVariableConditions(variables: VariableDefinition[]): FilterConditionTemplate[] {
  const conditions = (variables ?? [])
    .filter(v => v.scope === VariableScopeEnum.Card)
    .map(v => {
      const id = `v${v.id}`;
      switch (v.type) {
        case VariableTypeEnum.Boolean:
          return new FilterConditionTemplate(id, v.name, equality, ValueTypeEnum.Select,
            [new SelectOption('true', 'Yes'), new SelectOption('false', 'No')]);
        case VariableTypeEnum.Enum:
          return new FilterConditionTemplate(id, v.name, ordered, ValueTypeEnum.Select,
            (v.options ?? []).map(o => new SelectOption(String(o.id), o.name)));
        default:
          return new FilterConditionTemplate(id, v.name, ordered, ValueTypeEnum.Text);
      }
    });

  conditions.push(new FilterConditionTemplate(`v${COLOR_ID}`, 'Color', equality, ValueTypeEnum.Select,
    [new SelectOption('1', 'Red'), new SelectOption('2', 'Black'), new SelectOption('3', 'None')]));
  return conditions;
}
