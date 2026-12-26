import {
  AudienceEnum,
  isPickVariableType,
  VariableScopeEnum,
  variableScopeOptions,
  VariableTypeEnum,
  variableTypeOptions
} from './variable';
import {columnTypeOptions} from './game-table';
import {isFunctionName} from './game-function';
import {ButtonBotsPressEnum, ButtonWhenUnavailableEnum} from './manual-trigger';
import {nameTakenProblem} from '../../../shared/functions/names-rule';

/**
 * v0.49: what the builder can make where a missing name is typed, one entry per kind of named thing (the
 * `NameKinds` of the engine). A new kind is one entry here (its blank, its form's fields, where it goes) plus a
 * line in the engine's NameGuess and its model property: the strip, the small form, "On its page", "+ New..."
 * rows and the "made for you" tag read everything from here.
 *
 * Everything works on the game file's JSON (plain objects), so the same entry adds to the applied game, to a
 * way to play's game itself and to an open page's draft.
 */

/** What a builder page is called in the address (create-game's BuilderSection, kept as text here). */
export type CreatorPage = 'variables' | 'tables' | 'functions' | 'buttons' | 'timers' | 'players' | 'deck';

/** One field of the small form, drawn by one form for every kind. */
export interface CreatorField {
  /** The property of the draft it edits. */
  key: string;
  label: string;
  /**
   * text: one line; choice: a list (options); formula: a formula box (coloured like the others); choices: the
   * names of a Choice variable's choices, typed with commas; note: words only.
   */
  kind: 'text' | 'choice' | 'formula' | 'choices' | 'note';
  options?: { value: any, display: string }[];
  hint?: string;
  required?: boolean;
}

/** Which offers a kind has: made here, made then shown on its page, made at once (when the engine is sure). */
export interface CreatorOffers {
  here: boolean;
  page: boolean;
  auto: boolean;
}

/** What the game around a new thing gives its form: the players (a Player's start), what ids are taken. */
export interface CreatorContext {
  players: { id: number, role: string }[];
}

export interface NameCreator {
  kind: string;
  /** "variable", "choice", "column"... as people read it ("+ New variable…"). */
  label: string;
  /** The page that lists it (the Players page for players and sides). */
  page: CreatorPage;
  /** The page's title, for "Open the Players page" and "More on its page". */
  pageTitle: string;
  offers: CreatorOffers;
  /**
   * A new thing of this kind as its page's own "Add" makes it, with this name (no id). The page's Add uses the
   * same blank, so something made where it is typed is exactly something made on its page.
   */
  blank?(name: string, context: CreatorContext): any;
  /** The fields of the small form, for this draft (a Choice variable shows its choices...). */
  fields?(draft: any, context: CreatorContext): CreatorField[];
  /** A field changed: keep the rest of the draft sensible (a new type gets its empty start value). */
  changed?(draft: any, key: string, context: CreatorContext): void;
  /** What is wrong with the draft (null: it can be made). `of`: the table or variable it belongs to. */
  problem?(draft: any, game: any, of: string | null): string | null;
  /**
   * Puts the thing into a game file (JSON, changed in place) with the next free id from `ids` (a draft that has
   * an id keeps it: the same thing put into a second game), and says where it is (a JSON pointer) and what it
   * became. A problem: it can't go there (its table or variable is gone).
   */
  add?(game: any, draft: any, of: string | null, ids: IdSource): { pointer: string, item: any } | { problem: string };
  /** Finds the thing again in a game file (for Undo and for approving it), by id where it has one. */
  find?(game: any, item: any, of: string | null): { list: any[], index: number } | null;
  /** What counts as changing it (approves a made-for-you thing); the tag itself never counts. */
  essence?(item: any): unknown;
  /** One line about it, for the form's title ("a number each player has"). */
  words?(draft: any): string;
}

/** The ids a new thing must not take: every id of that list in the game, its way to play's game and its ways. */
export type IdSource = (list: string, inside?: any[]) => number;

const same = (a: unknown, b: unknown) => String(a ?? '').trim().toLowerCase() === String(b ?? '').trim().toLowerCase();
const clean = (name: unknown) => String(name ?? '').trim().replace(/\s+/g, ' ');

/** A copy without the made-for-you tag, for comparing what a thing is. */
export function withoutTag<T>(item: T): T {
  if (!item || typeof item !== 'object') return item;
  const {madeForYou, ...rest} = item as any;
  return rest as T;
}

/** The empty start value of a variable type, as the Variables page gives it when the type is picked. */
export function emptyStart(type: VariableTypeEnum, optionIds: (number | string)[], playerIds: (number | string)[]): string {
  switch (Number(type)) {
    case VariableTypeEnum.Number:
      return '0';
    case VariableTypeEnum.Boolean:
      return 'false';
    case VariableTypeEnum.Enum:
      return optionIds.length ? String(optionIds[0]) : '';
    case VariableTypeEnum.Player:
      return playerIds.length ? String(playerIds[0]) : '';
    case VariableTypeEnum.PlayerList:
      return playerIds.join(',');
    default:
      return '';
  }
}

/** A new variable as the Variables page's "Add" makes it: a Number for the whole game, seen by everyone. */
export function blankVariable(name: string): any {
  return {
    name, type: VariableTypeEnum.Number, scope: VariableScopeEnum.Game, initialValue: '0', options: [],
    visibility: {audiences: [AudienceEnum.All], playerIds: [], teamIds: []},
  };
}

/** A new function as the Functions page's "New function" makes it. */
export function blankFunction(name: string): any {
  return {name, inputs: [{name: 'cards', type: 'list of card'}], formula: ''};
}

/** A new table as the Tables page's "Empty table" makes it. */
export function blankTable(name: string): any {
  return {name, columns: [{name: 'Name', type: 'text'}], rows: [{id: 1}]};
}

/** A new column as the Tables page's "Column" makes it. */
export function blankColumn(name: string): any {
  return {name, type: 'number'};
}

/** A new player action as the Player actions page's "Add" makes it (visibleTo: the first player, when known). */
export function blankButton(name: string, firstPlayer?: number | null): any {
  return {
    name, description: null, visibleTo: firstPlayer != null ? [firstPlayer] : [], availableWhen: '', shownWhen: '',
    whenUnavailable: ButtonWhenUnavailableEnum.GreyOut, botsPress: ButtonBotsPressEnum.AnyTime,
  };
}

/** v0.60: a new timer as the Timers page's "Add" makes it: 30 seconds, one for the game, in the turn bar. */
export function blankTimer(name: string): any {
  return {name, time: '30'};
}

/** The draft laid over the kind's blank: the engine's guess wins, the page's defaults fill the rest. */
export function draftOver(creator: NameCreator, draft: any, context: CreatorContext): any {
  const name = clean(draft?.name);
  const base = creator.blank ? creator.blank(name, context) : {name};
  return {...base, ...JSON.parse(JSON.stringify(draft ?? {})), name};
}

const nameProblem = (draft: any, taken: string[], what: string): string | null => {
  const name = clean(draft?.name);
  if (!name) return 'Give it a name.';
  if (/[\[\]:"]/.test(name)) return 'A name can\'t hold [ ] : or ".';
  if (taken.some(t => same(t, name))) return `The game already has a ${what} named ${name}.`;
  return null;
};

/**
 * v0.49, one name, one thing: a variable's, table's, column's or function's name is checked by the one name rule
 * (names-rule.ts) against every such name of the game. `place`: where the new thing goes ("/tables/2/columns/-").
 */
const ruleProblem = (draft: any, game: any, place: string): string | null => {
  const name = clean(draft?.name);
  if (!name) return 'Give it a name.';
  return nameTakenProblem(game, name, place, draft?.scope);
};

const variableOf = (game: any, of: string | null) =>
  (game?.variables ?? []).findIndex((v: any) => same(v?.name, of));
const tableOf = (game: any, of: string | null) =>
  (game?.tables ?? []).findIndex((t: any) => same(t?.name, of));

const typeWords: Record<number, string> = {
  [VariableTypeEnum.Number]: 'a number', [VariableTypeEnum.Boolean]: 'a yes / no', [VariableTypeEnum.Enum]: 'a choice',
  [VariableTypeEnum.Player]: 'a player', [VariableTypeEnum.PlayerList]: 'a list of players',
  [VariableTypeEnum.Cards]: 'some cards', [VariableTypeEnum.Cell]: 'a cell',
};
const scopeWords: Record<number, string> = {
  [VariableScopeEnum.Game]: 'for the whole game', [VariableScopeEnum.Player]: 'each player has',
  [VariableScopeEnum.Team]: 'each team has', [VariableScopeEnum.Card]: 'each card has',
};

const VARIABLE: NameCreator = {
  kind: 'variable', label: 'variable', page: 'variables', pageTitle: 'Variables',
  offers: {here: true, page: true, auto: true},
  blank: name => blankVariable(name),
  fields(draft, context) {
    const type = Number(draft.type);
    const fields: CreatorField[] = [
      {key: 'name', label: 'Name', kind: 'text', required: true},
      {key: 'type', label: 'Type', kind: 'choice', options: variableTypeOptions.map(o => ({value: o.value, display: o.display}))},
    ];
    if (!isPickVariableType(type)) fields.push({
      key: 'scope', label: 'Whose', kind: 'choice',
      options: variableScopeOptions.map(o => ({value: o.value, display: o.display})),
    });
    if (type === VariableTypeEnum.Enum) fields.push({key: 'options', label: 'Choices', kind: 'choices', hint: 'Names, with commas: Bidding, Playing'});
    if (Number(draft.scope) === VariableScopeEnum.Card) {
      fields.push({key: 'initialValue', label: 'Value for every card', kind: 'formula'});
    } else if (type === VariableTypeEnum.Number) {
      fields.push({key: 'initialValue', label: 'Starts at', kind: 'text'});
    } else if (type === VariableTypeEnum.Boolean) {
      fields.push({key: 'initialValue', label: 'Starts at', kind: 'choice', options: [{value: 'false', display: 'No'}, {value: 'true', display: 'Yes'}]});
    } else if (type === VariableTypeEnum.Enum) {
      fields.push({key: 'initialValue', label: 'Starts at', kind: 'choice',
        options: (draft.options ?? []).map((o: any) => ({value: String(o.id), display: o.name}))});
    } else if (type === VariableTypeEnum.Player) {
      fields.push({key: 'initialValue', label: 'Starts at', kind: 'choice',
        options: context.players.map(p => ({value: String(p.id), display: p.role}))});
    }
    return fields;
  },
  changed(draft, key, context) {
    if (key === 'type') {
      if (isPickVariableType(draft.type)) draft.scope = VariableScopeEnum.Game;
      if (Number(draft.type) === VariableTypeEnum.Enum && !(draft.options ?? []).length)
        draft.options = [{id: 1, name: 'Choice 1'}, {id: 2, name: 'Choice 2'}];
      if (Number(draft.type) !== VariableTypeEnum.Enum) draft.options = [];
    }
    if (key === 'type' || key === 'options') {
      const ids = (draft.options ?? []).map((o: any) => o.id);
      if (key === 'type' || !ids.map(String).includes(String(draft.initialValue)))
        draft.initialValue = emptyStart(draft.type, ids, context.players.map(p => p.id));
    }
  },
  problem: (draft, game) => ruleProblem(draft, game, '/variables/-'),
  add(game, draft, _of, ids) {
    const item = {...draft, id: draft.id ?? ids('variables')};
    (game.variables ??= []).push(item);
    return {pointer: `/variables/${game.variables.length - 1}`, item};
  },
  find(game, item) {
    const list = game?.variables ?? [];
    const index = list.findIndex((v: any) => item.id != null ? v?.id === item.id : same(v?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: v => [clean(v?.name), Number(v?.type), Number(v?.scope), String(v?.initialValue ?? ''),
    (v?.options ?? []).map((o: any) => clean(o?.name)), v?.askAtStart === true],
  words: d => `${typeWords[Number(d?.type)] ?? 'a value'} ${scopeWords[Number(d?.scope)] ?? ''}`.trim(),
};

const CHOICE: NameCreator = {
  kind: 'choice', label: 'choice', page: 'variables', pageTitle: 'Variables',
  offers: {here: true, page: true, auto: true},
  blank: name => ({name}),
  fields: () => [{key: 'name', label: 'Name', kind: 'text', required: true}],
  problem(draft, game, of) {
    const at = variableOf(game, of);
    if (at < 0) return `The game has no variable named ${of}.`;
    return nameProblem(draft, (game.variables[at].options ?? []).map((o: any) => o?.name), `choice of ${of}`);
  },
  add(game, draft, of, ids) {
    const at = variableOf(game, of);
    if (at < 0) return {problem: `The game has no variable named ${of}.`};
    const variable = game.variables[at];
    const options = variable.options ??= [];
    const item = {...draft, id: draft.id ?? ids('options', options)};
    options.push(item);
    // A Choice variable without a start value starts at its first choice
    if (Number(variable.type) === VariableTypeEnum.Enum && !String(variable.initialValue ?? '').trim())
      variable.initialValue = String(options[0].id);
    return {pointer: `/variables/${at}/options/${options.length - 1}`, item};
  },
  find(game, item, of) {
    const at = variableOf(game, of);
    const list = at < 0 ? [] : game.variables[at].options ?? [];
    const index = list.findIndex((o: any) => item.id != null ? o?.id === item.id : same(o?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: o => [clean(o?.name), o?.number ?? null, o?.formula ?? null],
  words: () => 'a choice',
};

const COLUMN: NameCreator = {
  kind: 'column', label: 'column', page: 'tables', pageTitle: 'Tables',
  offers: {here: true, page: true, auto: true},
  blank: name => blankColumn(name),
  fields: () => [
    {key: 'name', label: 'Name', kind: 'text', required: true},
    {key: 'type', label: 'Type', kind: 'choice', options: columnTypeOptions.map(o => ({value: o.value, display: o.display}))},
  ],
  problem(draft, game, of) {
    const at = tableOf(game, of);
    if (at < 0) return `The game has no table named ${of}.`;
    return ruleProblem(draft, game, `/tables/${at}/columns/-`);
  },
  add(game, draft, of) {
    const at = tableOf(game, of);
    if (at < 0) return {problem: `The game has no table named ${of}.`};
    const columns = game.tables[at].columns ??= [];
    const item = {...draft};
    columns.push(item);
    return {pointer: `/tables/${at}/columns/${columns.length - 1}`, item};
  },
  find(game, item, of) {
    const at = tableOf(game, of);
    const list = at < 0 ? [] : game.tables[at].columns ?? [];
    const index = list.findIndex((c: any) => same(c?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: c => [clean(c?.name), String(c?.type ?? '').toLowerCase(), c?.of ?? null, c?.formula ?? null],
  words: d => `a ${String(d?.type ?? 'number')} column`,
};

const FUNCTION: NameCreator = {
  kind: 'function', label: 'function', page: 'functions', pageTitle: 'Functions',
  offers: {here: true, page: true, auto: false},
  blank: name => blankFunction(name),
  fields: draft => [
    {key: 'name', label: 'Name', kind: 'text', required: true, hint: 'One word: letters, digits and _'},
    {key: 'inputs', label: 'Inputs', kind: 'note',
      hint: (draft.inputs ?? []).length ? (draft.inputs ?? []).map((i: any) => `${i.name} (${i.type})`).join(', ') : 'none'},
    {key: 'formula', label: 'Answer', kind: 'formula', required: true},
  ],
  problem(draft, game) {
    if (!isFunctionName(draft?.name)) return 'One word: letters, digits and _, starting with a letter.';
    if (!String(draft?.formula ?? '').trim()) return 'Write the formula that answers.';
    return ruleProblem(draft, game, '/functions/-');
  },
  add(game, draft, _of, ids) {
    const item = {...draft, id: draft.id ?? ids('functions')};
    (game.functions ??= []).push(item);
    return {pointer: `/functions/${game.functions.length - 1}`, item};
  },
  find(game, item) {
    const list = game?.functions ?? [];
    const index = list.findIndex((f: any) => item.id != null && f?.id != null ? f.id === item.id : same(f?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: f => [clean(f?.name), f?.inputs ?? [], f?.with ?? [], String(f?.formula ?? '').trim()],
  words: () => 'a function',
};

const TABLE: NameCreator = {
  kind: 'table', label: 'table', page: 'tables', pageTitle: 'Tables',
  offers: {here: true, page: true, auto: false},
  blank: name => blankTable(name),
  fields: draft => [
    {key: 'name', label: 'Name', kind: 'text', required: true},
    {key: 'columns', label: 'Columns', kind: 'note',
      hint: (draft.columns ?? []).map((c: any) => `${c.name} (${c.type})`).join(', ') || 'none'},
  ],
  problem: (draft, game) => ruleProblem(draft, game, '/tables/-'),
  add(game, draft, _of, ids) {
    const item = {...draft, id: draft.id ?? ids('tables')};
    item.rows = (item.rows ?? []).map((row: any, i: number) => ({...row, id: row?.id ?? i + 1}));
    (game.tables ??= []).push(item);
    return {pointer: `/tables/${game.tables.length - 1}`, item};
  },
  find(game, item) {
    const list = game?.tables ?? [];
    const index = list.findIndex((t: any) => item.id != null && t?.id != null ? t.id === item.id : same(t?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: t => [clean(t?.name), t?.key ?? null, t?.columns ?? [], t?.rows ?? []],
  words: () => 'a table',
};

const BUTTON: NameCreator = {
  kind: 'button', label: 'player action', page: 'buttons', pageTitle: 'Player actions',
  offers: {here: true, page: true, auto: true},
  blank: (name, context) => blankButton(name, context.players[0]?.id ?? null),
  fields: () => [
    {key: 'name', label: 'Name', kind: 'text', required: true},
    {key: 'availableWhen', label: 'Usable when', kind: 'formula', hint: 'Empty: always'},
  ],
  problem: (draft, game) => nameProblem(draft, (game?.manualTriggers ?? []).map((b: any) => b?.name), 'player action'),
  add(game, draft, _of, ids) {
    // A player action's id is below zero (the rules' triggers list the engine's events by the ids above it)
    const item = {...draft, id: draft.id ?? -ids('manualTriggers')};
    (game.manualTriggers ??= []).push(item);
    return {pointer: `/manualTriggers/${game.manualTriggers.length - 1}`, item};
  },
  find(game, item) {
    const list = game?.manualTriggers ?? [];
    const index = list.findIndex((b: any) => item.id != null ? b?.id === item.id : same(b?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: b => {
    const {id, madeForYou, description, ...rest} = b ?? {};
    return JSON.stringify(Object.keys(rest).sort().map(k => [k, rest[k] ?? null]).filter(([, v]) => v !== '' && v !== null
      && !(Array.isArray(v) && !v.length)));
  },
  words: () => 'a player action',
};

/** v0.60: a timer, made from the list of a step or of "Runs when". */
const TIMER: NameCreator = {
  kind: 'timer', label: 'timer', page: 'timers', pageTitle: 'Timers',
  offers: {here: true, page: true, auto: false},
  blank: name => blankTimer(name),
  fields: () => [
    {key: 'name', label: 'Name', kind: 'text', required: true, hint: 'One word: Turn_Clock'},
    {key: 'time', label: 'How long', kind: 'formula', required: true, hint: 'Seconds: a number or a formula'},
    {key: 'each', label: 'Whose', kind: 'choice', options: [{value: '', display: 'One for the game'}, {value: 'each', display: 'Each player has one'}]},
  ],
  problem(draft, game) {
    if (!String(draft?.time ?? '').trim()) return 'Say how many seconds it runs.';
    return ruleProblem(draft, game, '/timers/-');
  },
  add(game, draft, _of, ids) {
    const {each, ...rest} = draft;
    const item = {...rest, ...(each ? {each: true} : {}), time: String(draft.time).trim(), id: draft.id ?? ids('timers')};
    (game.timers ??= []).push(item);
    return {pointer: `/timers/${game.timers.length - 1}`, item};
  },
  find(game, item) {
    const list = game?.timers ?? [];
    const index = list.findIndex((t: any) => item.id != null ? t?.id === item.id : same(t?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: t => [clean(t?.name), String(t?.time ?? '').trim(), !!t?.each, t?.place ?? null, t?.look ?? null],
  words: () => 'a timer',
};

/** Players and sides are never made where they are typed (a new seat needs its cards on the board, PO). */
/**
 * Seats and sides are never made from a formula (a seat needs its place and cards): only the Players page makes
 * them. A game file (the AI's) may still have them made for you: they are found and approved like the rest.
 */
const PLAYER: NameCreator = {
  kind: 'player', label: 'player', page: 'players', pageTitle: 'Players & teams',
  offers: {here: false, page: false, auto: false},
  find(game, item) {
    const list = game?.players ?? [];
    const index = list.findIndex((p: any) => item.id != null ? p?.id === item.id : same(p?.role, item.role));
    return index < 0 ? null : {list, index};
  },
  essence: p => [clean(p?.role), String(p?.description ?? ''), Number(p?.perspective ?? 0), p?.teamId ?? null],
};

const TEAM: NameCreator = {
  ...PLAYER, kind: 'team', label: 'side',
  find(game, item) {
    const list = game?.teams ?? [];
    const index = list.findIndex((t: any) => item.id != null ? t?.id === item.id : same(t?.name, item.name));
    return index < 0 ? null : {list, index};
  },
  essence: t => [clean(t?.name)],
};

/** Every kind the builder can offer for a missing name, by the engine's NameKinds string. */
export const NAME_CREATORS: Record<string, NameCreator> = {
  variable: VARIABLE, choice: CHOICE, column: COLUMN, function: FUNCTION, table: TABLE, button: BUTTON,
  player: PLAYER, team: TEAM, timer: TIMER,
};

/** The lists of a game file the made-for-you tag can be on, with the kind each holds (choices and columns inside). */
export function taggedThings(game: any): { kind: string, item: any, of: string | null, pointer: string }[] {
  const out: { kind: string, item: any, of: string | null, pointer: string }[] = [];
  (game?.variables ?? []).forEach((v: any, i: number) => {
    if (v?.madeForYou) out.push({kind: 'variable', item: v, of: null, pointer: `/variables/${i}`});
    (v?.options ?? []).forEach((o: any, j: number) => {
      if (o?.madeForYou) out.push({kind: 'choice', item: o, of: v.name, pointer: `/variables/${i}/options/${j}`});
    });
  });
  (game?.tables ?? []).forEach((t: any, i: number) => {
    if (t?.madeForYou) out.push({kind: 'table', item: t, of: null, pointer: `/tables/${i}`});
    (t?.columns ?? []).forEach((c: any, j: number) => {
      if (c?.madeForYou) out.push({kind: 'column', item: c, of: t.name, pointer: `/tables/${i}/columns/${j}`});
    });
  });
  (game?.functions ?? []).forEach((f: any, i: number) => {
    if (f?.madeForYou) out.push({kind: 'function', item: f, of: null, pointer: `/functions/${i}`});
  });
  (game?.manualTriggers ?? []).forEach((b: any, i: number) => {
    if (b?.madeForYou) out.push({kind: 'button', item: b, of: null, pointer: `/manualTriggers/${i}`});
  });
  (game?.players ?? []).forEach((p: any, i: number) => {
    if (p?.madeForYou) out.push({kind: 'player', item: p, of: null, pointer: `/players/${i}`});
  });
  (game?.teams ?? []).forEach((t: any, i: number) => {
    if (t?.madeForYou) out.push({kind: 'team', item: t, of: null, pointer: `/teams/${i}`});
  });
  return out;
}

/**
 * Approving by changing (v0.49): a page's result keeps a thing's made-for-you tag only while the thing is as it
 * was made. `before` is the game as applied; `made` what each thing was when it was made for you (a thing made
 * into a page's draft has no applied self yet). A thing whose applied self is no longer tagged was approved
 * meanwhile ("It's right"), and so was one approved in the draft (`approvedBefore`): its stale tag goes too.
 * Changes `after` in place.
 */
export function dropApprovedTags(before: any, after: any, made: (kind: string, item: any, of: string | null) => any | undefined,
                                 approvedBefore: (kind: string, item: any, of: string | null) => boolean) {
  for (const {kind, item, of} of taggedThings(after)) {
    const creator = NAME_CREATORS[kind];
    if (!creator?.find || !creator.essence) continue;
    const was = creator.find(before, item, of);
    const old = was ? was.list[was.index] : made(kind, item, of);
    const approved = was ? !was.list[was.index]?.madeForYou : approvedBefore(kind, item, of);
    const changed = old !== undefined && JSON.stringify(creator.essence(old)) !== JSON.stringify(creator.essence(item));
    if (approved || changed) delete item.madeForYou;
  }
}

/** Gets the object at a JSON pointer ("/variables/3/options/0") of a game file (undefined: not there). */
export function atPointer(game: any, pointer: string): any {
  let node = game;
  for (const part of pointer.split('/').slice(1)) {
    if (node == null) return undefined;
    node = node[part.replace(/~1/g, '/').replace(/~0/g, '~')];
  }
  return node;
}
