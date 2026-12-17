import {VariableDefinition, VariableScopeEnum, VariableTypeEnum} from './variable';

/** One input of a game's own function (v0.47): a name the formula reads it by, and its type ("list of card"). */
export interface FunctionInput {
  name: string;
  type: string;
}

/** A value worked out under a name inside a function, read by the names below it and the formula. */
export interface FunctionWith {
  name: string;
  formula: string;
}

/**
 * A game's own function (v0.47): a name, typed inputs and one formula. Its answer's type is never written: the
 * engine works it out from the formula (POST api/check/function-answers). It changes nothing in the game;
 * formulas call it by name like a built-in one: isSet(cell(12).cards).
 */
export interface GameFunction {
  id?: number;
  name: string;
  description?: string;
  inputs: FunctionInput[];
  with?: FunctionWith[];
  formula: string;
  /** v0.49: made at once for a missing name, until someone approves it (absent = as before). */
  madeForYou?: boolean;
}

export interface TypeOption {
  value: string;
  display: string;
}

const BASE: TypeOption[] = [
  {value: 'number', display: 'Number'},
  {value: 'yesNo', display: 'Yes / No'},
  {value: 'text', display: 'Text'},
  {value: 'player', display: 'Player'},
  {value: 'team', display: 'Team'},
  {value: 'cell', display: 'Cell'},
  {value: 'card', display: 'Card'},
];

/**
 * Every type an input may have: the plain ones, a choice of each Choice variable (and a card's Rank
 * and Suit), and a list of any of those (one type per list).
 */
export function functionTypeOptions(variables: VariableDefinition[]): { one: TypeOption[], lists: TypeOption[] } {
  const choices = ['Rank', 'Suit', ...variables
    .filter(v => v.type === VariableTypeEnum.Enum && v.scope !== VariableScopeEnum.Card)
    .map(v => (v.name ?? '').trim()).filter(n => n)];
  const one = [...BASE, ...[...new Set(choices)].map(n => ({value: `choice of ${n}`, display: `Choice of ${n}`}))];
  const lists = one.map(t => ({value: `list of ${t.value}`, display: `List of ${t.display.charAt(0).toLowerCase()}${t.display.slice(1)}`}));
  return {one, lists};
}

/** A type as people read it ("list of card" -> "List of card"). */
export function typeText(type: string, options: { one: TypeOption[], lists: TypeOption[] }): string {
  const t = (type ?? '').trim();
  return [...options.one, ...options.lists].find(o => o.value.toLowerCase() === t.toLowerCase())?.display ?? t;
}

/** Whether a name is one word a formula can call: letters, digits and _, starting with a letter. */
export function isFunctionName(name: string): boolean {
  return /^[A-Za-z][A-Za-z0-9_]*$/.test((name ?? '').trim());
}
