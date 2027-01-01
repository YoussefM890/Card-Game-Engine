import {Chapter, ME, SAM, State, Step} from '../chapter';
import {AGAIN, DEALS as SAYS, NAMING} from '../sam-says';
import {ALL_OF_IT, begins, SHUFFLE_RULE} from './cheating';
import {END_RULE, START_RULE, STOP_RULE, WHOLE} from './clock';
import {builtDown, DOWN_RULE} from './face-down';
import {scoreOf} from './first-to-three';
import {Case, offIn} from './formula';
import {FULL, HAND, HANDS, HIS_HAND} from './hand';
import {buttons, DECK, HIS, hisCard, list, lookAt, myCard, SHUFFLES} from './high-card';
import {CHOOSING, choosing, handMatch, inThree, wentOn} from './luck';
import {cell, CELL_FROM, CELL_TO, COUNT, WIN_RULE} from './points';
import {Asks, checkRule, RuleWish, ruleWith, SettingWish, StepWish, Words} from './wishes';
import {rewrites} from './yours';

/** v0.63: in "Three cards" the game deals by itself: three cards for each when it starts, and after a round what is missing. */

const other = (hand: number) => hand === HAND ? HIS_HAND : HAND;
/** Both hands, with some of the cards already in them. */
const hands = (mine: readonly number[], his: readonly number[]): readonly Case[] => mine.flatMap(a => his.map(b => ({cards: {[HAND]: a, [HIS_HAND]: b, [DECK]: 52 - a - b}})));
const ANY = [0, 1, 2, 3], held = ({cards}: Case, hand: number) => cards![hand];

/** How many cards this hand gets when the game starts: it is empty then. (The other one may be full already.) */
const atStart = (hand: number): SettingWish => {
  const says = SAYS.deal.count, table = hand === HAND ? hands([0], [0, FULL]) : hands([0, FULL], [0]);
  return {ids: COUNT, option: 'Card Count', missing: says.none, wrong: value => !offIn(value, table, () => FULL) ? null : value ? says.wrong : says.empty};
};
/** After a round: as many as are missing, however it is written. */
const whatIsMissing = (hand: number): SettingWish => {
  const says = SAYS.refill.count, table = hands(ANY, ANY), more = SAYS.refill.more[hand === HAND ? ME : SAM];
  return {
    ids: COUNT, option: 'Card Count', missing: {...says['none'], more},
    wrong: value => {
      const is = (wanted: (it: Case) => number) => !offIn(value, table, wanted), wrong = offIn(value, table, it => FULL - held(it, hand));
      if (!wrong) return null;
      const key = 'why' in wrong ? wrong.why.why : is(() => 1) ? 'one' : is(() => FULL) ? 'three' : is(it => FULL - held(it, other(hand))) ? 'other' : is(it => held(it, hand)) ? 'have' : is(it => held(it, hand) - FULL) ? 'backwards' : 'wrong';
      return {...says[key], say: says[key].say.replace('{word}', () => 'why' in wrong ? wrong.why.word : ''), more};
    },
  };
};

const key = (player: number) => 'deal' + player;
/** Cards fly from the deck into this hand. */
const deals = (missing: Readonly<Record<number, Words>>, count: (hand: number) => SettingWish): readonly StepWish[] => HANDS.map(({player, cell: hand}) => ({
  key: key(player), id: 2, option: 'Move Cards', missing: missing[player], copies: player === ME ? undefined : key(ME),
  settings: [
    cell(CELL_FROM, 'From Position', DECK, SAYS.cards.noFrom, SAYS.cards.from, SAYS.cards.from), cell(CELL_TO, 'To Position', hand, SAYS.cards.noTo, SAYS.cards.to[player], SAYS.cards.to[player]), count(hand),
  ],
}));
const after = (first: string, words: Words, pull: 'first' | 'then'): NonNullable<RuleWish['order']> => HANDS.map(({player}) => ({first, then: key(player), words, pull}));

const shuffles = (game: any) => ruleWith(game, SHUFFLE_RULE, ALL_OF_IT);
/** The rules of the two buttons that draw: nothing else waits for a button here. */
export const drawRules = (game: any): any[] => list(game.rules).filter(rule => list(rule.triggers).some(t => Number(t.id) < 0));
const others = (mine: (game: any) => any) => (game: any): any[] => {
  const kept = [...[shuffles, builtDown].filter(it => it !== mine).map(it => it(game)), ruleWith(game, WIN_RULE, {when: 0, end: 0}), ...[START_RULE, END_RULE, STOP_RULE].map(wish => ruleWith(game, wish, WHOLE)), ...drawRules(game)];
  return list(game.rules).filter(rule => kept.includes(rule));
};

/** The game starts: the deck is shuffled, and then everybody gets a full hand. */
export const DEAL_RULE: RuleWish = {
  ...SHUFFLE_RULE, others: others(shuffles), does: [...SHUFFLE_RULE.does, ...deals(SAYS.deal.missing, atStart)], order: after('shuffle', SAYS.deal.order, 'first'),
};
/** The round is over, the cards are back in the deck and mixed: everybody gets what is missing. */
export const REFILL_RULE: RuleWish = {
  ...DOWN_RULE, others: others(builtDown), does: [...DOWN_RULE.does, ...deals(SAYS.refill.missing, whatIsMissing)], order: [...DOWN_RULE.order!, ...after('mix', SAYS.refill.order, 'then')],
};
const BOTH: Asks = {[key(ME)]: 0, [key(SAM)]: 1};
export const dealt = (game: any): any => ruleWith(game, DEAL_RULE, {...ALL_OF_IT, ...BOTH});
export const refilled = (game: any): any => ruleWith(game, REFILL_RULE, {when: 0, mix: 0, ...BOTH});
const ruleName = (game: any) => String(shuffles(game)?.description ?? '').trim();

const chosen = (now: State) => myCard(now) || wentOn(now, now), hisPlayed = (now: State) => hisCard(now) || wentOn(now, now);

/** Chapter 13, Sam's finger hurts: nobody presses a button to draw any more, the game gives out the cards. */
export const DEALS: Chapter = {
  key: 'deals',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.start}, {from: 'start', name: SAYS.parts.missing}, {from: 'rules-go', name: SAYS.parts.buttons}, {from: 'start-real', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    {id: 'who', on: 'any', say: SAYS.who.say, choices: SAYS.who.choices, mood: 'sad'},
    {
      id: 'deal', on: 'rules', ...inThree, go: SAYS.deal.go, way: SAYS.deal.go, elsewhere: SAYS.deal.elsewhere, talk: SAYS.deal.talk, gives: ['piece:moveCard.cardCount'], say: SAYS.deal.say,
      task: {
        goesOn: shuffles, lines: SAYS.deal.lines, good: SAYS.deal.good, check: now => checkRule(now, DEAL_RULE, {when: 0, shuffle: 0, ...BOTH}),
        name: {
          ...NAMING, ask: SAYS.deal.name, has: game => !['', SHUFFLES].includes(ruleName(game)),
          fields: now => [{type: `rules.name:/${list(now.draft.rules).indexOf(shuffles(now.draft))}`, text: SAYS.deal.note}],
        },
      },
      keeps: now => !!dealt(now.game),
    },

    {...begins('start', 'missing', SAYS.start, ['9♦ 5♣ K♥ 7♠ 3♥ 10♣']), ...inThree, elsewhere: SAYS.start.elsewhere},
    {id: 'look', on: 'table', ...inThree, say: SAYS.look.say, next: SAYS.look.next, mood: 'wow', light: lookAt(HAND, HIS_HAND)},
    {
      id: 'choose', on: 'table', ...inThree, redo: 'missing', say: SAYS.choose.say, again: SAYS.choose.again, done: chosen, works: CHOOSING, rest: 700, light: choosing(SAYS.choose.put),
    },
    {
      id: 'sam-chooses', on: 'table', ...inThree, redo: 'missing', say: SAYS.samChooses, again: AGAIN.sam, mood: 'laugh', done: hisPlayed, light: lookAt(HIS_HAND), rest: 2200,
      samMoves: now => hisCard(now) ? null : {from: HIS_HAND, to: HIS},
    },
    {
      id: 'missing', on: 'table', ...inThree, say: SAYS.missing.same, choices: SAYS.missing.choices, mood: 'sad', light: lookAt(HAND, HIS_HAND), mended: {when: now => !!refilled(now.game)},
      asides: [{when: now => scoreOf(now, ME) > 0, say: SAYS.missing.mine, mood: 'sad'}, {when: now => scoreOf(now, SAM) > 0, say: SAYS.missing.his, mood: 'sad'}],
    },
    {
      id: 'refill', on: 'rules', ...inThree, go: SAYS.refill.go, way: SAYS.refill.go, talk: SAYS.refill.talk, say: SAYS.refill.say,
      task: {goesOn: builtDown, lines: SAYS.refill.lines, good: SAYS.refill.good, check: now => checkRule(now, REFILL_RULE, {when: 0, mix: 0, ...BOTH})},
      keeps: now => !!refilled(now.game),
    },

    {
      id: 'rules-go', on: 'rules', ...inThree, say: SAYS.rulesGo.say, apply: SAYS.rulesGo.apply, done: now => !drawRules(now.game).length,
      light: [{at: ({draft}) => 'rules.delete:' + list(draft.rules).indexOf(drawRules(draft)[0])}],
      asides: [{when: now => drawRules(now.draft).length === 1, say: SAYS.rulesGo.one}],
    },
    {
      id: 'buttons-go', on: 'buttons', ...inThree, go: SAYS.buttonsGo.go, way: SAYS.buttonsGo.go, say: SAYS.buttonsGo.say, apply: SAYS.buttonsGo.apply, done: now => !buttons(now.game).length,
      light: [{at: 'buttons.delete:0'}], asides: [{when: now => buttons(now.draft).length === 1, say: SAYS.buttonsGo.one}],
    },
    {id: 'words', on: 'about', ...inThree, go: SAYS.words.go, way: SAYS.words.go, ...rewrites(SAYS.words, ...SAYS.lines)},

    {...begins('start-real', 'end', SAYS.startReal), ...inThree},
    {id: 'real', ...handMatch(SAYS.real)},
  ],
};
