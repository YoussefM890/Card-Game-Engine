import {Parameter} from "../parameter/namespace/classes/parameter";
import {VariableDefinition, VariableScopeEnum, VariableTypeEnum} from "../../create-game/namespace/classes/variable";
import {cellText, columnKind, GameTable, rowKey} from "../../create-game/namespace/classes/game-table";

/**
 * v0.53: boxes that don't apply (the builder prevents, the checker catches the rest). A step's or trigger's optional
 * box is offered only when it applies to what is picked, and one already set that no longer applies is greyed with
 * why and a one-click remove. The lists are driven by data from the engine's catalog (Parameter.appliesToScopes and, v0.59, appliesToTypes).
 */

/** The same list when nothing changed in it (the same boxes in the same order), so the dropdowns don't rebuild. */
export function keepSameList<T>(before: T[] | undefined, next: T[]): T[] {
  return before && before.length === next.length && before.every((x, i) => x === next[i]) ? before : next;
}

/**
 * The variable a formula in a Variable box gives (lane.Damage): one its Variable column holds (they are of one kind).
 * Undefined when it can't be told.
 */
export function variableGivenByFormula(formula: unknown, variables: VariableDefinition[],
                                       tables: GameTable[]): VariableDefinition | undefined {
  const text = String(formula ?? '').trim();
  if (!text || /^-?\d+$/.test(text)) return undefined;
  const column = text.match(/\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*$/u)?.[1]?.toLowerCase();
  if (!column) return undefined;
  for (const table of tables)
    for (const c of table.columns ?? [])
      if (columnKind(c.type) === 'variable' && c.name.trim().toLowerCase() === column)
        for (const row of table.rows ?? []) {
          const name = cellText(row[rowKey(row, c.name)]).toLowerCase();
          const held = variables.find(v => (v.name ?? '').trim().toLowerCase() === name);
          if (held) return held;
        }
  return undefined;
}

/** What a Variable box holds: the scope and the type of its variable. */
export interface PickedVariable {
  scope: number | null;
  type: number | null;
}

/** The variable a Variable box holds (picked by id, or a formula that gives one); null = not known. */
export function pickedVariable(value: unknown, variables: VariableDefinition[], tables: GameTable[]): PickedVariable | null {
  const text = String(value ?? '').trim();
  if (text === '') return null;
  const variable = variables.find(v => String(v.id) === text) ?? variableGivenByFormula(text, variables, tables);
  return variable == null ? null : {scope: variable.scope == null ? null : Number(variable.scope), type: variable.type == null ? null : Number(variable.type)};
}

const SCOPE_NAMES: Record<number, string> = {
  [VariableScopeEnum.Game]: 'game',
  [VariableScopeEnum.Player]: 'player',
  [VariableScopeEnum.Team]: 'side',
  [VariableScopeEnum.Card]: 'card',
};

const TYPE_NAMES: Record<number, string> = {
  [VariableTypeEnum.Number]: 'Number',
  [VariableTypeEnum.Boolean]: 'Yes/No',
  [VariableTypeEnum.Enum]: 'Choice',
  [VariableTypeEnum.Player]: 'Player',
  [VariableTypeEnum.PlayerList]: 'Player list',
  [VariableTypeEnum.Cards]: 'Cards',
  [VariableTypeEnum.Cell]: 'Cell',
};

const appliesToScope = (parameter: Parameter, scope: number | null | undefined) =>
  scope == null || !parameter.appliesToScopes?.length || parameter.appliesToScopes.includes(scope);
const appliesToType = (parameter: Parameter, type: number | null | undefined) =>
  type == null || !parameter.appliesToTypes?.length || parameter.appliesToTypes.includes(type);

/** Whether a box applies to this variable (not known: it may). */
export function appliesTo(parameter: Parameter, picked: PickedVariable | null): boolean {
  return appliesToScope(parameter, picked?.scope) && appliesToType(parameter, picked?.type);
}

/** "Not used with a player variable" (null when the box applies). */
export function notUsedWith(parameter: Parameter, picked: PickedVariable | null): string | null {
  if (!appliesToScope(parameter, picked?.scope)) return `Not used with a ${SCOPE_NAMES[picked!.scope!]} variable`;
  return appliesToType(parameter, picked?.type) ? null : `Not used with a ${TYPE_NAMES[picked!.type!]} variable`;
}

/** The boxes to offer in row `own`: those that apply, and the row's own box wherever it stands (it shows greyed). */
export function onlyApplying(list: Parameter[], picked: PickedVariable | null, ownId: unknown): Parameter[] {
  return list.filter(p => appliesTo(p, picked) || (ownId != null && p.id === ownId));
}
