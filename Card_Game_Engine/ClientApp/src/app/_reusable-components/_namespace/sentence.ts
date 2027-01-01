import {Parameter} from "../parameter/namespace/classes/parameter";
import {ParameterValueTypeEnum} from "../parameter/namespace/enums/parameter-value-type.enum";
import {SelectOption} from "../../shared/models/classes/select-option";
import {asName} from "../../shared/functions/formula-parts";
import {VariableTypeEnum} from "../../create-game/namespace/classes/variable";
import {OneField} from "../../shared/models/classes/engine-catalog";
import {choiceSaid, fieldSaid} from "./one-field";

/** A trigger or action as the builder knows it. */
export interface SentenceElement {
  display: string;
  sentence?: string;
  parameters: Parameter[];
  /** v0.63: all it can have, also what no list offers now: a sentence and its defaults come from here. */
  known?: Parameter[];
  /** v0.63: its settings that are one field, by whose key the sentence says them. */
  fields?: OneField[];
}

/** One parameter as stored in the rule form. */
export interface SentenceValue {
  id: number;
  value: any;
}

/** The game's variables and players, to say a variable's value by name (a choice, a player) instead of by id. */
export interface SentenceGame {
  variables?: { id: number | string; type: number; options?: { id: number | string; name: string }[] }[];
  players?: { id: number | string; role: string }[];
}

/**
 * v0.50: a value compared with or set on a variable, as the boxes show it: a Player variable's value is the seat's
 * name (not its id, -1), a Choice's value its name, Yes/No for a Boolean. Null: not such a value, or a formula.
 */
export function valueOfVariable(parameter: Parameter, value: any, values: SentenceValue[], game?: SentenceGame): string | null {
  if (parameter.type !== ParameterValueTypeEnum.VariableValue || parameter.dependsOn == null || !game
    || value == null || value === '') return null;
  const variableId = values.find(v => v.id === parameter.dependsOn)?.value;
  const variable = (game.variables ?? []).find(v => String(v.id) === String(variableId));
  const text = String(value).trim();
  switch (Number(variable?.type)) {
    case VariableTypeEnum.Player:
      return game.players?.find(p => String(p.id) === text)?.role ?? null;
    case VariableTypeEnum.Enum:
      return variable?.options?.find(o => String(o.id) === text)?.name ?? null;
    case VariableTypeEnum.Boolean:
      return text === 'true' ? 'Yes' : text === 'false' ? 'No' : null;
    default:
      return null;
  }
}

/**
 * Reads a trigger or action as a sentence, e.g. "Move 1 card from Draw pile to each of 3 cells: Hand (3)", from its
 * engine template ({key} = a parameter, [ ... ] = left out when a parameter in it isn't set). Without a template:
 * "Display: value, value". Cells show their label when they have one. names: a variable picked from a list is wrapped
 * with asName(), for app-formula-text to set it apart (plain text for everything else).
 */
export function renderSentence(element: SentenceElement | undefined, values: SentenceValue[],
                               labels: Record<number, string> = {}, names = false, game?: SentenceGame): string {
  if (!element) return '';
  const parameters = element.known ?? element.parameters;
  const describeValue = (parameter: Parameter, value: any, cells: Record<number, string>): string => {
    const named = valueOfVariable(parameter, value, values, game);
    if (named != null) return named;
    const text = describe(parameter, value, cells);
    // (v0.53: a formula giving a variable, lane.Damage, stays a formula)
    return names && text && parameter.optionSource === 'variables' && parameter.type === ParameterValueTypeEnum.Select
      && /^\s*-?\d+\s*$/.test(String(value)) ? asName(text) : text;
  };
  // Values the creator set, and the engine's defaults (used only where the sentence can't do without a value).
  const byKey = new Map<string, string>();
  const defaults = new Map<string, string>();
  for (const parameter of parameters) {
    const key = parameter.key ?? String(parameter.id);
    const stored = values.find(v => v.id === parameter.id);
    const text = describeValue(parameter, stored?.value, labels);
    if (text) byKey.set(key, text);
    else if (parameter.defaultValue != null) {
      const fallback = describeValue(parameter, parameter.defaultValue, labels);
      if (fallback) defaults.set(key, fallback);
    }
  }

  // v0.63: one field of several settings: who is picked ("visible to Seat 1, East"), else its choice
  for (const field of element.fields ?? []) {
    const text = fieldSaid(field, parameters, values, (parameter, value) => describeValue(parameter, value, labels));
    const choice = parameters.find(p => p.id === field.choice);
    if (text) byKey.set(field.key, text);
    else if (choice?.defaultValue != null) defaults.set(field.key, choiceSaid(choice, choice.defaultValue));
  }

  if (!element.sentence) {
    const parts = parameters
      .filter(p => values.some(v => v.id === p.id))
      .map(p => describeValue(p, values.find(v => v.id === p.id)?.value, labels))
      .filter(Boolean);
    return parts.length ? `${element.display}: ${parts.join(', ')}` : element.display;
  }

  // Placeholders side by side ({toPosition}{toPositions}) are alternatives: whichever is set, "…" if none.
  const fill = (group: string, withDefaults = false) => {
    const keys = [...group.matchAll(/\{(\w+)}/g)].map(m => m[1]);
    return keys.map(k => byKey.get(k)).find(v => v != null)
      ?? (withDefaults ? keys.map(k => defaults.get(k)).find(v => v != null) : null)
      ?? null;
  };
  // Optional parts first: kept only when each placeholder group in them has a value.
  let text = element.sentence.replace(/\[([^\]]*)]/g, (_, part: string) => {
    const groups = part.match(/(\{\w+})+/g) ?? [];
    return groups.every(g => fill(g) != null) ? part : '';
  });
  text = text.replace(/(\{\w+})+/g, group => fill(group, true) ?? '…');
  // v0.53: a cells box holding a formula (changed, moved, me.Hand) reads as itself: "Reset Scars of changed", not
  // "of the cards at changed" (the server's Sentences does the same)
  for (const parameter of parameters.filter(p => p.type === ParameterValueTypeEnum.Positions)) {
    const raw = values.find(v => v.id === parameter.id)?.value;
    const shown = byKey.get(parameter.key ?? String(parameter.id));
    if (raw != null && String(raw).trim() && !/^\s*\d+(\s*,\s*\d+)*\s*$/.test(String(raw)) && shown)
      text = text.split('the cards at ' + shown).join(shown);
  }
  return text.replace(/\s+/g, ' ').trim();
}

function describe(parameter: Parameter, value: any, labels: Record<number, string>): string {
  if (value === null || value === undefined || value === '') return '';
  switch (parameter.type) {
    case ParameterValueTypeEnum.Positions:
      // Move Cards moves the count to EACH target cell: say so when there are several
      return describeCells(String(value), labels, parameter.key === 'toPositions');
    case ParameterValueTypeEnum.Select:
      return optionName(parameter, value);
    case ParameterValueTypeEnum.MultiSelect: {
      const list = Array.isArray(value) ? value : String(value).split(',').map(v => v.trim()).filter(Boolean);
      return list.map(v => optionName(parameter, v)).join(', ');
    }
    case ParameterValueTypeEnum.Filter:
      return 'a card filter';
    default:
      // The engine reads a card count of 0 as "every card".
      if (parameter.key === 'cardCount') {
        const count = Number(value);
        if (count === 0) return 'all cards';
        if (Number.isFinite(count)) return count === 1 ? '1 card' : `${count} cards`;
        return `${value} cards`;
      }
      if (parameter.key && /position/i.test(parameter.key) && /^\d+$/.test(String(value)))
        return describeCells(String(value), labels);
      return String(value);
  }
}

function optionName(parameter: Parameter, value: any): string {
  const options = Array.isArray(parameter.args) ? parameter.args as SelectOption[] : [];
  // eslint-disable-next-line eqeqeq
  const option = options.find(o => o.value == value);
  return option?.said ?? option?.display ?? String(value);
}

/**
 * Cells by their labels: "Draw deck", or for several "36 cells: Seat 1 hand (9), Seat 2 hand (9), …" (same-label
 * cells counted, not repeated). each = the count goes to every one of them ("each of 36 cells: …").
 */
export function describeCells(csv: string, labels: Record<number, string>, each = false): string {
  const cells = csv.split(',').map(c => c.trim()).filter(Boolean);
  const names = cells.map(c => labels[Number(c)] ?? c);
  const allNumbers = names.every(n => /^\d+$/.test(n));
  if (cells.length === 1) return allNumbers ? 'cell ' + names[0] : names[0];
  const prefix = (each ? 'each of ' : '') + cells.length + ' cells';
  if (allNumbers) return `${prefix} ${names.join(', ')}`;
  const counts = new Map<string, number>();
  names.forEach(n => counts.set(n, (counts.get(n) ?? 0) + 1));
  return `${prefix}: ` + [...counts].map(([name, n]) => n > 1 ? `${name} (${n})` : name).join(', ');
}

/** Cell labels by cell id from a builder grid ({id: {label}}). */
export function cellLabelsOf(grid: Record<number, { label?: string }> | null | undefined): Record<number, string> {
  const labels: Record<number, string> = {};
  for (const key of Object.keys(grid ?? {})) {
    const label = (grid as any)[key]?.label;
    if (label) labels[Number(key)] = label;
  }
  return labels;
}
