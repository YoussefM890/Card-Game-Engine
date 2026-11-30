import {Parameter} from "../parameter/namespace/classes/parameter";
import {ParameterValueTypeEnum} from "../parameter/namespace/enums/parameter-value-type.enum";
import {SelectOption} from "../../shared/models/classes/select-option";

/** A trigger or action as the builder knows it. */
export interface SentenceElement {
  display: string;
  sentence?: string;
  parameters: Parameter[];
}

/** One parameter as stored in the rule form. */
export interface SentenceValue {
  id: number;
  value: any;
}

/**
 * Reads a trigger or action as a sentence, e.g. "Move 1 card(s) from Draw pile to cells 21, 22, 23", from its
 * engine template ({key} = a parameter, [ ... ] = left out when a parameter in it isn't set). Without a template:
 * "Display: value, value". Cells show their label when they have one.
 */
export function renderSentence(element: SentenceElement | undefined, values: SentenceValue[],
                               labels: Record<number, string> = {}): string {
  if (!element) return '';
  // Values the creator set, and the engine's defaults (used only where the sentence can't do without a value).
  const byKey = new Map<string, string>();
  const defaults = new Map<string, string>();
  for (const parameter of element.parameters) {
    const key = parameter.key ?? String(parameter.id);
    const stored = values.find(v => v.id === parameter.id);
    const text = describeValue(parameter, stored?.value, labels);
    if (text) byKey.set(key, text);
    else if (parameter.defaultValue != null) {
      const fallback = describeValue(parameter, parameter.defaultValue, labels);
      if (fallback) defaults.set(key, fallback);
    }
  }

  if (!element.sentence) {
    const parts = element.parameters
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
  return text.replace(/\s+/g, ' ').trim();
}

function describeValue(parameter: Parameter, value: any, labels: Record<number, string>): string {
  if (value === null || value === undefined || value === '') return '';
  switch (parameter.type) {
    case ParameterValueTypeEnum.Positions:
      return describeCells(String(value), labels);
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
      if (parameter.key === 'cardCount' && Number(value) === 0) return 'all';
      if (parameter.key && /position/i.test(parameter.key) && /^\d+$/.test(String(value)))
        return describeCells(String(value), labels);
      return String(value);
  }
}

function optionName(parameter: Parameter, value: any): string {
  const options = Array.isArray(parameter.args) ? parameter.args as SelectOption[] : [];
  // eslint-disable-next-line eqeqeq
  return options.find(o => o.value == value)?.display ?? String(value);
}

function describeCells(csv: string, labels: Record<number, string>): string {
  const cells = csv.split(',').map(c => c.trim()).filter(Boolean);
  const names = cells.map(c => labels[Number(c)] ?? c);
  const allNumbers = names.every(n => /^\d+$/.test(n));
  if (allNumbers) return (cells.length === 1 ? 'cell ' : 'cells ') + names.join(', ');
  return [...new Set(names)].join(', ');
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
