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
   * names the first places ("[Bid] is used in 4 places: ...").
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
   * The named thing a formula names at a spot of its text (the caret): [Bid], [Score:me] and [Seats.Hand] give the
   * variable or column (a "[Seats.Hand]" written on its table's side gives the table), a word before "(" its function,
   * and a word or a quoted text a choice, player or side of that name. Undefined: nothing of the game's there.
   */
  thingAt(text: string, at: number): NamedThing | undefined {
    const things = this.things();
    const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
    const named = (kinds: string[], name: string, of?: string) =>
      kinds.map(kind => things.find(t => t.kind === kind && same(t.name, name) && (of == null || same(t.of ?? '', of))))
        .find(t => !!t);

    // Inside brackets: up to the first ":" is the name, the rest is whose it is (or a list index)
    const open = at > 0 ? text.lastIndexOf('[', at - 1) : -1;
    const close = open >= 0 ? text.indexOf(']', open) : -1;
    if (open >= 0 && close >= at) {
      const inside = text.slice(open + 1, close);
      const colon = inside.indexOf(':');
      const name = colon < 0 ? inside : inside.slice(0, colon);
      if (colon < 0 || at <= open + 1 + colon) {
        const dot = name.lastIndexOf('.');
        if (dot > 0) {
          const table = name.slice(0, dot), column = name.slice(dot + 1);
          return at <= open + 1 + dot ? named(['table'], table) : named(['column'], column, table) ?? named(['table'], table);
        }
        // v0.49: [Side] alone, where a variable and a column share the name, says neither: no guess (sharedAt)
        if (colon < 0 && named(['variable'], name) && named(['column'], name)) return undefined;
        return named(['variable'], name) ?? named(['column'], name);
      }
      // After the colon: a player or side named there ([Score:North])
      return named(['player', 'team'], inside.slice(colon + 1));
    }

    // Quoted text: a choice, player or side of that name
    const quotes = [...text.matchAll(/"([^"]*)"/g)].find(m => m.index! < at && at <= m.index! + m[0].length);
    if (quotes) return named(['choice', 'player', 'team'], quotes[1]);

    // A word: before "(" a function, else a choice, player or side (or a table, before ".")
    const word = [...text.matchAll(/[A-Za-z_][\w]*/g)].find(m => m.index! <= at && at <= m.index! + m[0].length);
    if (!word) return undefined;
    const after = text.slice(word.index! + word[0].length).trimStart();
    if (after.startsWith('(')) return named(['function'], word[0]);
    // v0.49: a word after a dot is something of what is before the dot (this.Side, me.Hand, Seats.Hand)
    const before = text.slice(0, word.index!).trimEnd();
    if (before.endsWith('.')) return this.memberOf(text, before.length - 1, word[0]);
    if (after.startsWith('.')) return named(['table'], word[0]) ?? named(['variable'], word[0]);
    return named(['choice', 'player', 'team', 'function', 'variable'], word[0]);
  }

  /**
   * v0.49: the variable and the column `[Side]` alone could each be (a name in two scopes, written with no owner),
   * when the caret is on such a name: both are offered, never one guessed. Undefined: not such a name.
   */
  sharedAt(text: string, at: number): [NamedThing, NamedThing] | undefined {
    const open = at > 0 ? text.lastIndexOf('[', at - 1) : -1;
    const close = open >= 0 ? text.indexOf(']', open) : -1;
    if (open < 0 || close < at) return undefined;
    const name = text.slice(open + 1, close);
    if (name.includes(':') || name.includes('.') || !name.trim()) return undefined;
    const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
    const things = this.things();
    const variable = things.find(t => t.kind === 'variable' && same(t.name, name) && t.at);
    const column = things.find(t => t.kind === 'column' && same(t.name, name) && t.at);
    return variable && column ? [variable, column] : undefined;
  }

  // ---- v0.49: a name after a dot, read as a property of what is before the dot

  private injector = inject(Injector);

  /** The game in the builder as applied (the variant on screen while one is open). */
  private game(): any {
    return this.injector.get(SignalRService).createGameForm?.value ?? {};
  }

  /**
   * The thing `name` stands for after the dot at `dot`: a card variable after a card (this, c in a list of cards,
   * here.cards.first), a player variable or a table column after a player (me, North, [Turn]), a team variable
   * after a side, a column after a row or a table (row.Hand, Seats.Hand), a game variable after game. When what is
   * before the dot can't be told, a variable, else a column of that name.
   */
  private memberOf(text: string, dot: number, name: string): NamedThing | undefined {
    const game = this.game();
    const things = this.things();
    const variable = (scope?: number) => {
      const found = (game.variables ?? []).find((v: any) => sameName(v?.name, name) && (scope == null || Number(v?.scope) === scope));
      if (!found) return undefined;
      return things.find(t => t.kind === 'variable' && t.id != null && t.id === found.id)
        ?? things.find(t => t.kind === 'variable' && sameName(t.name, found.name));
    };
    const column = (table?: string) =>
      things.find(t => t.kind === 'column' && sameName(t.name, name) && (table == null || sameName(t.of, table)));
    const subject = subjectOf(game, things, text, dot);
    switch (subject?.is) {
      case 'card':
        return variable(CARD_SCOPE);
      case 'player':
        return variable(PLAYER_SCOPE) ?? column() ?? variable();
      case 'team':
        return variable(TEAM_SCOPE) ?? column() ?? variable();
      case 'game':
        return variable(GAME_SCOPE) ?? variable();
      case 'table':
        return column(subject.table) ?? column();
      case 'row':
        return column(subject.table) ?? column();
      default:
        return variable() ?? column();
    }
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
  is: 'card' | 'cards' | 'cell' | 'cells' | 'player' | 'players' | 'team' | 'row' | 'table' | 'game';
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

/** The pieces of the chain that ends just before `end` (a dot): "this", "[Hand:me]", "cell(12)", "first". */
function chainBefore(text: string, end: number): { pieces: string[], start: number } {
  const pieces: string[] = [];
  let i = end;
  for (; ;) {
    let j = i;
    while (j > 0 && text[j - 1] === ' ') j--;
    let start = j;
    if (j > 0 && text[j - 1] === ']') {
      start = text.lastIndexOf('[', j - 1);
      if (start < 0) break;
    } else {
      if (j > 0 && text[j - 1] === ')') start = openingOf(text, j - 1);
      if (start < 0) break;
      while (start > 0 && /\w/.test(text[start - 1])) start--;
      if (start === j) break;
    }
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
function subjectOf(game: any, things: NamedThing[], text: string, dot: number, depth = 0): DotSubject | null {
  const {pieces} = chainBefore(text, dot);
  if (!pieces.length || depth > 4) return null;
  let subject = headOf(game, things, text, pieces[0], depth);
  for (const piece of pieces.slice(1)) {
    if (!subject) return null;
    subject = stepOf(game, subject, piece.replace(/\(.*$/s, ''));
  }
  return subject;
}

/** What the first piece of a chain is. */
function headOf(game: any, things: NamedThing[], text: string, piece: string, depth: number): DotSubject | null {
  if (piece.startsWith('[')) {
    const inside = piece.slice(1, -1);
    const name = inside.split(':')[0].trim();
    const dot = name.indexOf('.');
    if (dot > 0) return columnSubject(game, name.slice(dot + 1), name.slice(0, dot));
    const variable = (game.variables ?? []).find((v: any) => sameName(v?.name, name));
    return variable ? subjectOfType(Number(variable.type)) : columnSubject(game, name);
  }
  const word = piece.replace(/\(.*$/s, '');
  const lower = word.toLowerCase();
  if (lower === 'this') return {is: 'card'};
  if (lower === 'me') return {is: 'player'};
  if (lower === 'row') return {is: 'row'};
  if (lower === 'game') return {is: 'game'};
  if (lower === 'cell' || lower === 'here' || lower === 'there') return {is: 'cell'};
  if (lower === 'cells') return {is: 'cells'};
  if (lower === 'players') return {is: 'players'};
  if ((game.tables ?? []).some((t: any) => sameName(t?.name, word))) return {is: 'table', table: word};
  if (things.some(t => t.kind === 'player' && sameName(t.name, word))) return {is: 'player'};
  if (things.some(t => t.kind === 'team' && sameName(t.name, word))) return {is: 'team'};
  // An item a list is asked about: [Hand:me].cards.count(c => c.Side = P1)
  const lambda = new RegExp(`\\(\\s*${word.replace(/\W/g, '')}\\s*=>`, 'g');
  for (const match of text.matchAll(lambda)) {
    let method = match.index!;
    while (method > 0 && /\w/.test(text[method - 1])) method--;
    if (method === match.index! || method === 0 || text[method - 1] !== '.') continue;
    const list = subjectOf(game, things, text, method - 1, depth + 1);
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
      return lower === 'cards' ? {is: 'cards'} : null;
    case 'cells':
      return lower === 'cards' ? {is: 'cards'} : ['first', 'last', 'at', 'random'].includes(lower) ? {is: 'cell'} : null;
    case 'cards':
      if (['first', 'last', 'top', 'bottom', 'at', 'random', 'max', 'min', 'highest', 'lowest'].includes(lower)) return {is: 'card'};
      return ['where', 'sort', 'take', 'skip', 'shuffle', 'reverse', 'cards'].includes(lower) ? {is: 'cards'} : null;
    case 'players':
      if (['first', 'last', 'at', 'random', 'next'].includes(lower)) return {is: 'player'};
      return ['where', 'sort'].includes(lower) ? {is: 'players'} : null;
    case 'player':
      return scoped(PLAYER_SCOPE) ?? columnSubject(game, piece) ?? (lower === 'team' ? {is: 'team'} : null);
    case 'team':
      return scoped(TEAM_SCOPE) ?? columnSubject(game, piece);
    case 'game':
      return scoped(GAME_SCOPE);
    case 'table':
    case 'row':
      return columnSubject(game, piece, subject.table);
    default:
      return null;
  }
}

/** What a table's column holds (its table when given, else any table's column of that name). */
function columnSubject(game: any, name: string, table?: string): DotSubject | null {
  for (const t of game.tables ?? []) {
    if (table != null && !sameName(t?.name, table)) continue;
    const column = (t?.columns ?? []).find((c: any) => sameName(c?.name, name));
    if (column) return subjectOfType(String(column.type ?? '').toLowerCase());
  }
  return null;
}
