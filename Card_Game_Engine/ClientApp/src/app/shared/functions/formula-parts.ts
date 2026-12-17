import {resolveColumns} from "../../create-game/namespace/classes/card-columns";

/**
 * v0.49: whose a name is, which sets its colour (each theme's --game-ink, --player-ink, --card-ink, --column-ink):
 * the game's variable, a player's or a team's, a card's (card variables, Rank, Suit, Color), a table's column.
 */
export type NameOwner = 'game' | 'player' | 'card' | 'column';

/**
 * A piece of a formula or of a rule sentence: plain text, a name of the game's (by whose it is), a function of the
 * game's (neutral: not a name's colour), or a value (a choice, a player or team, "me": grey).
 * v0.49: `missing` is a name written in a formula field that names nothing of the game (the engine says which);
 * `unclear` is [Side] alone where a variable and a table column share the name (it means neither: no owner's colour,
 * a dotted line, and the hint says what to write).
 */
export type FormulaPartKind = 'plain' | NameOwner | 'function' | 'value' | 'missing' | 'unclear';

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
  /** v0.49: every name a formula reads in brackets or after a dot (lower case), with whose it is. */
  owners: Map<string, NameInfo>;
  /** Variables of the game, players and teams, and table columns (lower case). */
  variables: Set<string>;
  /** What cards have: card variables, Rank, Suit and Color (lower case). */
  cards: Set<string>;
  /** v0.48: the game's own functions, called by name before "(". */
  functions: Set<string>;
  /** v0.48: the choices of its Choice variables, as written (case kept, so "all" in a sentence isn't "All"). */
  choices: Set<string>;
  /** v0.49: its players' and teams' names, as written (values, like choices). */
  players: Set<string>;
  teams: Set<string>;
  /**
   * v0.49: names a card, player or side variable shares with a table column (lower case), with what to write
   * instead: [Side] alone is unclear (the engine refuses it), this.Side, [Side:me] and [Seats.Side] are not.
   */
  unclear: Map<string, string>;
  /**
   * v0.49: each column's name (lower case, the first table that has it) with its colour, and the tables' names:
   * a name after row. or a table's name is not a card's or player's (formulas don't read those yet: no colour).
   */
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
  variables?: any[] | null, cardColumns?: any, tables?: any[] | null, functions?: any[] | null,
  players?: any[] | null, teams?: any[] | null
} | null | undefined): FormulaNames {
  const names: FormulaNames = {
    owners: new Map(), variables: new Set(), cards: new Set(), functions: new Set(), choices: new Set(),
    players: new Set(), teams: new Set(), unclear: new Map(), columns: new Map(), tables: new Set(),
  };
  /** Each column's name (lower case): the first table that has it, as written. */
  const columnOf = new Map<string, {column: string, table: string}>();
  // v0.45: a table's columns read like variables ([Hand:me], [Seats.Hand]). First, so a variable of the same
  // name wins, as it does in the engine.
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
      names.owners.set(name, {owner, hint: ownerHint(owner, null, scope === TEAM_SCOPE)});
    }
    for (const option of variable?.options ?? []) {
      const choice = String(option?.name ?? '').trim();
      if (choice) names.choices.add(choice);
    }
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
  // A card, player or side variable that has a column's name: [Name] alone says neither (a game variable can't
  // have a column's name at all: the name rule refuses it)
  const scoped = [
    ...(game?.variables ?? []).filter(v => Number(v?.scope ?? 0) !== 0)
      .map(v => ({name: String(v?.name ?? '').trim(), scope: Number(v.scope)})),
    ...[columns.rank, columns.suit, columns.color].filter(c => !c.off && c.name).map(c => ({name: c.name.trim(), scope: CARD_SCOPE})),
    // The other names the engine reads a card by (OneName.CardReadNames): its Name, and Rank, Suit and Color when
    // the game calls them something else
    {name: 'Name', scope: CARD_SCOPE},
    ...[{standard: 'Rank', c: columns.rank}, {standard: 'Suit', c: columns.suit}, {standard: 'Color', c: columns.color}]
      .filter(({standard, c}) => !c.off && c.name && c.name.trim().toLowerCase() !== standard.toLowerCase())
      .map(({standard}) => ({name: standard, scope: CARD_SCOPE})),
  ];
  for (const {name, scope} of scoped) {
    const shared = columnOf.get(name.toLowerCase());
    if (!shared || !name) continue;
    const written = scope === CARD_SCOPE ? `this.${/^[A-Za-z_]\w*$/.test(name) ? name : `[${name}]`}`
      : scope === TEAM_SCOPE ? `[${name}:a side]` : `[${name}:me]`;
    names.unclear.set(name.toLowerCase(),
      `could be ${scope === CARD_SCOPE ? "a card's" : scope === TEAM_SCOPE ? "a side's" : "a player's"} ${name} or the column ` +
      `${shared.column} of ${shared.table}: write ${written}, or [${shared.table}.${shared.column}:me] ([${shared.table}.${shared.column}] in a rule for each row of ${shared.table})`);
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
 * [Phase], [Score:me] and [Value:13] give their name (not the brackets or the owner), and so does a name wrapped
 * with asName(). v0.48: so do a name after a dot (this.Side, me.Score, .cards.first.Points), a function of the
 * game's before "(", and a word or quoted text that is one of its choices (P1, "Passed"). Anything that names
 * nothing of this game stays plain.
 *
 * v0.49: each name is marked by whose it is (game, player, card, column); a path takes its last name's
 * (game.Turn.Morale is a player's, this.Side a card's, [Seats.Hand] a column's), while dots, brackets, ":" and
 * operators stay plain. Choices, players, teams and "me" are values; the game's functions are their own kind.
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

function split(source: string, names: FormulaNames): Piece[] {
  const pieces: Piece[] = [];
  const plain = (piece: string) => piece && pieces.push({text: piece, kind: 'plain', word: false});
  const named = (name: string): NameInfo | undefined => names.owners.get(name.trim().toLowerCase());
  const push = (piece: string, info: NameInfo | undefined) =>
    pieces.push(info ? {text: piece, kind: info.owner, hint: info.hint, word: true} : {text: piece, kind: 'plain', word: true});
  const value = (word: string): string | null =>
    names.choices.has(word) ? 'a choice' : names.players.has(word) ? 'a player'
      : names.teams.has(word) ? 'a team' : word.toLowerCase() === 'me' ? 'the player acting or looking' : null;
  // asName | a quoted text | [name:owner] | .name after a name, ")" or "]" | a word (a function before "(")
  const pattern = /([^]*)|"([^"]*)"|\[([^\[\]:]+)(:[^\[\]]*)?]|(?<=[\w\])])\.([A-Za-z_]\w*)|\b([A-Za-z_]\w*)\b/g;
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
      const info = named(match[3]);
      const unclear = !match[4] && !match[3].includes('.') ? names.unclear.get(match[3].trim().toLowerCase()) : undefined;
      if (unclear) {
        // [Side] where a variable and a column share the name: neither's colour
        plain('[');
        pieces.push({text: match[3], kind: 'unclear', hint: `[${match[3].trim()}] ${unclear}`, word: false});
        plain(']');
      } else if (!info) {
        plain(match[0]);
      } else {
        plain('[');
        // [Seats.Hand]: each name of the path in its colour, the dots plain
        match[3].split('.').forEach((segment, i) => {
          if (i) plain('.');
          push(segment, info);
        });
        if (match[4]) {
          // [Score:me]: the colon plain, a value after it grey
          plain(':');
          for (const piece of split(match[4].slice(1), names)) pieces.push({...piece, word: false});
        }
        plain(']');
      }
    } else if (match[5] !== undefined) {
      plain('.');
      // row.Side, Seats.Side, game.Turn, North.Score: a plain word before the dot is text to the engine, so nothing
      // after it is read (a column is [Seats.Side], a player's [Score:North]): no colour says it is
      const before = /([A-Za-z_]\w*)$/.exec(source.slice(0, match.index))?.[1];
      const lower = before?.toLowerCase();
      const unread = !!before && (lower === 'row' || lower === 'game' || names.tables.has(lower!) ||
        [...names.players, ...names.teams].some(n => n.toLowerCase() === lower));
      push(match[5], unread ? undefined : named(match[5]));
    } else {
      const word = match[6];
      const call = /^\s*\(/.test(source.slice(at));
      const isValue = call ? null : value(word);
      if (call && names.functions.has(word.toLowerCase())) pieces.push({text: word, kind: 'function', hint: "the game's function", word: false});
      else if (isValue) pieces.push({text: word, kind: 'value', hint: isValue, word: true});
      else pieces.push({text: word, kind: 'plain', word: !call});
    }
  }
  plain(source.slice(at));
  return pieces;
}

/**
 * v0.49: a path (names joined by dots: game.Turn.Morale, this.Side, [Turn].Score, [Seats.Hand]) takes the colour
 * of its last name of the game's: the words before it get its kind; words after it (.count) stay as they are.
 */
function readPaths(pieces: Piece[]) {
  const words = pieces.map((piece, i) => piece.word ? i : -1).filter(i => i >= 0);
  // Two words are on one path when only a dot (or "]." after a bracket) of plain text lies between them
  const joined = (a: number, b: number) => {
    const between = pieces.slice(a + 1, b);
    return between.every(piece => piece.kind === 'plain') && ['.', '].'].includes(between.map(p => p.text).join(''));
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
