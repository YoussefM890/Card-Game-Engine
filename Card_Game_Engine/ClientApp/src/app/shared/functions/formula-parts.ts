import {resolveColumns} from "../../create-game/namespace/classes/card-columns";

/**
 * v0.49: whose a name is, which sets its colour (each theme's --game-ink, --player-ink, --card-ink, --column-ink):
 * the game's variable, a player's or a team's, a card's (card variables, Rank, Suit, Color), a table's column.
 */
export type NameOwner = 'game' | 'player' | 'card' | 'column';

/**
 * A piece of a formula or of a rule sentence: plain text, a name of the game's (by whose it is), a function of the
 * game's (neutral: not a name's colour), or a value (a choice, a player or team, "me": grey).
 * v0.49: `missing` is a name written in a formula field that names nothing of the game (the engine says which).
 * v0.50: the words a name is reached from (game, me, this, row, tables, owner, here) are values too, each with a
 * hint saying what it means.
 */
/** v0.53: 'engine' is one of the engine's own words (top, count, max, game...). */
// v0.54: `mixed` is an or where and and or meet without brackets (the checker's warning, shown at the formula)
export type FormulaPartKind = 'plain' | NameOwner | 'function' | 'value' | 'engine' | 'missing' | 'mixed';

export interface FormulaPart {
  text: string;
  kind: FormulaPartKind;
  /** v0.49: what it is in plain words ("a player's variable"), so the colour is never the only sign. */
  hint?: string;
}

/** Around a variable's name where a sentence names one without brackets ("Set Phase to Playing"). */
export const NAME_OPEN = '';
export const NAME_CLOSE = '';
export const asName = (name: string): string => NAME_OPEN + name + NAME_CLOSE;

/** v0.49: a name of the game's: whose it is, and that in plain words. */
export interface NameInfo {
  owner: NameOwner;
  hint: string;
}

/** The game's names a formula can read, in lower case: its variables, and what its cards have. */
export interface FormulaNames {
  /** v0.49: every name a formula reads after a dot (lower case), with whose it is. */
  owners: Map<string, NameInfo>;
  /** Variables of the game, players and teams, and table columns (lower case). */
  variables: Set<string>;
  /** v0.50: the game's own variables (lower case), read after game. */
  gameVariables: Map<string, NameInfo>;
  /** v0.50: player and side variables (lower case), read after me., owner., a player's name or game.Turn. */
  ownerVariables: Map<string, NameInfo>;
  /** What cards have: card variables, Rank, Suit and Color (lower case). */
  cards: Set<string>;
  /** v0.48: the game's own functions, called by name before "(". */
  functions: Set<string>;
  /** v0.48: the choices of its Choice variables, as written (case kept, so "all" in a sentence isn't "All"). */
  choices: Set<string>;
  /** v0.49: its players' and teams' names, as written (values, like choices). */
  players: Set<string>;
  teams: Set<string>;
  /** v0.49: each column's name (lower case, the first table that has it) with its colour, and the tables' names. */
  columns: Map<string, NameInfo>;
  tables: Set<string>;
}

/** VariableScopeEnum: Game, Player, Team, Card ("Each card"). */
const PLAYER_SCOPE = 1, TEAM_SCOPE = 2, CARD_SCOPE = 3;

/** v0.49: what each owner's colour means, in plain words (the colour is never the only sign). */
export function ownerHint(owner: NameOwner, table?: string | null, team = false): string {
  switch (owner) {
    case 'game': return "the game's variable";
    case 'player': return team ? "a team's variable" : "a player's variable";
    case 'card': return "a card's value";
    case 'column': return table ? `a column of ${table}` : 'a table column';
  }
}

export function formulaNamesOf(game: {
  variables?: any[] | null, cardColumns?: any, tables?: any[] | null, functions?: any[] | null, timers?: any[] | null,
  players?: any[] | null, teams?: any[] | null
} | null | undefined): FormulaNames {
  const names: FormulaNames = {
    owners: new Map(), variables: new Set(), cards: new Set(), functions: new Set(), choices: new Set(),
    players: new Set(), teams: new Set(), columns: new Map(), tables: new Set(), gameVariables: new Map(),
    ownerVariables: new Map(),
  };
  /** Each column's name (lower case): the first table that has it, as written. */
  const columnOf = new Map<string, {column: string, table: string}>();
  // v0.45: a table's columns (row.Hand, me.Hand, tables.Seats.Hand). First, so a variable of the same name wins
  // where nothing before the dot says which.
  for (const table of game?.tables ?? []) {
    const shown = String(table?.name ?? '').trim();
    const tableName = shown.toLowerCase();
    if (tableName) names.tables.add(tableName);
    for (const column of table?.columns ?? []) {
      const name = String(column?.name ?? '').trim().toLowerCase();
      if (!name) continue;
      const info: NameInfo = {owner: 'column', hint: ownerHint('column', shown)};
      if (!columnOf.has(name)) columnOf.set(name, {column: String(column.name).trim(), table: shown});
      if (!names.columns.has(name)) names.columns.set(name, info);
      names.variables.add(name);
      names.owners.set(name, info);
      if (tableName) {
        names.variables.add(`${tableName}.${name}`);
        names.owners.set(`${tableName}.${name}`, info);
      }
    }
  }
  for (const variable of game?.variables ?? []) {
    const name = String(variable?.name ?? '').trim().toLowerCase();
    if (name) {
      const scope = Number(variable.scope);
      const owner: NameOwner = scope === CARD_SCOPE ? 'card' : scope === PLAYER_SCOPE || scope === TEAM_SCOPE ? 'player' : 'game';
      (owner === 'card' ? names.cards : names.variables).add(name);
      const info: NameInfo = {owner, hint: ownerHint(owner, null, scope === TEAM_SCOPE)};
      names.owners.set(name, info);
      if (owner === 'game') names.gameVariables.set(name, info);
      if (owner === 'player') names.ownerVariables.set(name, info);
    }
    for (const option of variable?.options ?? []) {
      const choice = String(option?.name ?? '').trim();
      if (choice) names.choices.add(choice);
    }
  }
  // v0.60: a timer is read like a variable: game.Turn_Clock, or me.Clock when each player has one
  for (const timer of game?.timers ?? []) {
    const name = String(timer?.name ?? '').trim().toLowerCase();
    if (!name || names.owners.has(name)) continue;
    const info: NameInfo = timer.each ? {owner: 'player', hint: "a player's timer"} : {owner: 'game', hint: "the game's timer"};
    names.variables.add(name);
    names.owners.set(name, info);
    (timer.each ? names.ownerVariables : names.gameVariables).set(name, info);
  }
  for (const fn of game?.functions ?? []) {
    const name = String(fn?.name ?? '').trim().toLowerCase();
    if (name) names.functions.add(name);
  }
  for (const player of game?.players ?? []) {
    const name = String(player?.role ?? '').trim();
    if (name) names.players.add(name);
  }
  for (const team of game?.teams ?? []) {
    const name = String(team?.name ?? '').trim();
    if (name && !team?.solo) names.teams.add(name);
  }
  // Rank, Suit and Color, under the names this game gives them
  const columns = resolveColumns(game?.cardColumns);
  for (const column of [columns.rank, columns.suit, columns.color]) {
    if (column.off || !column.name) continue;
    const name = column.name.trim().toLowerCase();
    names.cards.add(name);
    names.owners.set(name, {owner: 'card', hint: ownerHint('card')});
  }
  return names;
}

/** A piece being split, before paths are read: `word` marks a name-like piece a path is made of. */
interface Piece extends FormulaPart {
  word: boolean;
}

const OWNERS = new Set<FormulaPartKind>(['game', 'player', 'card', 'column']);

/**
 * Splits a formula or a sentence so the names of the game's own things can be shown apart from the engine's words:
 * a name after a dot (game.Phase, me.Score, this.Side, row.Hand, tables.Seats.Hand), a name wrapped with asName(),
 * a function of the game's before "(", and a word or quoted text that is one of its choices (P1, "Passed"). Anything
 * that names nothing of this game stays plain.
 *
 * v0.49: each name is marked by whose it is (game, player, card, column); a path takes its last name's
 * (game.Turn.Morale is a player's, this.Side a card's, row.Hand a column's), while dots and operators stay plain.
 * v0.50: what comes before the dot says whose a name is (game. a game variable, row. and tables.T. a column, this. a
 * card's value, me. / owner. / a player's name a player's or side's variable or a column found by them). Choices,
 * players, teams and the words a name is reached from are values; the game's functions are their own kind.
 */
export function formulaParts(text: string | null | undefined, names: FormulaNames): FormulaPart[] {
  const pieces = split(text ?? '', names);
  readPaths(pieces);
  const parts: FormulaPart[] = [];
  for (const {text: piece, kind, hint} of pieces) {
    if (!piece) continue;
    const last = parts[parts.length - 1];
    if (kind === 'plain' && last?.kind === 'plain') last.text += piece;
    else parts.push(kind === 'plain' || !hint ? {text: piece, kind} : {text: piece, kind, hint});
  }
  return parts;
}

/**
 * v0.50: the words a name is reached from, and what each means (the hover note says it). v0.51: made from the
 * engine's one list of words when it answers (FormulaWordsService); these are for the moment before.
 */
export const SUBJECT_WORDS: Record<string, string> = {
  game: "the game: game.Round is the game's variable, game.players every player",
  me: 'the player acting or looking: me.Score is their score',
  owner: 'the player or side this step works through, one after another',
  this: 'the card asked about (picked, taken, or being worked out)',
  row: 'the row a part "for each row" is at: row.Hand is its Hand',
  tables: "the game's tables: tables.Seats is its rows, tables.Seats.Hand every row's Hand",
  here: 'the cell being decided (a move permission)',
  moved: 'the cards that moved (in a rule started by Card Moved): moved.first.Cost',
  changed: 'the player or side whose variable changed (in a rule started by a Variable trigger): changed.Score',
};

/**
 * The words of the chain before a dot at `at` (the dot's place), first to last: "tables.Seats.at(0)." gives
 * tables, Seats, at; a call counts by its name. Empty when no word stands before the dot.
 */
function chainBefore(source: string, at: number): string[] {
  const words: string[] = [];
  let k = at;
  while (k > 0 && source[k] === '.') {
    k--;
    while (k >= 0 && source[k] === ' ') k--;
    if (source[k] === ')') {
      let depth = 0;
      for (; k >= 0; k--) {
        if (source[k] === ')') depth++;
        else if (source[k] === '(' && --depth === 0) break;
      }
      k--;
    }
    const word = /([A-Za-z_][A-Za-z0-9_]*)$/.exec(source.slice(0, k + 1))?.[1];
    if (!word) break;
    words.unshift(word);
    k -= word.length;
    while (k >= 0 && source[k] === ' ') k--;
  }
  return words;
}

function split(source: string, names: FormulaNames): Piece[] {
  const pieces: Piece[] = [];
  const plain = (piece: string) => piece && pieces.push({text: piece, kind: 'plain', word: false});
  const named = (name: string): NameInfo | undefined => names.owners.get(name.trim().toLowerCase());
  const push = (piece: string, info: NameInfo | undefined) =>
    pieces.push(info ? {text: piece, kind: info.owner, hint: info.hint, word: true} : {text: piece, kind: 'plain', word: true});
  const value = (word: string): string | null =>
    names.choices.has(word) ? 'a choice' : names.players.has(word) ? 'a player' : names.teams.has(word) ? 'a team' : null;
  const cardInfo: NameInfo = {owner: 'card', hint: ownerHint('card')};
  // The names a lambda gives (c in c => c.Points): each is a card or another item, never a value of the game's
  const locals = new Set([...source.matchAll(/\b([A-Za-z_]\w*)\s*=>/g)].map(m => m[1].toLowerCase()));
  /** Whose the name after the dot is, by what comes before it (v0.50). */
  const afterDot = (name: string, chain: string[]): NameInfo | undefined => {
    const lower = name.toLowerCase();
    const first = chain[0]?.toLowerCase();
    const last = chain[chain.length - 1]?.toLowerCase();
    if (first === 'game' && chain.length === 1) return names.gameVariables.get(lower);
    if (first === 'tables' && chain.length === 1) return undefined; // a table's name
    if (first === 'row' && chain.every((w, i) => i === 0 || ['next', 'previous'].includes(w.toLowerCase())))
      return names.columns.get(lower);
    if (first === 'tables' && (chain.length === 2 || (chain.length === 3 && last === 'at'))) return names.columns.get(lower);
    if (last === 'top' || last === 'first' || last === 'last' || first === 'this' || (chain.length === 1 && locals.has(first!)))
      return names.cards.has(lower) ? cardInfo : named(name);
    if (last === 'players' || last === 'teams' || first === 'me' || first === 'owner' ||
      (chain.length === 1 && [...names.players, ...names.teams].some(n => n.toLowerCase() === first)))
      return names.ownerVariables.get(lower) ?? names.columns.get(lower);
    return named(name);
  };
  // asName | a quoted text | .name after a word or ")" | a word (a function before "(")
  const pattern = /\uE000([^\uE001]*)\uE001|"([^"]*)"|(?<=[\w)])\s*\.\s*([A-Za-z_]\w*)|\b([A-Za-z_]\w*)\b/g;
  let at = 0;
  for (const match of source.matchAll(pattern)) {
    plain(source.slice(at, match.index));
    at = match.index! + match[0].length;
    if (match[1] !== undefined) {
      // A name a picker chose: a variable for sure (the game's when the game doesn't say whose)
      const info = named(match[1]);
      pieces.push({text: match[1], kind: info?.owner ?? 'game', hint: info?.hint, word: false});
    } else if (match[2] !== undefined) {
      if (names.choices.has(match[2].trim())) {
        plain('"');
        pieces.push({text: match[2], kind: 'value', hint: 'a choice', word: false});
        plain('"');
      } else {
        plain(match[0]);
      }
    } else if (match[3] !== undefined) {
      const dot = match.index! + match[0].indexOf('.');
      plain(match[0].slice(0, match[0].length - match[3].length));
      const call = /^\s*\(/.test(source.slice(at));
      push(match[3], call ? undefined : afterDot(match[3], chainBefore(source, dot)));
    } else {
      const word = match[4];
      const call = /^\s*\(/.test(source.slice(at));
      const lower = word.toLowerCase();
      const isValue = call ? null : value(word);
      const subject = !call && !locals.has(lower) && /^\s*\./.test(source.slice(at)) ? SUBJECT_WORDS[lower] : undefined;
      if (call && names.functions.has(lower)) pieces.push({text: word, kind: 'function', hint: "the game's function", word: false});
      else if (subject || (lower === 'me' && !call)) pieces.push({text: word, kind: 'value', hint: subject ?? SUBJECT_WORDS['me'], word: false});
      else if (isValue) pieces.push({text: word, kind: 'value', hint: isValue, word: true});
      else pieces.push({text: word, kind: 'plain', word: !call});
    }
  }
  plain(source.slice(at));
  return pieces;
}

/**
 * v0.49: a path (names joined by dots: game.Turn.Morale, this.Side, row.Hand) takes the colour
 * of its last name of the game's: the words before it get its kind; words after it (.count) stay as they are.
 */
function readPaths(pieces: Piece[]) {
  const words = pieces.map((piece, i) => piece.word ? i : -1).filter(i => i >= 0);
  // Two words are on one path when only a dot of plain text lies between them
  const joined = (a: number, b: number) => {
    const between = pieces.slice(a + 1, b);
    return between.every(piece => piece.kind === 'plain') && between.map(p => p.text).join('').trim() === '.';
  };
  let first = 0;
  while (first < words.length) {
    let end = first;
    while (end + 1 < words.length && joined(words[end], words[end + 1])) end++;
    let last = -1;
    for (let w = end; w > first; w--) {
      if (OWNERS.has(pieces[words[w]].kind)) {
        last = w;
        break;
      }
    }
    if (last > first) {
      const {kind, hint, text} = pieces[words[last]];
      for (let w = first; w < last; w++) {
        pieces[words[w]].kind = kind;
        pieces[words[w]].hint = `leads to ${text}, ${hint}`;
      }
    }
    first = end + 1;
  }
}
/**
 * v0.49: marks the names the engine found missing (their places in the text, end one past) on parts already split:
 * the letters keep their place, only their kind changes, so the coloured copy still covers the field letter for
 * letter. Places that don't fit the text are left alone.
 */
export function markMissing(parts: FormulaPart[], missing: { start: number, end: number }[] | null | undefined): FormulaPart[] {
  const spans = (missing ?? []).filter(m => m.end > m.start).sort((a, b) => a.start - b.start);
  if (!spans.length) return parts;
  const out: FormulaPart[] = [];
  const push = (text: string, kind: FormulaPartKind, hint?: string) => {
    if (!text) return;
    const last = out[out.length - 1];
    if (last && last.kind === kind && kind === 'plain') last.text += text;
    else out.push(hint && kind !== 'missing' ? {text, kind, hint} : {text, kind});
  };
  let at = 0;
  for (const part of parts) {
    const from = at, to = at + part.text.length;
    let cut = from;
    for (const span of spans) {
      if (span.end <= cut || span.start >= to) continue;
      const start = Math.max(span.start, cut), end = Math.min(span.end, to);
      push(part.text.slice(cut - from, start - from), part.kind, part.hint);
      push(part.text.slice(start - from, end - from), 'missing');
      cut = end;
    }
    push(part.text.slice(cut - from), part.kind, part.hint);
    at = to;
  }
  return out;
}
