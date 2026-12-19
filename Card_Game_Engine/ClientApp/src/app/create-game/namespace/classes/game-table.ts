import {everyBlock, everyRule, stepsOf} from '../../../_reusable-components/rule/namespace/rule-items';
/** Mirrors Engine/Tables/GameTable.cs: a table of the game's own (v0.45). */

export type ColumnType = 'number' | 'yesNo' | 'text' | 'player' | 'players' | 'team' | 'cell' | 'cells' | 'choice';

export const columnTypeOptions: { value: ColumnType, display: string, hint: string }[] = [
  {value: 'number', display: 'Number', hint: 'points, a count, a strength'},
  {value: 'yesNo', display: 'Yes / no', hint: ''},
  {value: 'text', display: 'Text', hint: 'a word or a short text'},
  {value: 'player', display: 'Player', hint: 'one player'},
  {value: 'players', display: 'Players', hint: 'several players'},
  {value: 'team', display: 'Team', hint: 'one team'},
  {value: 'cell', display: 'Cell', hint: 'one cell of the board'},
  {value: 'cells', display: 'Cells', hint: 'several cells of the board'},
  {value: 'choice', display: 'Choice', hint: 'of a Choice variable, a Rank or a Suit'},
];

export interface TableColumn {
  name: string;
  type: string;
  /** A choice column: the Choice variable (or Rank, Suit, Color) whose choices it holds. */
  of?: string | null;
  /** One formula for every row; a row may give its own value instead. */
  formula?: string | null;
  /** v0.49: made at once for a missing name, until someone approves it (absent = as before). */
  madeForYou?: boolean;
}

/** A row, written flat: {id: 1, Player: "South", Hand: 43}. */
export type TableRow = Record<string, any>;

export interface GameTable {
  id?: number | null;
  name: string;
  /** The column a row is found by (me.Hand finds the row whose key is me). */
  key?: string | null;
  columns: TableColumn[];
  rows: TableRow[];
  /** v0.49: made at once for a missing name, until someone approves it (absent = as before). */
  madeForYou?: boolean;
}

/** The type as the engine reads it (null: not a type). */
export function columnKind(type: string | null | undefined): ColumnType | null {
  switch ((type ?? '').trim().toLowerCase()) {
    case 'number':
      return 'number';
    case 'yesno':
    case 'yes/no':
    case 'boolean':
      return 'yesNo';
    case 'text':
      return 'text';
    case 'player':
      return 'player';
    case 'players':
      return 'players';
    case 'team':
      return 'team';
    case 'cell':
      return 'cell';
    case 'cells':
      return 'cells';
    case 'choice':
      return 'choice';
    default:
      return null;
  }
}

/** A cell's text as the engine reads it ('' = empty). A list written as a JSON list reads as "16, 18". */
export function cellText(value: any): string {
  if (value === null || value === undefined) return '';
  if (value === true) return 'yes';
  if (value === false) return 'no';
  if (Array.isArray(value)) return value.map(cellText).filter(t => t !== '').join(', ');
  if (typeof value === 'object') return '';
  return String(value).trim();
}

/** The name a row has a column under (a row may write it in another case), or the column's name. */
export function rowKey(row: TableRow, column: string): string {
  const wanted = column.trim().toLowerCase();
  return Object.keys(row).find(k => k.trim().toLowerCase() === wanted) ?? column;
}

/** A text split at the commas that are not inside ( ) or quotes: the parts of a list cell. */
export function listParts(text: string): string[] {
  const parts: string[] = [];
  let depth = 0, start = 0, quote = '';
  for (let i = 0; i < text.length; i++) {
    const ch = text[i];
    if (quote) {
      if (ch === quote) quote = '';
    } else if (ch === '"' || ch === '\'') quote = ch;
    else if (ch === '(') depth++;
    else if (ch === ')') depth = Math.max(0, depth - 1);
    else if (ch === ',' && depth === 0) {
      parts.push(text.slice(start, i));
      start = i + 1;
    }
  }
  parts.push(text.slice(start));
  return parts.map(p => p.trim()).filter(p => p !== '');
}

/** A name a formula can read as it stands (as the engine's TableCells.Word). */
export function isSafeWord(name: string): boolean {
  const reserved = ['me', 'here', 'and', 'or', 'not', 'yes', 'no', 'true', 'false'];
  return /^[A-Za-z][A-Za-z0-9 ]*$/.test(name) && !reserved.includes(name.toLowerCase());
}

/** How often a table is used "for each row", by the kind of part that uses it. */
export interface TableUses {
  rules: number;
  steps: number;
  actions: number;
  lines: number;
  tests: number;
}

/** Counts, per table name (lower case), the parts of a game that run for each of its rows. */
export function countTableUses(game: any): Record<string, TableUses> {
  const uses: Record<string, TableUses> = {};
  const add = (part: any, kind: keyof TableUses) => {
    const name = typeof part?.each === 'string' ? part.each.trim().toLowerCase() : '';
    if (!name) return;
    (uses[name] ??= {rules: 0, steps: 0, actions: 0, lines: 0, tests: 0})[kind]++;
  };
  // v0.52: a "for each row" block counts as steps (and, in a file from before v0.52, a step or inner rule with "each")
  const top = new Set(game?.rules ?? []);
  for (const rule of everyRule(game?.rules)) {
    add(rule, top.has(rule) ? 'rules' : 'steps');
    for (const step of stepsOf(rule?.actions)) add(step, 'steps');
  }
  for (const block of everyBlock(game?.rules)) add(block, 'steps');
  for (const button of game?.manualTriggers ?? []) add(button, 'actions');
  for (const line of game?.permissions?.entries ?? []) add(line, 'lines');
  for (const test of game?.tests ?? []) add(test, 'tests');
  return uses;
}

/** "12 rules · 1 action · 2 permission lines" ('' = nothing runs for each row yet). */
export function usesText(uses: TableUses | undefined): string {
  if (!uses) return '';
  const say = (n: number, one: string, many: string) => n ? `${n} ${n === 1 ? one : many}` : '';
  return [
    say(uses.rules, 'rule', 'rules'), say(uses.steps, 'step', 'steps'), say(uses.actions, 'action', 'actions'),
    say(uses.lines, 'permission line', 'permission lines'), say(uses.tests, 'test', 'tests'),
  ].filter(t => t).join(' · ');
}
