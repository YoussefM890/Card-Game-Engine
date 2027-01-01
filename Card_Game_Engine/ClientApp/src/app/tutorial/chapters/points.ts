import {Finding, ME, SAM, State, Task} from '../chapter';
import {NAMING, POINTS_SAY as SAYS, SEEN_SAYS, VARIABLE_SAYS} from '../sam-says';
import {SHUFFLE_RULE} from './cheating';
import {wrongIn} from './formula';
import {DECK, HIS, list, MINE} from './high-card';
import {HIS_MOVE} from './joins';
import {MY_MOVE} from './one';
import {doesMove, pickIn} from './rule-check';
import {InnerWish, RuleWish, ruleWith, SettingWish, StepWish, Words} from './wishes';

/** v0.63: the variables Score and Round and the two rules that use them, piece by piece as chapters 4 and 5 build them. */

const GAME = 0, EACH_PLAYER = 1;
export const variables = (game: any): any[] => list(game.variables);
/** A variable by its name, however big or small it is written. */
export const variableOf = (game: any, name: string): any => variables(game).find(v => String(v?.name ?? '').trim().toLowerCase() === name.toLowerCase());

export interface VariableWish {
  name: string;
  scope: number;
  start: number;
}
export const SCORE: VariableWish = {name: 'Score', scope: EACH_PLAYER, start: 0}, ROUND: VariableWish = {name: 'Round', scope: GAME, start: 1};

/** A box of this variable, and never the same box of another one. (While its card is closed, the card is lit: walk.ts.) */
export const variableBox = (it: any, box: string): string => `variables.${box}:${it?.id}`;

/** What isn't right yet with a variable; `line`: where its three lines begin. The one worked on is the last without a name of ours. */
export function checkVariable(now: State, wish: VariableWish, others: readonly VariableWish[] = []): Finding[] {
  const all = variables(now.draft), says = VARIABLE_SAYS[wish.name];
  const free = all.filter(v => !others.some(other => variableOf(now.draft, other.name) === v));
  const it = variableOf(now.draft, wish.name) ?? free.at(-1), found: Finding[] = [];
  if (!it) return [0, 1, 2].map(line => ({key: 'none' + line, line, ...says['none'], light: [{at: 'variables.add'}]}));
  if (String(it.name ?? '').trim().toLowerCase() !== wish.name.toLowerCase()) found.push({key: 'name:' + it.name, line: 0, ...says[it.name?.trim() ? 'name' : 'no-name'], light: [{at: variableBox(it, 'name')}]});
  if (Number(it.scope) !== wish.scope) found.push({key: 'whose', line: 1, ...says['whose'], light: pickIn(variableBox(it, 'belongs-to'), wish.scope === GAME ? 'Game' : 'Each player')});
  if (Number(it.type) !== 0 || String(it.initialValue ?? '').trim() !== String(wish.start)) found.push({key: 'start:' + it.initialValue, line: 2, ...says['start'], light: [{at: variableBox(it, 'start')}]});
  if (free.length > 1) found.push({key: 'many', line: 0, ...says['many'], light: [{at: variableBox(free.find(v => v !== it), 'delete')}]});
  return found;
}

export const isVariableRight = (game: any, wish: VariableWish) => {
  const it = variableOf(game, wish.name);
  return !!it && Number(it.type) === 0 && Number(it.scope) === wish.scope && String(it.initialValue ?? '').trim() === String(wish.start);
};

/** Every name looks like the others: "round" becomes "Round". (Whatever uses it follows: that is the app's.) */
export const named = (wish: VariableWish): NonNullable<Task['name']> => ({
  ...NAMING,
  ask: game => {
    const name = String(variableOf(game, wish.name)?.name);
    return (name.slice(1) === wish.name.slice(1) ? NAMING.big : NAMING.other).replaceAll('{letter}', wish.name[0]).replace('{name}', wish.name);
  },
  has: game => variableOf(game, wish.name)?.name === wish.name,
  fields: now => [{type: variableBox(variableOf(now.draft, wish.name), 'name'), text: wish.name}],
});

const EVERYONE = 0, OWNER = 1, SOME = 3;
/** Both players see this variable of everybody. */
export function isSeen(variable: any): boolean {
  const {audiences, playerIds} = variable?.visibility ?? {};
  return !variable?.visibility || list(audiences).includes(EVERYONE) || list(audiences).includes(SOME) && [ME, SAM].every(player => list(playerIds).map(Number).includes(player));
}

/** What isn't right yet with who can see a variable. */
export function checkSeen(now: State, wish: VariableWish): Finding[] {
  const it = variableOf(now.draft, wish.name), who = list(it?.visibility?.audiences);
  if (!it || isSeen(it)) return [];
  const [key, words] = !who.length ? ['nobody', SEEN_SAYS.nobody] as const : who.includes(OWNER) ? ['owner', SEEN_SAYS.owner] as const : ['some', SEEN_SAYS.some] as const;
  return [{key, line: 0, ...words, light: pickIn(variableBox(it, 'seen-by'), 'Everyone')}];
}

// ---- The settings of the steps

export const CELL_FROM = [1, 7], CELL_TO = [2, 8], COUNT = [0];
export const cell = (ids: readonly number[], option: string, wanted: number, missing: Words, empty: Words, wrong: Words): SettingWish => ({
  ids, option, missing, comes: true, cell: wanted, wrong: value => !value ? empty : /^\d+$/.test(value) && Number(value) === wanted ? null : {...empty, say: wrong.say},
});

/** A variable is picked from its list: the file has its number. */
export const isVariable = (id: number, name: string): SettingWish => ({
  ids: [id], option: 'Variable', comes: true, pick: name, missing: SAYS.noVariable(name),
  wrong: (value, game) => value && value === String(variableOf(game, name)?.id) ? null : value ? SAYS.otherVariable(name) : SAYS.whichVariable(name),
});

/** One more: that is what it does when nothing is said, too. */
export const AMOUNT = 9;
const ADD = 7;
const oneMore: SettingWish = {ids: [AMOUNT], option: 'Amount', optional: true, missing: SAYS.amount, wrong: value => ['', '1'].includes(value) ? null : SAYS.amount};

/** The steps in the two Ifs that give a point: where each is, where its Amount stands and one without a name (the settings are counted from 1; 0: none). */
export const pointsAt = (game: any): { place: string, amount: number, value: string, open: number }[] => list(game.rules).flatMap((rule, at) => list(rule.actions).flatMap((inner, i) => list(inner.rule?.actions).flatMap((step, j) => {
  const settings = list(step.parameters), amount = settings.findIndex(p => p.id === AMOUNT);
  return step.id === ADD ? [{place: `/${at}/actions/${i}/rule/actions/${j}`, amount: amount + 1, value: String(settings[amount]?.value ?? '').trim(), open: settings.findIndex(p => !p.id) + 1}] : [];
})));

/** The first point says how much it is. (After that whoever likes leaves it out.) */
export function checkAmount(now: State): Finding[] {
  const steps = pointsAt(now.draft), it = steps[0];
  if (!it || steps.some(step => step.value === '1')) return [];
  if (it.amount) return [{key: 'amount-empty', line: 1, ...SAYS.emptyAmount, light: [{at: `rules.value:${it.place}|${it.amount}`}]}];
  return [{key: 'amount' + it.open, line: 1, ...SAYS.noAmount, light: it.open ? pickIn(`rules.setting:${it.place}|${it.open}`, 'Amount') : [{at: 'rules.option:' + it.place}]}];
}

const point = (player: number): StepWish => ({
  key: 'point', id: ADD, option: 'Add To Variable', missing: SAYS.noPoint, instead: {2: SAYS.noPointYet, 3: SAYS.noPointYet},
  settings: [
    isVariable(12, 'Score'),
    {
      ids: [10], option: 'For players', missing: SAYS.noPlayers[player],
      // (both are picked: the one too many goes)
      pick: value => [String(ME), String(SAM)].every(one => value.includes(one)) === (player === ME) ? 'Player 2' : 'Player 1',
      wrong: value => value === String(player) ? null : !value ? SAYS.everybody[player] : value.includes(String(player)) ? SAYS.both[player] : SAYS.otherPlayer[player],
    },
    oneMore,
  ],
});

/** Cards that beat each other either way, and two that are the same. */
const PAIRS = [[9, 4], [4, 9], [13, 1], [1, 13], [8, 8], [2, 3], [3, 2]].map(([mine, his]) => ({ranks: {[MINE]: mine, [HIS]: his}}));

/** An If of the rule: this cell's card is higher than the other's, then its player gets a point. */
const higher = (key: string, player: number, mine: number, his: number, copies?: string): InnerWish => ({
  key, copies, missing: SAYS.noIf[player],
  when: {
    id: 8, option: 'Condition', missing: SAYS.noCondition, open: SAYS.conditionOpen, other: SAYS.conditionOpen,
    settings: [{
      ids: [13], option: 'Condition', comes: true, missing: SAYS.higher[player]['none'],
      wrong: value => {
        const wins = (it: { ranks: Record<number, number> }) => it.ranks[mine] > it.ranks[his], wrong = wrongIn(value, PAIRS, wins), says = SAYS.higher[player];
        if (!wrong) return null;
        const which = 'why' in wrong ? wrong.why.why : !wrongIn(value, PAIRS, it => it.ranks[mine] < it.ranks[his]) ? 'lower' : !wrongIn(value, PAIRS, it => it.ranks[mine] >= it.ranks[his]) ? 'same' : 'wrong';
        const words = says[which];
        return {...words, say: words.say.replace('{word}', () => 'why' in wrong ? wrong.why.word : ''), more: says['more'].hint};
      },
    }],
  },
  does: [point(player)],
});

/** Every way the two places can be: more than one card never lies there (chapter 3). */
const PLACES = [[0, 0], [1, 0], [0, 1], [1, 1]].map(([mine, his]) => ({cards: {[MINE]: mine, [HIS]: his, [DECK]: 52 - mine - his}}));

const cardBack = (key: string, from: number, says: { missing: Words, noFrom: Words, from: Words }, copies?: string): StepWish => ({
  key, copies, id: 2, option: 'Move Cards', missing: says.missing,
  settings: [cell(CELL_FROM, 'From Position', from, says.noFrom, says.from, says.from), cell(CELL_TO, 'To Position', DECK, SAYS.noTo, SAYS.toDeck, SAYS.toDeck),
    {ids: COUNT, option: 'Card Count', optional: true, missing: SAYS.amount, wrong: () => null}],
});

const BACK = ['back-mine', 'back-his'];

/** Both cards are on the table: the higher one gets the point, then all goes back and the next round begins. */
export const POINTS_RULE: RuleWish = {
  others: game => {
    const shuffles = ruleWith(game, SHUFFLE_RULE, {when: 0, shuffle: 0});
    return list(game.rules).filter(rule => rule === shuffles || doesMove(rule, MY_MOVE, game) || doesMove(rule, HIS_MOVE, game) || isWinRule(rule));
  },
  when: {
    id: 8, option: 'Condition', ...SAYS.when,
    settings: [{
      ids: [13], option: 'Condition', comes: true, missing: SAYS.bothThere['none'],
      wrong: value => {
        const wrong = wrongIn(value, PLACES, it => it.cards[MINE] > 0 && it.cards[HIS] > 0);
        if (!wrong) return null;
        const only = (at: number) => !wrongIn(value, PLACES, it => it.cards[at] > 0);
        const words = SAYS.bothThere['why' in wrong ? wrong.why.why : only(MINE) ? 'mine' : only(HIS) ? 'his' : !wrongIn(value, PLACES, it => it.cards[MINE] > 0 || it.cards[HIS] > 0) ? 'or' : 'wrong'];
        return {...words, say: words.say.replace('{word}', () => 'why' in wrong ? wrong.why.word : ''), more: SAYS.bothThere['more'].hint};
      },
    }],
  },
  does: [
    higher('mine', ME, MINE, HIS), higher('his', SAM, HIS, MINE, 'mine'),
    {key: 'pause', id: 11, option: 'Pause', missing: SAYS.noPause, settings: [{ids: [20], option: 'Seconds', missing: SAYS.noSeconds, wrong: value => value === '2' ? null : value ? SAYS.otherSeconds : SAYS.seconds}]},
    cardBack('back-mine', MINE, SAYS.backMine), cardBack('back-his', HIS, SAYS.backHis, 'back-mine'),
    {key: 'mix', id: 3, option: 'Shuffle Deck', missing: SAYS.noShuffle, settings: [cell([5], 'At Positions', DECK, SAYS.shuffleWhere, SAYS.shuffleDeck, SAYS.shuffleDeck)]},
    {key: 'round', id: ADD, option: 'Add To Variable', missing: SAYS.noRound, settings: [isVariable(12, 'Round'), oneMore]},
  ],
  order: [
    ...BACK.map(then => ({first: 'pause', then, words: SAYS.order.pause, pull: 'first' as const})),
    // (both Ifs look at both cards)
    ...['mine', 'his'].flatMap(first => BACK.map(then => ({first, then, words: SAYS.order.points, pull: 'then' as const}))),
    ...BACK.map(first => ({first, then: 'mix', words: SAYS.order.mix, pull: 'then' as const})),
  ],
};

/** A Score is 3: the game is over, and that player won. */
export const WIN_RULE: RuleWish = {
  others: game => {
    const kept = [ruleWith(game, SHUFFLE_RULE, {when: 0, shuffle: 0}), ruleWith(game, POINTS_RULE, {when: 0, mine: 0})];
    return list(game.rules).filter(rule => kept.includes(rule) || doesMove(rule, MY_MOVE, game) || doesMove(rule, HIS_MOVE, game));
  },
  when: {
    id: 7, option: 'Variable', ...SAYS.win.when,
    settings: [
      {...isVariable(19, 'Score'), missing: SAYS.win.noVariable},
      {ids: [7], option: 'Equal To =', comes: true, missing: SAYS.win.noNumber, wrong: value => value === '3' ? null : value ? SAYS.win.otherNumber : SAYS.win.number},
    ],
  },
  does: [{
    key: 'end', id: 12, option: 'End Game', missing: SAYS.win.noEnd, settings: [],
    more: (step, place) => {
      // "Who won?" asks for it at a place of its own
      const winners = list(step.parameters).find(p => p.id === 45), value = String(winners?.value ?? '').trim();
      if (value === 'changed') return [];
      const says = SAYS.win, players = pickIn('rules.who-won:' + place, 'Players');
      if (!winners) return [{key: 'who', ...says.who, light: players}];
      return [{key: 'winner:' + value, ...(!value ? says.winner : /^-?\d/.test(value) ? says.always : says.otherWinner), light: [
        {at: 'rules.winner-formula:' + place, hold: true, say: says.formula}, {at: 'rules.winner:' + place},
      ]}];
    },
  }],
};

/** Whatever is still wrong with it: it ends the game. */
export function isWinRule(rule: any): boolean {
  return list(rule.triggers).some(t => t.id === 7) && list(rule.actions).some(a => a.id === 12);
}
