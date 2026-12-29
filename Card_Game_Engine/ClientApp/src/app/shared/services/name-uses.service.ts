import {inject, Injectable, Injector, signal} from '@angular/core';
import {Subject} from 'rxjs';
import {NamedThing, NamePlace} from './game-variants.service';
import {SignalRService} from './signalr.service';
import {namesHeld, nameTakenProblem, sameName} from '../functions/names-rule';

/** How a thing is looked up: by its id where it has one (it keeps it through a rename), else by its name. */
export interface NameKey {
  kind: string;
  name?: string | null;
  of?: string | null;
  id?: number | null;
}

/**
 * Where each named thing of the game in the builder is used (v0.48). The builder asks the server after every
 * change it applies (as it asks for checks); the pages read it here, so a page shows the uses of the game as it
 * was applied, under the names it had then. Going to a place is asked here and done by the builder.
 */
@Injectable({providedIn: 'root'})
export class NameUsesService {
  /** Every named thing with its places (empty: not known yet). */
  readonly things = signal<NamedThing[]>([]);

  /** A place someone asked to go to (the builder opens its page and shows it). */
  readonly goTo$ = new Subject<{ pointer: string, from?: string }>();

  /**
   * The place being shown (v0.48): its pointer, and the key the page that holds it marks its item with
   * ("variable:12"). A folded rule that holds it unfolds; a page opens the item.
   */
  readonly focus = signal<{ pointer: string, key: string } | null>(null);

  find(key: NameKey): NamedThing | undefined {
    const same = (a?: string | null, b?: string | null) => (a ?? '').trim().toLowerCase() === (b ?? '').trim().toLowerCase();
    const sameOf = (t: NamedThing) => key.of == null || t.of == null || same(t.of, key.of);
    return this.things().find(t => t.kind === key.kind && sameOf(t) && (key.id != null && t.id != null
      ? t.id === key.id
      : same(t.name, key.name)));
  }

  places(key: NameKey): NamePlace[] {
    return this.find(key)?.places ?? [];
  }

  /**
   * Asks the person before something used is removed: true when it is not used or they said yes. The message
   * names the first places ("Bid is used in 4 places: ...").
   */
  confirmRemove(key: NameKey, called: string): boolean {
    const places = this.places(key);
    if (places.length === 0) return true;
    const shown = places.slice(0, 6).map(p => `• ${p.where}`);
    if (places.length > 6) shown.push(`• ...and ${places.length - 6} more`);
    return confirm(`${called} is used in ${places.length} ${places.length === 1 ? 'place' : 'places'}:\n${shown.join('\n')}\n\n` +
      'Remove it anyway? Those places will need fixing (the Checks page will list them).');
  }

  goTo(place: NamePlace, from?: string) {
    this.goTo$.next({pointer: place.pointer, from});
  }

  /** Goes to where a thing is defined (its variable, function, table, column, player...). */
  goToDefinition(thing: NamedThing, from?: string) {
    if (thing.at) this.goTo$.next({pointer: thing.at, from});
  }

  /**
   * The named thing a formula names at a spot of its text (the caret): a name after a dot gives the variable or
   * column it is (game.Bid, me.Score, row.Hand), a table's name after tables. its table, a word before "(" its
   * function, and a word or a quoted text a choice, player or side of that name. Undefined: nothing of the game's there.
   */
  thingAt(text: string, at: number, rowTable: string | null = null): NamedThing | undefined {
    const things = this.things();
    const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
    const named = (kinds: string[], name: string, of?: string) =>
      kinds.map(kind => things.find(t => t.kind === kind && same(t.name, name) && (of == null || same(t.of ?? '', of))))
        .find(t => !!t);

    // Quoted text: a choice, player or side of that name
    const quotes = [...text.matchAll(/"([^"]*)"/g)].find(m => m.index! < at && at <= m.index! + m[0].length);
    if (quotes) return named(['choice', 'player', 'team'], quotes[1]);

    // A word: before "(" a function, else a choice, player or side (or a table, before ".")
    const word = [...text.matchAll(/[A-Za-z_][\w]*/g)].find(m => m.index! <= at && at <= m.index! + m[0].length);
    if (!word) return undefined;
    const after = text.slice(word.index! + word[0].length).trimStart();
    if (after.startsWith('(')) return named(['function'], word[0]);
    // A word after a dot is something of what is before the dot (this.Side, me.Hand, tables.Seats)
    const before = text.slice(0, word.index!).trimEnd();
    if (before.endsWith('.')) {
      if (/(^|[^\w.])tables\s*\.$/i.test(before)) return named(['table'], word[0]);
      return this.memberOf(text, before.length - 1, word[0], rowTable);
    }
    return named(['choice', 'player', 'team', 'function', 'variable'], word[0]);
  }

  /**
   * v0.53: what the chain before the dot at `dot` is, in the words subjectOf uses (card, cards, cell, cells, player,
   * players, team, teams, row, table, tables, game); null when it can't be told. The colours of the engine's words
   * ask it, so a word is coloured only after what it can follow (top after a cell, not after a player).
   */
  dotSubject(text: string, dot: number, rowTable: string | null = null): string | null {
    return subjectOf(this.game(), this.things(), text, dot, 0, rowTable)?.is ?? null;
  }

  // ---- v0.49: a name after a dot, read as a property of what is before the dot

  private injector = inject(Injector);

  /** The game in the builder as applied (the variant on screen while one is open). */
  private game(): any {
    return this.injector.get(SignalRService).createGameForm?.value ?? {};
  }

  /**
   * The thing `name` stands for after the dot at `dot`: a card variable after a card (this, c in a list of cards,
   * here.cards.first), a player variable or a table column after a player (me, North, game.Turn), a team variable
   * after a side, a column after a row or a table (row.Hand, Seats.Hand), a game variable after game. When what is
   * before the dot can't be told, a variable, else a column of that name.
   */
  private memberOf(text: string, dot: number, name: string, rowTable: string | null): NamedThing | undefined {
    const game = this.game();
    const things = this.things();
    const variable = (scope?: number) => {
      const found = (game.variables ?? []).find((v: any) => sameName(v?.name, name) && (scope == null || Number(v?.scope) === scope));
      if (!found) return undefined;
      return things.find(t => t.kind === 'variable' && t.id != null && t.id === found.id)
        ?? things.find(t => t.kind === 'variable' && sameName(t.name, found.name));
    };
    /** v0.60: a timer read like a variable: game.Turn_Clock, me.Clock when each player has one. */
    const timer = (each: boolean) =>
      (game.timers ?? []).some((t: any) => sameName(t?.name, name) && !!t?.each === each) ? things.find(t => t.kind === 'timer' && sameName(t.name, name)) : undefined;
    const column = (table?: string) =>
      things.find(t => t.kind === 'column' && sameName(t.name, name) && (table == null || sameName(t.of, table)));
    const subject = subjectOf(game, things, text, dot, 0, rowTable);
    switch (subject?.is) {
      case 'card':
        return variable(CARD_SCOPE);
      case 'player':
        return variable(PLAYER_SCOPE) ?? timer(true) ?? column() ?? variable();
      case 'team':
        return variable(TEAM_SCOPE) ?? column() ?? variable();
      case 'game':
        return variable(GAME_SCOPE) ?? timer(false) ?? variable();
      // v0.50: a name after a list is every item's (game.players.Score, tables.Seats.Hand)
      case 'players':
        return variable(PLAYER_SCOPE) ?? column();
      case 'teams':
        return variable(TEAM_SCOPE) ?? column();
      case 'cards':
        return variable(CARD_SCOPE);
      case 'table':
        return column(subject.table) ?? column();
      case 'row':
        return column(subject.table) ?? column();
      default:
        return variable() ?? column();
    }
  }

  /** v0.60: the game's timers. */
  timers(): { name: string, each?: boolean }[] {
    return (this.game().timers ?? []).filter((t: any) => t?.name?.trim());
  }

  // ---- v0.49: one name, one thing

  /**
   * What already has this name in the game, as a page shows it under the field ("The player variable Score already
   * has this name."), or null when it is free. The one rule (shared/functions/names-rule.ts) every page asks.
   * `place`: where the name is or goes in the game file ("/variables/3", "/tables/1/columns/-" for a new column),
   * so a thing never clashes with itself. `lay`: lays the open page's draft over the game (its `draftGame`).
   * `scope`: a new variable's scope (a card, player or side variable may share a column's name).
   */
  nameTakenBy(name: unknown, place: string | null, lay?: (game: any) => void, scope?: number | null): string | null {
    const game = {...this.game()};
    lay?.(game);
    return nameTakenProblem(game, name, place, scope);
  }

  /** Every name the rule covers in the game (with the open page's draft laid over it): what a copy must not take. */
  namesInUse(lay?: (game: any) => void): string[] {
    const game = {...this.game()};
    lay?.(game);
    return namesHeld(game).map(h => h.name);
  }
}

const GAME_SCOPE = 0, PLAYER_SCOPE = 1, TEAM_SCOPE = 2, CARD_SCOPE = 3;

/** What a formula's value before a dot is, as far as `memberOf` needs to know. */
interface DotSubject {
  is: 'timer' | 'card' | 'cards' | 'cell' | 'cells' | 'player' | 'players' | 'team' | 'teams' | 'row' | 'table' | 'tables' | 'game';
  /** A table's or a row's table, when known. */
  table?: string;
}

/** What a variable's type (a number) or a column's or a function input's type (a word) holds. */
function subjectOfType(type: unknown): DotSubject | null {
  if (typeof type === 'number') {
    const byVariable: Record<number, DotSubject['is']> = {3: 'player', 4: 'players', 5: 'cards', 6: 'cell'};
    return byVariable[type] ? {is: byVariable[type]} : null;
  }
  const byWord: Record<string, DotSubject['is']> = {
    player: 'player', players: 'players', team: 'team', cell: 'cell', cells: 'cells', card: 'card',
    'list of card': 'cards', 'list of player': 'players', 'list of cell': 'cells',
  };
  const is = byWord[String(type ?? '').trim().toLowerCase()];
  return is ? {is} : null;
}

/** The pieces of the chain that ends just before `end` (a dot): "this", "me", "Hand", "cell(12)", "first". */
function chainBefore(text: string, end: number): { pieces: string[], start: number } {
  const pieces: string[] = [];
  let i = end;
  for (; ;) {
    let j = i;
    while (j > 0 && text[j - 1] === ' ') j--;
    let start = j;
    if (j > 0 && text[j - 1] === ')') start = openingOf(text, j - 1);
    if (start < 0) break;
    while (start > 0 && /\w/.test(text[start - 1])) start--;
    if (start === j) break;
    pieces.unshift(text.slice(start, j));
    i = start;
    if (i > 0 && text[i - 1] === '.') {
      i--;
      continue;
    }
    break;
  }
  return {pieces, start: i};
}

/** The "(" that the ")" at `close` closes (-1: none). */
function openingOf(text: string, close: number): number {
  let depth = 0;
  for (let i = close; i >= 0; i--) {
    if (text[i] === ')') depth++;
    else if (text[i] === '(' && --depth === 0) return i;
  }
  return -1;
}

/** What the chain before the dot at `dot` is (null: can't be told). */
function subjectOf(game: any, things: NamedThing[], text: string, dot: number, depth = 0,
                   rowTable: string | null = null): DotSubject | null {
  const {pieces} = chainBefore(text, dot);
  if (!pieces.length || depth > 4) return null;
  let subject = headOf(game, things, text, pieces[0], depth, rowTable);
  for (const piece of pieces.slice(1)) {
    if (!subject) return null;
    subject = stepOf(game, subject, piece.replace(/\(.*$/s, ''));
  }
  return subject;
}

/** What the first piece of a chain is. */
function headOf(game: any, things: NamedThing[], text: string, piece: string, depth: number,
                rowTable: string | null): DotSubject | null {
  const word = piece.replace(/\(.*$/s, '');
  const lower = word.toLowerCase();
  if (lower === 'this') return {is: 'card'};
  if (lower === 'me' || lower === 'owner') return {is: 'player'};
  if (lower === 'tables') return {is: 'tables'};
  // v0.50: the part's "For each row of" table (rowTableOf): row.Hand is that table's Hand
  if (lower === 'row') return rowTable ? {is: 'row', table: rowTable} : {is: 'row'};
  if (lower === 'game') return {is: 'game'};
  if (lower === 'cell' || lower === 'here' || lower === 'there') return {is: 'cell'};
  if (lower === 'cells') return {is: 'cells'};
  if (lower === 'players') return {is: 'players'};
  if (things.some(t => t.kind === 'player' && sameName(t.name, word))) return {is: 'player'};
  if (things.some(t => t.kind === 'team' && sameName(t.name, word))) return {is: 'team'};
  // v0.61: each cell of a way: here.path(up, until c => c.count > 0)
  if (new RegExp(`\\b(until|while)\\s+${word.replace(/\W/g, '')}\\s*=>`, 'i').test(text)) return {is: 'cell'};
  // An item a list is asked about: me.Hand.cards.count(c => c.Side = P1)
  const lambda = new RegExp(`\\(\\s*${word.replace(/\W/g, '')}\\s*=>`, 'g');
  for (const match of text.matchAll(lambda)) {
    let method = match.index!;
    while (method > 0 && /\w/.test(text[method - 1])) method--;
    if (method === match.index! || method === 0 || text[method - 1] !== '.') continue;
    const list = subjectOf(game, things, text, method - 1, depth + 1, rowTable);
    if (list?.is === 'cards' || list?.is === 'cell') return {is: 'card'};
    if (list?.is === 'players') return {is: 'player'};
    if (list?.is === 'cells') return {is: 'cell'};
  }
  // An input of one of the game's functions (cards.where(...), p.Score)
  for (const fn of game.functions ?? []) {
    const input = (fn?.inputs ?? []).find((i: any) => sameName(i?.name, word));
    if (input) return subjectOfType(input.type);
  }
  return null;
}

/** What `subject.piece` is. */
function stepOf(game: any, subject: DotSubject, piece: string): DotSubject | null {
  const lower = piece.toLowerCase();
  const scoped = (scope: number) => {
    const variable = (game.variables ?? []).find((v: any) => sameName(v?.name, piece) && Number(v?.scope) === scope);
    return variable ? subjectOfType(Number(variable.type)) : null;
  };
  switch (subject.is) {
    case 'cell':
      return lower === 'cards' ? {is: 'cards'} : lower === 'top' ? {is: 'card'}
        // v0.61: up, go(...) lead to a cell and path(...) gives cells, unless a table found by cells has such a column
        : cellColumn(game, piece) ?? (LEADS_TO_A_CELL.has(lower) ? {is: 'cell'} : lower === 'path' ? {is: 'cells'} : null);
    case 'cells':
      if (['where', 'sort', 'take', 'skip', 'reverse', 'distinct', 'plus', 'without', 'path'].includes(lower) || LEADS_TO_A_CELL.has(lower)) return {is: 'cells'};
      return lower === 'cards' ? {is: 'cards'} : ['first', 'last', 'at', 'random', 'find'].includes(lower) ? {is: 'cell'} : null;
    case 'cards':
      if (['first', 'last', 'top', 'bottom', 'at', 'random', 'max', 'min', 'highest', 'lowest'].includes(lower)) return {is: 'card'};
      return ['where', 'sort', 'take', 'skip', 'shuffle', 'reverse', 'cards'].includes(lower) ? {is: 'cards'} : null;
    case 'players':
      if (['first', 'last', 'at', 'random', 'next'].includes(lower)) return {is: 'player'};
      return ['where', 'sort'].includes(lower) ? {is: 'players'} : null;
    case 'teams':
      if (['first', 'last', 'at', 'random'].includes(lower)) return {is: 'team'};
      return ['where', 'sort'].includes(lower) ? {is: 'teams'} : null;
    case 'tables':
      return (game.tables ?? []).some((t: any) => sameName(t?.name, piece)) ? {is: 'table', table: piece} : null;
    case 'player':
      return scoped(PLAYER_SCOPE) ?? timerSubject(game, piece, true) ?? columnSubject(game, piece) ?? (lower === 'team' ? {is: 'team'} : null);
    case 'team':
      return scoped(TEAM_SCOPE) ?? columnSubject(game, piece);
    case 'game':
      return lower === 'players' ? {is: 'players'} : lower === 'teams' ? {is: 'teams'} : scoped(GAME_SCOPE) ?? timerSubject(game, piece, false);
    case 'table':
      // tables.Seats.at(0), .first: one of its rows; tables.Seats.Hand: every row's
      return ['first', 'last', 'at', 'random'].includes(lower) ? {is: 'row', table: subject.table} : columnSubject(game, piece, subject.table);
    case 'row':
      return lower === 'next' || lower === 'previous' ? subject : columnSubject(game, piece, subject.table);
    default:
      return null;
  }
}

/** v0.61: what leads from a cell to one other cell (the engine's Expression.Ways). */
const LEADS_TO_A_CELL = new Set(['up', 'down', 'left', 'right', 'up_left', 'up_right', 'down_left', 'down_right', 'go']);

/** v0.61: what a column of a table found by its cells holds (cell(5).Owner). */
function cellColumn(game: any, name: string): DotSubject | null {
  const byCell = (game.tables ?? []).filter((t: any) =>
    (t?.columns ?? []).some((c: any) => sameName(c?.name, t.key) && /^cells?$/i.test(String(c?.type ?? ''))));
  return columnSubject({tables: byCell}, name);
}

/** v0.60: one of the game's timers (each: one of those every player has). */
const timerSubject = (game: any, name: string, each: boolean): DotSubject | null =>
  (game.timers ?? []).some((t: any) => sameName(t?.name, name) && !!t?.each === each) ? {is: 'timer'} : null;

/** What a table's column holds (its table when given, else any table's column of that name). */
function columnSubject(game: any, name: string, table?: string): DotSubject | null {
  for (const t of game.tables ?? []) {
    if (table != null && !sameName(t?.name, table)) continue;
    const column = (t?.columns ?? []).find((c: any) => sameName(c?.name, name));
    if (column) return subjectOfType(String(column.type ?? '').toLowerCase());
  }
  return null;
}
