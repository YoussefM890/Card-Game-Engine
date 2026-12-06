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

import {CardColumnSettings, resolveColumns} from "../../../../../create-game/namespace/classes/card-columns";
import {ReferenceEnum} from "../enums/reference.enum";

const ordered = [
  OperatorEnum.EqualTo, OperatorEnum.NotEqualTo, OperatorEnum.GreaterThan, OperatorEnum.LessThan,
  OperatorEnum.GreaterThanOrEqualTo, OperatorEnum.LessThanOrEqualTo,
].map(o => new Operator(o));
const equality = [OperatorEnum.EqualTo, OperatorEnum.NotEqualTo].map(o => new Operator(o));

/**
 * What a card filter can test in this game: its Suit and Rank under the game's own names and choices (kept as the
 * filter text's fixed properties 0 and 1, so old filters read the same), its Color, and the game's own card
 * variables (Points > 5, Penalty <> 0), whose ids are "v" + the variable id. A variable the game switched off
 * isn't offered.
 */
export function cardConditions(variables: VariableDefinition[], cardColumns: CardColumnSettings | null): FilterConditionTemplate[] {
  const columns = resolveColumns(cardColumns);
  const choices = (options: { id: number, name: string }[]) => options.map(o => new SelectOption(String(o.id), o.name));
  const conditions: FilterConditionTemplate[] = [];
  if (!columns.suit.off)
    conditions.push(new FilterConditionTemplate(ReferenceEnum.Suit, columns.suit.name, equality, ValueTypeEnum.Select,
      choices(columns.suit.options)));
  if (!columns.rank.off)
    conditions.push(new FilterConditionTemplate(ReferenceEnum.FaceValue, columns.rank.name, ordered, ValueTypeEnum.Select,
      choices(columns.rank.options)));
  if (!columns.color.off)
    conditions.push(new FilterConditionTemplate(`v${columns.color.id}`, columns.color.name, equality, ValueTypeEnum.Select,
      choices(columns.color.options)));

  return conditions.concat((variables ?? [])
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
    }));
}
