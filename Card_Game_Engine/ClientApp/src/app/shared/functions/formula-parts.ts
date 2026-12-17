import {resolveColumns} from "../../create-game/namespace/classes/card-columns";

/** A piece of a formula or of a rule sentence: plain text, a variable of the game's, or a value a card has. */
export type FormulaPartKind = 'plain' | 'variable' | 'card' | 'function' | 'choice';

export interface FormulaPart {
  text: string;
  kind: FormulaPartKind;
}

/** Around a variable's name where a sentence names one without brackets ("Set Phase to Playing"). */
export const NAME_OPEN = '';
export const NAME_CLOSE = '';
export const asName = (name: string): string => NAME_OPEN + name + NAME_CLOSE;

/** The game's names a formula can read, in lower case: its variables, and what its cards have. */
export interface FormulaNames {
  variables: Set<string>;
  cards: Set<string>;
  /** v0.48: the game's own functions, called by name before "(". */
  functions: Set<string>;
  /** v0.48: the choices of its Choice variables, as written (case kept, so "all" in a sentence isn't "All"). */
  choices: Set<string>;
}

/** Scope "Each card" (VariableScopeEnum.Card). */
const CARD_SCOPE = 3;

export function formulaNamesOf(game: {
  variables?: any[] | null, cardColumns?: any, tables?: any[] | null, functions?: any[] | null
} | null | undefined): FormulaNames {
  const names: FormulaNames = {variables: new Set(), cards: new Set(), functions: new Set(), choices: new Set()};
  for (const variable of game?.variables ?? []) {
    const name = String(variable?.name ?? '').trim().toLowerCase();
    if (name) (variable.scope === CARD_SCOPE ? names.cards : names.variables).add(name);
    for (const option of variable?.options ?? []) {
      const choice = String(option?.name ?? '').trim();
      if (choice) names.choices.add(choice);
    }
  }
  for (const fn of game?.functions ?? []) {
    const name = String(fn?.name ?? '').trim().toLowerCase();
    if (name) names.functions.add(name);
  }
  // v0.45: a table's columns read like variables ([Hand:me], [Seats.Hand])
  for (const table of game?.tables ?? []) {
    const tableName = String(table?.name ?? '').trim().toLowerCase();
    for (const column of table?.columns ?? []) {
      const name = String(column?.name ?? '').trim().toLowerCase();
      if (!name) continue;
      names.variables.add(name);
      if (tableName) names.variables.add(`${tableName}.${name}`);
    }
  }
  // Rank, Suit and Color, under the names this game gives them
  const columns = resolveColumns(game?.cardColumns);
  for (const column of [columns.rank, columns.suit, columns.color]) {
    if (!column.off && column.name) names.cards.add(column.name.trim().toLowerCase());
  }
  return names;
}

/**
 * Splits a formula or a sentence so the names of the game's own things can be shown apart from the engine's words:
 * [Phase], [Score:me] and [Value:13] give their name (not the brackets or the owner), and so does a name wrapped
 * with asName(). v0.48: so do a name after a dot (this.Side, me.Score, .cards.first.Points), a function of the
 * game's before "(", and a word or quoted text that is one of its choices (P1, "Passed"). Anything that names
 * nothing of this game stays plain.
 */
export function formulaParts(text: string | null | undefined, names: FormulaNames): FormulaPart[] {
  const parts: FormulaPart[] = [];
  const source = text ?? '';
  const plain = (piece: string) => {
    if (!piece) return;
    const last = parts[parts.length - 1];
    if (last?.kind === 'plain') last.text += piece;
    else parts.push({text: piece, kind: 'plain'});
  };
  const kindOf = (name: string): FormulaPartKind => {
    const key = name.trim().toLowerCase();
    return names.cards.has(key) ? 'card' : names.variables.has(key) ? 'variable' : 'plain';
  };
  // asName | a quoted text | [name:owner] | .name after a name, ")" or "]" | a word (a function before "(")
  const pattern = /([^]*)|"([^"]*)"|\[([^\[\]:]+)(:[^\[\]]*)?]|(?<=[\w\])])\.([A-Za-z_]\w*)|\b([A-Za-z_]\w*)\b/g;
  let at = 0;
  for (const match of source.matchAll(pattern)) {
    plain(source.slice(at, match.index));
    at = match.index! + match[0].length;
    if (match[1] !== undefined) {
      // A name a picker chose: a variable for sure, a card's value if the game says so
      parts.push({text: match[1], kind: kindOf(match[1]) === 'card' ? 'card' : 'variable'});
    } else if (match[2] !== undefined) {
      if (names.choices.has(match[2].trim())) {
        plain('"');
        parts.push({text: match[2], kind: 'choice'});
        plain('"');
      } else {
        plain(match[0]);
      }
    } else if (match[3] !== undefined) {
      const kind = kindOf(match[3]);
      if (kind === 'plain') {
        plain(match[0]);
      } else {
        plain('[');
        parts.push({text: match[3], kind});
        plain((match[4] ?? '') + ']');
      }
    } else if (match[5] !== undefined) {
      const kind = kindOf(match[5]);
      plain('.');
      if (kind === 'plain') plain(match[5]);
      else parts.push({text: match[5], kind});
    } else {
      const word = match[6];
      const call = /^\s*\(/.test(source.slice(at));
      if (call && names.functions.has(word.toLowerCase())) parts.push({text: word, kind: 'function'});
      else if (!call && names.choices.has(word)) parts.push({text: word, kind: 'choice'});
      else plain(word);
    }
  }
  plain(source.slice(at));
  return parts;
}
