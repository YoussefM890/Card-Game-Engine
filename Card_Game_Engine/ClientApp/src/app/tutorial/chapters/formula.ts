/**
 * v0.63: Sam reads a short formula of the player's, to see whether it asks what it should: he works it out for every case that can
 * be, and compares. So any way to write it is right, and he can say in which case a wrong one goes wrong. He only knows numbers,
 * comparisons, and / or / not, max and min, and the words he taught (`words`); the engine knows far more.
 */

/** What is not a formula (yet), or a word Sam doesn't know. */
export class Unreadable extends Error {
  constructor(readonly why: 'empty' | 'unfinished' | 'word', readonly word = '') { super(why); }
}

/** The number a word such as "cards(7)" stands for (null: he doesn't know it). Written small and without spaces. */
export type Words = (word: string) => number | null;

type Value = number | boolean;

const TOKEN = /\s*(?:(\d+(?:\.\d+)?)|(<=|>=|<>|!=|==|[=<>()+\-*/,])|([a-z_]\w*(?:\s*\([^()]*\))?(?:\s*\.\s*[a-z_]\w*(?:\s*\([^()]*\))?)*))/iy;

function tokensOf(text: string): string[] {
  const tokens: string[] = [];
  TOKEN.lastIndex = 0;
  while (TOKEN.lastIndex < text.trimEnd().length) {
    const at = TOKEN.lastIndex, found = TOKEN.exec(text);
    if (!found) throw new Unreadable('word', text.slice(at).trim().split(/\s/)[0]);
    // ("and (" is a word and a bracket, not a word with something in it; and what stands in max( ) is read piece by piece)
    const word = found[3]?.match(/^(and|or|not|max|min)\b/i)?.[1];
    if (word) TOKEN.lastIndex = found.index + found[0].toLowerCase().indexOf(word.toLowerCase()) + word.length;
    tokens.push((word ?? found[1] ?? found[2] ?? found[3]).toLowerCase().replace(/\s+/g, ''));
  }
  return tokens;
}

/** Works a formula out. Throws `Unreadable`. */
export function valueOf(text: string, words: Words): Value {
  if (!text.trim()) throw new Unreadable('empty');
  const tokens = tokensOf(text);
  let at = 0;
  const is = (...any: string[]) => any.includes(tokens[at]) ? tokens[at++] : null;
  const number = (value: Value): number => {
    if (typeof value !== 'number') throw new Unreadable('unfinished');
    return value;
  };
  const yesNo = (value: Value): boolean => {
    if (typeof value !== 'boolean') throw new Unreadable('unfinished');
    return value;
  };
  const atom = (): Value => {
    const token = tokens[at++];
    if (token === undefined) throw new Unreadable('unfinished');
    if (token === '(') {
      const value = or();
      if (!is(')')) throw new Unreadable('unfinished');
      return value;
    }
    if (token === '-') return -number(atom());
    if (/^\d/.test(token)) return Number(token);
    if (/^(true|yes)$/.test(token)) return true;
    if (/^(false|no)$/.test(token)) return false;
    if (!/^[a-z_]/.test(token) || /^(and|or)$/.test(token)) throw new Unreadable('unfinished');
    if (/^(max|min)$/.test(token) && is('(')) {
      const some = [number(or())];
      while (is(',')) some.push(number(or()));
      if (!is(')')) throw new Unreadable('unfinished');
      return Math[token as 'max'](...some);
    }
    const value = words(token);
    if (value === null) throw new Unreadable('word', token);
    return value;
  };
  const chain = (next: () => Value, signs: Record<string, (a: number, b: number) => number>) => (): Value => {
    let value = next();
    for (let sign = is(...Object.keys(signs)); sign; sign = is(...Object.keys(signs))) value = signs[sign](number(value), number(next()));
    return value;
  };
  const product = chain(atom, {'*': (a, b) => a * b, '/': (a, b) => a / b}), sum = chain(product, {'+': (a, b) => a + b, '-': (a, b) => a - b});
  const compare = (): Value => {
    const left = sum(), sign = is('=', '==', '<>', '!=', '<', '>', '<=', '>=');
    if (!sign) return left;
    const right = sum();
    switch (sign) {
      case '=': case '==': return left === right;
      case '<>': case '!=': return left !== right;
      case '<': return number(left) < number(right);
      case '>': return number(left) > number(right);
      case '<=': return number(left) <= number(right);
      default: return number(left) >= number(right);
    }
  };
  const not = (): Value => is('not') ? !yesNo(not()) : compare();
  // (both sides are read, so a word nobody knows is found on either)
  const and = (): Value => { let value = not(); while (is('and')) { const next = yesNo(not()); value = yesNo(value) && next; } return value; };
  const or = (): Value => { let value = and(); while (is('or')) { const next = yesNo(and()); value = yesNo(value) || next; } return value; };
  const value = or();
  if (at < tokens.length) throw new Unreadable(/^[a-z_,]/.test(tokens[at]) ? 'word' : 'unfinished', tokens[at]);
  return value;
}

/** A case: what lies where. */
export interface Case {
  /** How many cards lie on a cell. */
  cards?: Readonly<Record<number, number>>;
  /** How high the top card of a cell is. */
  ranks?: Readonly<Record<number, number>>;
  /** The Place of who presses the button, where there is such a variable. */
  place?: number;
  /** How high the card is that is asked itself (this.Rank), and the Points of the top card of a cell, where the cards have such a value. */
  card?: number;
  points?: Readonly<Record<number, number>>;
}

/** The words Sam taught, in one case: cards(7), cell(7).count, cell(7).top.rank, cell(7).top.Points, me.Place, this.Rank. A cell he says nothing of: empty. */
export const wordsIn = (it: Case): Words => written => {
  const word = it.place === undefined ? written : written.replace(/\bme\.place\b/g, '' + it.place);
  if (/^\d+$/.test(word)) return +word;
  const counts = word.match(/^cards\((\d+)\)$/) ?? word.match(/^cell\((\d+)\)(?:\.cards)?\.count$/);
  if (counts) return it.cards?.[+counts[1]] ?? (it.cards ? 0 : null);
  if (word === 'this.rank') return it.card ?? null;
  const [, cell, of] = word.match(/^cell\((\d+)\)\.(?:cards\.)?(?:top|first)\.(rank|points)$/) ?? [], all = of === 'points' ? it.points : it.ranks;
  return cell ? all?.[+cell] ?? (all ? 0 : null) : null;
};

type Wrong<V, T> = { why: Unreadable } | { is: readonly V[], first: T } | null;
/** What is wrong with a formula that should be true in some of these cases: null when it asks just that. */
export const wrongIn = <T extends Case>(text: string, cases: readonly T[], wanted: (it: T) => boolean): Wrong<boolean, T> => compare('boolean', text, cases, wanted);
/** ... and with one that says a number: this one in each case. */
export const offIn = <T extends Case>(text: string, cases: readonly T[], wanted: (it: T) => number): Wrong<number, T> => compare('number', text, cases, wanted);

function compare<V extends Value, T extends Case>(kind: 'boolean' | 'number', text: string, cases: readonly T[], wanted: (it: T) => V): Wrong<V, T> {
  try {
    const is = cases.map(it => {
      const value = valueOf(text, wordsIn(it));
      if (typeof value !== kind) throw new Unreadable('unfinished');
      return value as V;
    });
    const first = cases.find((it, i) => is[i] !== wanted(it));
    return first ? {is, first} : null;
  } catch (why) {
    if (why instanceof Unreadable) return {why};
    throw why;
  }
}
