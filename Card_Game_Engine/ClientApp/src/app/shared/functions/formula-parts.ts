import {resolveColumns} from "../../create-game/namespace/classes/card-columns";

/** A piece of a formula or of a rule sentence: plain text, a variable of the game's, or a value a card has. */
export type FormulaPartKind = 'plain' | 'variable' | 'card';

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
}

/** Scope "Each card" (VariableScopeEnum.Card). */
const CARD_SCOPE = 3;

export function formulaNamesOf(game: { variables?: any[] | null, cardColumns?: any, tables?: any[] | null } | null | undefined): FormulaNames {
  const names: FormulaNames = {variables: new Set(), cards: new Set()};
  for (const variable of game?.variables ?? []) {
    const name = String(variable?.name ?? '').trim().toLowerCase();
    if (name) (variable.scope === CARD_SCOPE ? names.cards : names.variables).add(name);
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
 * with asName(). A bracket that names nothing of this game stays plain, as do quoted words.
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
  const pattern = /([^]*)|"[^"]*"|\[([^\[\]:]+)(:[^\[\]]*)?]/g;
  let at = 0;
  for (const match of source.matchAll(pattern)) {
    plain(source.slice(at, match.index));
    at = match.index! + match[0].length;
    if (match[1] !== undefined) {
      // A name a picker chose: a variable for sure, a card's value if the game says so
      parts.push({text: match[1], kind: kindOf(match[1]) === 'card' ? 'card' : 'variable'});
    } else if (match[2] !== undefined) {
      const kind = kindOf(match[2]);
      if (kind === 'plain') {
        plain(match[0]);
      } else {
        plain('[');
        parts.push({text: match[2], kind});
        plain((match[3] ?? '') + ']');
      }
    } else {
      plain(match[0]);
    }
  }
  plain(source.slice(at));
  return parts;
}
