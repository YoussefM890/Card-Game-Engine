import {Finding, Light, ME, SAM, State} from '../chapter';
import {LINE_SAYS} from '../sam-says';
import {Case, valueOf, wordsIn, wrongIn} from './formula';
import {FULL, HAND, HIS_HAND} from './hand';
import {DECK, HIS, list, MINE} from './high-card';
import {pickIn} from './rule-check';
import {Words} from './wishes';

/** v0.63: who may move which card by hand: Sam reads the lines of the page Move permissions as the engine does, and tries every move. */

const ALLOW = 0, TAKE = 0, DROP = 1, BOTH = 2;
type Half = typeof TAKE | typeof DROP;

export const linesOf = (game: any): any[] => list(game.permissions?.entries);

/** The lowest line that fits decides, and what counts for everything when none does. (A question Sam can't read is never a yes.) */
function allowed(game: any, player: number, cell: number, half: Half, table: Case): boolean {
  const holds = (when: unknown) => {
    try { return !String(when ?? '').trim() || valueOf(String(when), wordsIn(table)) === true; } catch { return false; }
  };
  const line = linesOf(game).filter(it => (!list(it.playerIds).length || it.playerIds.includes(player)) && (!list(it.cells).length || it.cells.includes(cell))
    && [half, BOTH].includes(it.direction) && holds(it.when)).at(-1);
  return line ? line.effect === ALLOW : !game.permissions?.denyByDefault;
}

/** This player may move a card by hand from here to there now, as the cards lie on the table. */
export const mayMove = (game: any, player: number, from: number, to: number, cards: (cell: number) => number): boolean => {
  if (!list(game.modules).includes('permissions')) return true;
  const table = {cards: Object.fromEntries(CELLS.map(cell => [cell, cards(cell)]))};
  return allowed(game, player, from, TAKE, table) && allowed(game, player, to, DROP, table);
};

const CELLS = [DECK, HIS, HIS_HAND, MINE, HAND];
/** Where each player's hand and place are, and when he may put a card there: the player first, Sam after him. */
const WAYS: Readonly<Record<number, { hand: number, place: number, turn: (cards: Readonly<Record<number, number>>) => boolean }>> = {
  [ME]: {hand: HAND, place: MINE, turn: it => it[MINE] === 0}, [SAM]: {hand: HIS_HAND, place: HIS, turn: it => it[HIS] === 0 && it[MINE] === 1},
};
/** The table as it can be, in a game where these lines count. */
const TABLES: readonly Required<Pick<Case, 'cards'>>[] = [0, 1].flatMap(mine => [0, 1].flatMap(his => [1, FULL].map(hand => ({cards: {[DECK]: 40, [HIS]: his, [HIS_HAND]: hand, [MINE]: mine, [HAND]: hand}}))));

/** He may do all that he should ('less': no more than that is asked), and nothing else. */
function isRight(game: any, player: number, less = false): boolean {
  const {hand, place, turn} = WAYS[player];
  return TABLES.every(table => CELLS.every(from => !table.cards[from] || CELLS.every(to => {
    if (from === to) return true;
    const may = allowed(game, player, from, TAKE, table) && allowed(game, player, to, DROP, table), should = from === hand && to === place && turn(table.cards);
    return may === should || less && !may;
  })));
}

/** The player's line is right (and lets Sam do nothing that he shouldn't); so is Sam's. */
export const mayMine = (game: any) => isRight(game, ME) && isRight(game, SAM, true), mayBoth = (game: any) => isRight(game, ME) && isRight(game, SAM);

/** The player's own line is there and right, whatever he is doing with Sam's just now. */
export const keepsMine = (game: any) => linesOf(game).some(line => isFor(line, ME) && isRight({permissions: {...game.permissions, entries: [line]}}, ME));

/** Where the last one of them is (-1: none). */
const lastOf = (lines: readonly any[], is: (line: any, at: number) => boolean) => lines.reduce((last, line, at) => is(line, at) ? at : last, -1);
const isFor = (line: any, player: number) => list(line.playerIds).length === 1 && line.playerIds[0] === player;

/** Which line is this player's (-1: none yet): the one with his name, else the last one that isn't the other's. */
export function lineOf(game: any, player: number): number {
  const lines = linesOf(game), named = lastOf(lines, it => isFor(it, player)), first = lines.findIndex(it => isFor(it, ME));
  return named >= 0 ? player === ME ? first : named : player === ME ? lastOf(lines, it => !isFor(it, SAM)) : lastOf(lines, (_, i) => i !== first);
}

/** What the line asks before it counts. */
function wrongWhen(text: string, player: number): Words & { key: string } | null {
  const {turn} = WAYS[player], says = LINE_SAYS.when[player], wrong = wrongIn(text, TABLES, it => turn(it.cards!)), asks = (is: (it: Readonly<Record<number, number>>) => boolean) => !wrongIn(text, TABLES, it => is(it.cards!));
  if (!wrong) return null;
  const open = [...text].reduce((left, letter) => left + (letter === '(' ? 1 : letter === ')' ? -1 : 0), 0);
  const key = open ? 'bracket' : 'why' in wrong ? wrong.why.why : player === ME ? asks(it => it[HIS] === 0) ? 'other' : asks(it => it[MINE] > 0) ? 'backwards' : 'wrong'
    : asks(it => it[MINE] === 0) ? 'copied' : asks(it => it[HIS] === 0) ? 'early' : asks(it => it[MINE] > 0) ? 'often' : asks(it => it[HIS] === 0 || it[MINE] > 0) ? 'or' : 'wrong';
  const words = says[key] ?? LINE_SAYS.when.any[key];
  return {key, hint: words.hint, say: words.say.replace('{word}', () => 'why' in wrong ? wrong.why.word : ''), more: says['more'].hint};
}

/** Which line of the task each part of a permission belongs to. */
export type Parts = Readonly<Record<'effect' | 'players' | 'moving' | 'cells' | 'when', number>>;

/** What isn't right yet with the line of this player. */
export function checkLine(now: State, player: number, parts: Parts): Finding[] {
  const game = now.draft, says = LINE_SAYS, his = lineOf(game, player), {hand, place} = WAYS[player], other = player === ME ? SAM : ME;
  // (his only line is for Sam, and it isn't Sam's right one: he picked the wrong player)
  const at = his < 0 && player === ME && !isRight(game, SAM) ? linesOf(game).length - 1 : his, line = linesOf(game)[at];
  /** A line that is neither his nor the other's. */
  const spare = lastOf(linesOf(game), (it, i) => i !== at && (player === ME ? !isFor(it, SAM) : i !== lineOf(game, ME))), right = player === ME ? mayMine(game) : mayBoth(game);
  const many = (which: number): Finding => ({key: 'many', line: parts.effect, ...says.many, light: [{at: 'permissions.delete:' + which}]});
  if (right) return spare < 0 ? [] : [many(spare)];
  if (!game.permissions?.denyByDefault) return [{key: 'open', line: parts.effect, ...says.open, light: [{at: 'permissions.deny'}]}];
  if (!line) return [{key: 'none', line: parts.effect, ...says.none[player], light: [{at: player === ME ? 'permissions.add' : 'permissions.copy:' + lineOf(game, ME)}]}];

  const found: Finding[] = [], box = (part: string) => `permissions.${part}:${at}`;
  const add = (key: string, part: keyof Parts, words: Words, light: readonly Light[]) => found.push({...words, key: `${player}:${key}`, line: parts[part], light});
  const pick = (part: string, option: string) => pickIn(box(part), option);
  if (line.effect !== ALLOW) add('deny', 'effect', says.deny, pick('effect', 'Allow'));
  if (!isFor(line, player)) {
    const who = list(line.playerIds), is = !who.length ? 'everyone' : who.includes(player) ? 'both' : 'other';
    add(is, 'players', says.players[player][is], pick('players', 'Player ' + -(is === 'both' ? other : player)));
  }
  if (line.direction !== BOTH) add('half' + line.direction, 'moving', line.direction === TAKE ? says.take : says.drop, pick('moving', 'Taking from or putting onto'));
  const cells: number[] = list(line.cells), missing = [hand, place].filter(cell => !cells.includes(cell)), extra = cells.filter(cell => cell !== hand && cell !== place);
  if (missing.length || extra.length) {
    const is = !cells.length ? 'every' : missing.length === 2 && extra.length === 2 && player === SAM ? 'copied' : extra.length ? 'extra' : missing[0] === hand ? 'hand' : 'place', words = says.cells[player][is];
    const wrong = extra.length ? extra : missing;
    add('cells-' + is + wrong, 'cells', {...words, say: words.say.replace('{cell}', '' + wrong[0])}, [{at: wrong.map(cell => `permissions.cell:${at}|${cell}`), there: true}, {at: box('cells')}]);
  }
  const when = wrongWhen(String(line.when ?? ''), player);
  if (when) add('when-' + when.key, 'when', when, [{at: box('when')}]);
  // (all of it is right, and another line is in its way)
  return found.length ? found : [many(spare < 0 ? at : spare)];
}
