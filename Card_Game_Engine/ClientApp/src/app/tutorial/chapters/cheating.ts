import {Chapter, Check, ME, SAM, State, Step} from '../chapter';
import {AGAIN, CHEATING as SAYS, NAMING} from '../sam-says';
import {bothSit, buttonOf, buttons, DECK, HIS, hisCard, list, lookAt, MINE, myCard, playButton, samPlays, SHUFFLES, started} from './high-card';
import {HIS_MOVE} from './joins';
import {MY_MOVE} from './one';
import {doesMove} from './rule-check';
import {checkUsable, isUsableRight, usableOf} from './usable';
import {Asks, checkRule, RuleWish, ruleWith} from './wishes';

/** The deck is shuffled when the game starts. */
export const SHUFFLE_RULE: RuleWish = {
  others: game => list(game.rules).filter(rule => doesMove(rule, MY_MOVE, game) || doesMove(rule, HIS_MOVE, game)),
  when: {id: 0, option: 'Game Start', ...SAYS.mix.when, settings: []},
  does: [{
    key: 'shuffle', id: 3, option: 'Shuffle Deck', missing: SAYS.mix.missing, instead: {2: SAYS.mix.moves},
    settings: [{
      ids: [5], option: 'At Positions', comes: true, missing: SAYS.mix.noPlace, cell: DECK,
      wrong: value => !value ? SAYS.mix.empty : /^\d+$/.test(value) && Number(value) === DECK ? null : SAYS.mix.wrong,
    }],
  }],
};
export const ALL_OF_IT: Asks = {when: 0, shuffle: 1};

/** A round begins: first the chair (his too), then Start. */
export const begins = (id: string, redo: string, say: { go?: string, say: string }, deck?: readonly string[]): Step => ({
  id, on: 'lobby', redo, go: say.go, say: say.say, again: AGAIN.start, deck, samComes: true,
  done: now => started(now) && bothSit(now),
  light: [{at: 'lobby.sit:' + ME, when: now => now.table.seat === null}, {at: 'table.start', when: bothSit}],
  asides: [{when: now => now.table.seat === null, say: SAYS.sit.say}, {when: now => !bothSit(now), say: SAYS.coming}],
});

/** Somebody was faster: this player's button slept already when the step began. */
const wasRight = (player: number): Check => (_, before) => isUsableRight(before.game, player);

/** Chapter 3, No cheating!: the deck is shuffled, and each button works only while its player has no card. */
export const NO_CHEATING: Chapter = {
  key: 'cheating',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.mix}, {from: 'start-mixed', name: SAYS.parts.mine}, {from: 'start-honest', name: SAYS.parts.his}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    {id: 'sit', on: 'lobby', go: SAYS.sit.go, say: SAYS.sit.say, again: AGAIN.sit, first: AGAIN.seat, redo: 'end', samComes: true, done: now => now.table.seat === ME, light: [{at: 'lobby.sit:' + ME}]},
    begins('start', 'mix', SAYS.start),
    {id: 'you', on: 'table', redo: 'mix', say: SAYS.you.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 1000},
    {id: 'sam', on: 'table', redo: 'mix', say: SAYS.sam.say, again: AGAIN.sam, done: hisCard, samPlays, light: lookAt(HIS), rest: 1200},
    {
      id: 'why', on: 'table', say: SAYS.why.say, choices: SAYS.why.choices, mood: 'think', light: lookAt(MINE, HIS),
      asides: [{when: now => !!now.table.top(MINE)?.name.startsWith('Ace ') && !!now.table.top(HIS)?.name.startsWith('2 '), say: SAYS.why.same, mood: 'wow'}],
    },
    {
      id: 'mix', on: 'rules', go: SAYS.mix.go, way: SAYS.mix.way, talk: SAYS.mix.talk, say: SAYS.mix.say, gives: ['piece:shuffleDeck.atPositions'],
      task: {
        lines: SAYS.mix.lines, good: SAYS.mix.good, check: now => checkRule(now, SHUFFLE_RULE, ALL_OF_IT),
        name: {
          ...NAMING, ask: SAYS.mix.name,
          has: game => !!ruleWith(game, SHUFFLE_RULE, ALL_OF_IT)?.description?.trim(),
          fields: now => [{type: `rules.name:/${list(now.draft.rules).indexOf(ruleWith(now.draft, SHUFFLE_RULE, ALL_OF_IT))}`, text: SHUFFLES}],
        },
      },
      keeps: now => !!ruleWith(now.game, SHUFFLE_RULE, ALL_OF_IT),
      rest: 1000,
    },

    begins('start-mixed', 'formula', SAYS.startMixed, ['5♣ J♦']),
    {id: 'you-mixed', on: 'table', redo: 'formula', say: SAYS.youMixed.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 900},
    {id: 'twice', on: 'table', redo: 'formula', say: SAYS.twice.say, again: SAYS.twice.again, mood: 'laugh', done: now => now.table.cards(MINE) > 1, light: [{at: playButton}], rest: 900, mended: {when: wasRight(ME), say: SAYS.twice.faster}},
    {id: 'hey', on: 'table', say: SAYS.hey.say, next: SAYS.hey.next, mood: 'wow', light: lookAt(MINE), mended: {when: now => now.table.cards(MINE) < 2}},

    {id: 'formula', on: 'buttons', go: SAYS.formula.go, way: SAYS.formula.way, talk: SAYS.formula.talk, say: SAYS.formula.say, choices: SAYS.formula.choices, mood: 'think', mended: {when: wasRight(ME)}},
    {
      id: 'usable', on: 'buttons', gives: ['buttons.when', 'buttons.usable', 'word:cards'], works: usableOf(ME), tells: SAYS.usable.tells, say: SAYS.usable.say, apply: SAYS.usable.apply,
      task: {lines: SAYS.usable.lines, good: SAYS.usable.good, check: now => checkUsable(now, ME)},
      keeps: now => isUsableRight(now.game, ME), mended: {when: wasRight(ME)},
      handsOff: {thing: now => 'button:' + buttons(now.draft).indexOf(buttonOf(now.draft, SAM)), say: SAYS.usable.handsOff},
    },

    begins('start-honest', 'usable-his', SAYS.startHonest, ['6♠ 4♦ K♣']),
    {id: 'you-honest', on: 'table', redo: 'usable-his', say: SAYS.youHonest.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 700},
    {id: 'sleeps', on: 'table', say: SAYS.sleeps.say, next: SAYS.sleeps.next, light: [{at: playButton, look: true}], works: now => [playButton(now)]},
    {
      id: 'sam-twice', on: 'table', redo: 'usable-his', say: SAYS.samTwice.say, again: AGAIN.sam, mood: 'laugh', light: lookAt(HIS), rest: 1000,
      done: now => now.table.cards(HIS) > 1, samPlays: now => now.table.cards(HIS) > 1 ? null : buttonOf(now.game, SAM)?.id ?? null,
      asides: [{when: hisCard, say: SAYS.samTwice.hm, mood: 'think'}],
      mended: {when: (now, before) => hisCard(now) && wasRight(SAM)(now, before), say: SAYS.samTwice.faster},
    },
    {id: 'hihi', on: 'table', caught: true, say: SAYS.hihi.say, next: SAYS.hihi.next, mood: 'laugh', light: lookAt(HIS), mended: {when: now => now.table.cards(HIS) < 2}},
    {
      id: 'usable-his', on: 'buttons', go: SAYS.usableHis.go, way: SAYS.usableHis.way, say: SAYS.usableHis.say, apply: SAYS.usableHis.apply, works: usableOf(SAM),
      task: {lines: SAYS.usableHis.lines, good: SAYS.usableHis.good, check: now => checkUsable(now, SAM)},
      keeps: (now: State) => isUsableRight(now.game, SAM), mended: {when: wasRight(SAM)},
    },

    begins('start-fair', 'end', SAYS.startFair, ['10♠ 8♦']),
    {id: 'you-fair', on: 'table', redo: 'end', say: SAYS.youFair.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 700},
    {id: 'sam-fair', on: 'table', redo: 'end', say: SAYS.samFair.say, again: AGAIN.sam, done: hisCard, samPlays, light: lookAt(HIS), rest: 1200},
    {id: 'fair', on: 'table', say: SAYS.fair.say, next: SAYS.fair.next, mood: 'laugh', light: lookAt(MINE, HIS)},
  ],
};
