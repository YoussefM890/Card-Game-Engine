import {Aside, Finding, Light, ME, SAM, State} from '../chapter';
import {JOINS, LUCK as SAYS} from '../sam-says';
import {Case, wrongIn} from './formula';
import {buttonOf, buttons, DECK, EMPTY, HIS, isUnused, list, MINE, onlySeenBy, seenBy} from './high-card';
import {POINTS_RULE, WIN_RULE} from './points';
import {checkMove, MoveWish} from './rule-check';
import {usableOf} from './usable';
import {ruleWith, Words} from './wishes';

/** v0.63: the hands of the variant "Three cards", piece by piece as chapter 7 makes them: a cell for each, the buttons that draw, and their rules. */

/** The player's hand, and Sam's: each beside its place. */
export const HAND = 8, HIS_HAND = 2, FULL = 3;
export const HANDS = [{player: ME, cell: HAND}, {player: SAM, cell: HIS_HAND}];

// ---- The cells

const PLAYER = (player: number) => 'Player ' + -player;
const SEEN = 'board.tool:Who sees it', NOT_USED = 'board.tool:Not used', LAYOUT = 'board.tool:Card layout';
const colourOf = (player: number) => 'board.seen:' + PLAYER(player), otherThan = (player: number) => player === ME ? SAM : ME;
const paintOver = (player: number, cell: number): Light[] => [{at: SEEN, hold: true}, {at: colourOf(player), hold: true}, {at: 'board.cell:' + cell}];

/** A cell of each player has both colours: every colour that is clicked is added. Sam says so at once, and how one goes away again. */
export const bothColours = (cells: typeof HANDS): Aside[] => cells.map(({player, cell}) => {
  const other = otherThan(player), {both, colour} = SAYS.paint;
  return {
    when: ({draft}) => !isUnused(draft, cell) && [ME, SAM].every(one => seenBy(draft, cell).includes(one as never)), mood: 'wow', light: paintOver(other, cell),
    say: both.replaceAll('{cell}', '' + cell).replaceAll('{colour}', colour[other]).replace('{player}', PLAYER(other)),
  };
});
/** A cell for all players works the other way round: the colour of a player takes that player out. */
export const takenOut = (cells: typeof HANDS): Aside[] => cells.map(({player, cell}) => ({
  when: ({game, draft}) => seenBy(game, cell) === 'everyone' && onlySeenBy(draft, cell, otherThan(player)), mood: 'wow', light: paintOver(player, cell),
  say: SAYS.paint.out[player].replaceAll('{cell}', '' + cell).replace('{colour}', SAYS.paint.colour[player]).replace('{player}', PLAYER(player)),
}));

type ByPlayer<T> = Readonly<Record<number, T>>;
type Seen = Readonly<Record<'asleep' | 'open' | 'nobody' | 'other', ByPlayer<Words>>> & { cell: ByPlayer<string> };

/** What isn't right yet with who sees these cells: each only its own player. */
export const checkOwn = ({draft: game}: State, cells: typeof HANDS, its: Seen): Finding[] => {
  const says = {...SAYS.paint, ...its}, found: Finding[] = [];
  cells.forEach(({player, cell}, line) => {
    if (!isUnused(game, cell) && onlySeenBy(game, cell, player)) return;
    const who = seenBy(game, cell), other = otherThan(player);
    const paint = (at: string, say: string, then: string): Light[] => [{at: SEEN, hold: true, say: says.tool}, {at, hold: true, say}, {at: 'board.cell:' + cell, say: then}];
    const key = isUnused(game, cell) ? 'asleep' : who === 'everyone' ? 'open' : who === 'nobody' ? 'nobody' : 'other';
    // (a colour that is there goes away with a second click; a cell without one isn't in the board's list any more)
    const light = key === 'other' ? paint(colourOf(other), says.off, says.off) : key === 'open' && game.grid?.[cell]?.visibility === 2 ? paint('board.seen:All Players', says.off, says.off)
      : paint(colourOf(player), says.pick[player], says.cell[player]);
    found.push({key: `${key}:${cell}`, line, ...says[key][player], light});
  });
  return found;
};

/** What isn't right yet with who sees the hands. */
export function checkHands(now: State): Finding[] {
  const says = SAYS.hands, game = now.draft, found = checkOwn(now, HANDS, says);
  for (const cell of EMPTY) {
    if (cell === HAND || cell === HIS_HAND || isUnused(game, cell)) continue;
    const words = (text: string) => text.replace('{cell}', '' + cell);
    found.push({key: 'awake:' + cell, line: 0, say: words(says.awake.say), hint: words(says.awake.hint), light: [{at: NOT_USED, hold: true}, {at: 'board.cell:' + cell}]});
  }
  return found;
}

/** What isn't right yet with how the cards lie in the hands. */
export function checkFan(now: State): Finding[] {
  const says = SAYS.fan, cells = HANDS.map(it => it.cell), wrong = (is: (cell: any) => boolean) => cells.filter(cell => !is(now.draft.grid?.[cell]));
  const lies = wrong(it => it?.layout === 'fan'), takes = wrong(it => it?.take === 'any');
  const light = (left: readonly number[]): Light[] => [
    {at: LAYOUT, hold: true, say: says.tool}, {at: 'board.layout', unless: 'board.lies:fan', say: says.pick}, {at: 'board.take', unless: 'board.takes:any', say: says.any},
    {at: left.slice(0, 1).map(cell => 'board.cell:' + cell), say: says.cells},
  ];
  const finding = (key: string, line: number, left: readonly number[], one: Words, both: Words): Finding[] =>
    left.length ? [{key: key + left, line, hint: '', say: (left.length > 1 ? both : one).say.replace('{cell}', '' + left[0]), light: light(left)}] : [];
  return [...finding('lies', 0, lies, says.pile, says.piles), ...finding('takes', 1, takes, says.top, says.tops)];
}

// ---- The buttons

/** Any hand, with a card on the table or without. */
const TABLES: readonly Case[] = [0, 1, 2, 3, 4].flatMap(mine => [0, 1, 2, 3, 4].flatMap(his => [0, 1].map(lies => (
  {cards: {[HAND]: mine, [HIS_HAND]: his, [MINE]: lies, [HIS]: lies, [DECK]: 52 - mine - his - 2 * lies}}))));

function mistake(game: any, player: number): Words & { key: string } | null {
  const text = String(buttonOf(game, player)?.availableWhen ?? ''), says = SAYS.draw, mine = player === ME ? HAND : HIS_HAND, other = player === ME ? HIS_HAND : HAND;
  const asks = (is: (it: Record<number, number>) => boolean) => !wrongIn(text, TABLES, it => is(it.cards!)), wrong = wrongIn(text, TABLES, it => it.cards![mine] < FULL);
  if (!wrong) return null;
  const key = 'why' in wrong ? wrong.why.why : asks(it => it[player === ME ? MINE : HIS] === 0) ? 'old' : asks(it => it[other] < FULL) ? 'other' : asks(it => it[mine] <= FULL) ? 'four'
    : asks(it => it[mine] > FULL) || asks(it => it[mine] >= FULL) ? 'backwards' : asks(it => it[mine] < 1) || asks(it => it[mine] < 2) ? 'fewer' : 'wrong';
  const words: Words = key === 'old' || key === 'other' ? says[key][player] : says[key];
  return {key, hint: words.hint, say: words.say.replace('{word}', () => 'why' in wrong ? wrong.why.word : ''), more: says.more[player]};
}

export const isDrawRight = (game: any, player: number) => !mistake(game, player);

/** What isn't right yet with the buttons: each works while its hand holds fewer than three cards. */
export const checkDraw = (now: State): Finding[] => buttons(now.draft).length > 2 ? [{key: 'many', line: 0, ...JOINS.button.many, light: [{at: 'buttons.delete:' + (buttons(now.draft).length - 1)}]}] : HANDS.flatMap(({player}, line) => {
  const {key, ...words} = mistake(now.draft, player) ?? {key: ''};
  return key ? [{key: `${player}:${key}`, line, ...(words as Words), light: [{at: usableOf(player)(now)}]}] : [];
});

/** Where this button stands in the list of buttons. */
export const rowOf = (game: any, player: number) => buttons(game).indexOf(buttonOf(game, player));

// ---- The rules

const startsWith = (rule: any, button: any) => !!button && list(rule.triggers).some(t => t.id === button.id);
const draws = (player: number, to: number, lands: MoveWish['lands']): MoveWish => ({
  button: game => buttonOf(game, player), from: DECK, to, otherButton: SAYS.moves.otherButton, lands,
  others: game => {
    const kept = [ruleWith(game, POINTS_RULE, {when: 0, mine: 0}), ruleWith(game, WIN_RULE, {when: 0, end: 0})];
    return list(game.rules).filter(rule => kept.includes(rule) || startsWith(rule, buttonOf(game, player === ME ? SAM : ME)));
  },
});
export const DRAWS: Readonly<Record<number, MoveWish>> = {[ME]: draws(ME, HAND, SAYS.moves.mine), [SAM]: draws(SAM, HIS_HAND, SAYS.moves.his)};

/** What isn't right yet with the two rules that bring a card. */
export const checkMoves = (now: State): Finding[] => HANDS.flatMap(({player}, line) => checkMove(now, DRAWS[player]).map(it => ({...it, key: `${player}:${it.key}`, line})));

/** All the rules that this player's button starts. */
export const rulesOf = (game: any, player: number): any[] => list(game.rules).filter(rule => startsWith(rule, buttonOf(game, player)));
/** Where the rule of this player's button is. */
export const ruleOf = (game: any, player: number) => list(game.rules).findIndex(rule => startsWith(rule, buttonOf(game, player)));

/** The boxes that say where its card lands. */
export const landsIn = (now: State): string[] => HANDS.flatMap(({player}) => {
  const at = ruleOf(now.draft, player);
  return at < 0 ? [] : list(now.draft.rules[at].actions).flatMap((step, i) => list(step.parameters).flatMap((p, n) => [2, 8].includes(p.id) ? [`rules.value:/${at}/actions/${i}|${n + 1}`] : []));
});
