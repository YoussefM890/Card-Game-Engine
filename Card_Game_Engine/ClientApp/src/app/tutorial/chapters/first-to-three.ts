import {Chapter, ME, SAM, State, Step} from '../chapter';
import {NAMING, THREE as SAYS} from '../sam-says';
import {begins} from './cheating';
import {list, playButton, samPlays} from './high-card';
import {checkSeen, checkVariable, isSeen, isVariableRight, named, POINTS_RULE, ROUND, SCORE, variableOf, WIN_RULE} from './points';
import {Asks, checkRule, ruleWith} from './wishes';
import {BUILT_IN_4, pointsRule} from './won';

const CARDS_BACK: Asks = {pause: 0, 'back-mine': 1, 'back-his': 2}, NEXT_ROUND: Asks = {mix: 0, round: 1}, WIN: Asks = {when: 0, end: 1};
const NAME = 'First to 3 wins';
/** Sam says how a round went when his card has landed. */
const LANDED = 1300;

/** Everybody sees the round. (Whoever hid it may keep it a secret: then the panel Variables has nothing to show, and Sam speaks of no round.) */
const isOpen = (now: State) => isSeen(variableOf(now.game, ROUND.name));
const PANELS = (now: State) => ['table.widget:players', ...isOpen(now) ? ['table.widget:variables'] : []];
/** All that is for putting them as he likes: what he takes off the table he can bring back. */
export const PLACING = ['table.widget', 'table.panels', 'table.show:Players', 'table.show:Variables', 'table.arrange', 'table.arranging'];

const round = (now: State) => now.table.value('Round'), score = (now: State, player: number) => now.table.value('Score', player);
const more = (player: number) => (now: State, before: State) => score(now, player) > score(before, player);
export const wins = (player: number) => (now: State) => now.table.ended && now.table.won.includes(player);

export const roundOf = round, scoreOf = score;

/** Round after round: the player plays, Sam plays, and says who got the point. */
export const match = (says: { point: readonly string[], his: readonly string[], same: readonly string[] }): Pick<Step, 'samPlays' | 'remarks'> => ({
  samPlays: now => now.table.ended || now.table.cards(7) === 0 ? null : samPlays(now),
  remarks: [
    {when: more(SAM), say: says.his, mood: 'laugh', after: LANDED},
    {when: more(ME), say: says.point, mood: 'wow', after: LANDED},
    {when: (now, before) => round(now) > round(before) && !more(ME)(now, before) && !more(SAM)(now, before), say: says.same, mood: 'wow', after: LANDED},
  ],
});

/** Chapter 5, First to three: the cards go back by themselves, the rounds are counted, and somebody wins. */
export const FIRST_TO_THREE: Chapter = {
  key: 'three',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.round}, {from: 'back', name: SAYS.parts.back}, {from: 'win', name: SAYS.parts.win}, {from: 'start', name: SAYS.parts.match}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    {
      id: 'round', on: 'variables', go: SAYS.round.go, say: SAYS.round.say, apply: SAYS.round.apply,
      task: {lines: SAYS.round.lines, good: SAYS.round.good, check: now => checkVariable(now, ROUND, [SCORE]), name: named(ROUND)},
      keeps: now => isVariableRight(now.game, ROUND),
    },
    {
      id: 'back', on: 'rules', go: SAYS.back.go, talk: SAYS.back.talk, gives: ['piece:pause', 'piece:pause.seconds', 'rules.copy-step'], say: SAYS.back.say,
      task: {goesOn: pointsRule(BUILT_IN_4), lines: SAYS.back.lines, good: SAYS.back.good, check: now => checkRule(now, POINTS_RULE, CARDS_BACK)},
      keeps: now => !!ruleWith(now.game, POINTS_RULE, CARDS_BACK),
    },
    {
      id: 'next', on: 'rules', say: SAYS.next.say,
      task: {goesOn: pointsRule({...BUILT_IN_4, ...CARDS_BACK}), lines: SAYS.next.lines, good: SAYS.next.good, check: now => checkRule(now, POINTS_RULE, NEXT_ROUND)},
      keeps: now => !!ruleWith(now.game, POINTS_RULE, NEXT_ROUND),
    },
    {
      id: 'win', on: 'rules', talk: SAYS.win.talk, say: SAYS.win.say,
      gives: ['piece:variable', 'piece:variable.variable', 'piece:variable.equalTo', 'piece:endGame', 'piece:endGame.winners', 'rules.who-won', 'rules.formula', 'word:changed'],
      task: {
        lines: SAYS.win.lines, good: SAYS.win.good, check: now => checkRule(now, WIN_RULE, WIN),
        name: {
          ...NAMING, ask: SAYS.win.name,
          has: game => !!ruleWith(game, WIN_RULE, WIN)?.description?.trim(),
          fields: now => [{type: `rules.name:/${list(now.draft.rules).indexOf(ruleWith(now.draft, WIN_RULE, WIN))}`, text: NAME}],
        },
      },
      keeps: now => !!ruleWith(now.game, WIN_RULE, WIN),
    },

    // (a point for the player, one for Sam, and then both the same: nobody told the rule what to do)
    begins('start', 'end', SAYS.start, ['9♦ 4♣', '7♠ J♥', '8♠ 8♥', 'Q♥ 7♣', '10♦ 6♠']),
    {id: 'hidden', on: 'table', say: SAYS.hidden.say, choices: SAYS.hidden.choices, mood: 'wow', mended: {when: isOpen}},
    {
      id: 'show-round', on: 'variables', go: SAYS.showRound.go, way: SAYS.showRound.way, say: SAYS.showRound.say, apply: SAYS.showRound.apply,
      works: ['variables.seen-by', 'list.option'], mended: {when: (_, before) => isOpen(before)},
      task: {lines: SAYS.showRound.lines, good: SAYS.showRound.good, check: now => checkSeen(now, ROUND)},
    },
    {
      id: 'panels', on: 'table', gives: ['table.panels', 'table.show:Players', 'table.show:Variables', 'table.widget'], say: SAYS.panels.say,
      done: now => now.table.shown('Players') && (now.table.shown('Variables') || !isOpen(now)),
      light: [
        {at: 'table.show:Players', there: true, when: now => !now.table.shown('Players') && isOpen(now), say: SAYS.panels.tick}, {at: 'table.show:Variables', there: true, when: isOpen, say: SAYS.panels.tick},
        {at: 'table.show:Players', there: true, say: SAYS.panels.onlyPlayers}, {at: 'table.panels'},
      ],
      asides: [{when: now => !isOpen(now), say: SAYS.panels.secret, mood: 'laugh'}],
    },
    {
      id: 'arrange', on: 'table', gives: ['table.arrange'], tells: SAYS.arrange.tells.map(tell => ({...tell, or: {when: now => !isOpen(now), say: SAYS.arrange.points}})), say: SAYS.arrange.say, done: now => now.table.arranging, arranges: true, works: ['table.widget'],
      light: [{at: 'table.arrange', there: true}, {at: 'table.panels'}], rest: 300,
    },
    {
      // (however he puts them, it is right; and so is the app's own Done)
      id: 'tidy', on: 'table', tells: SAYS.tidy.tells, say: SAYS.tidy.say, next: SAYS.tidy.next, arranges: true, works: PLACING, light: [{at: PANELS, look: true}],
      mended: {when: now => !now.table.arranging},
    },
    {id: 'there', on: 'table', tells: SAYS.there.tells, say: SAYS.there.say, next: SAYS.there.next, mood: 'laugh', light: [{at: PANELS, look: true}], works: PLACING},
    {id: 'match', on: 'table', say: SAYS.match.say, done: now => now.table.ended, light: [{at: playButton}], works: PLACING, ...match(SAYS.match), rest: 1800},
    {
      id: 'let-you', on: 'table', say: SAYS.letYou.other, mood: 'laugh', deck: [], done: now => !now.table.ended, light: [{at: 'table.again'}, {at: 'table.result'}],
      asides: [{when: wins(ME), say: SAYS.letYou.say, mood: 'laugh'}],
    },
    {
      id: 'real', on: 'table', say: SAYS.real.say, next: SAYS.real.next, light: [{at: 'table.again', there: true}, {at: playButton}], works: [...PLACING, 'table.result'], ...match(SAYS.real),
      asides: [{when: wins(ME), say: SAYS.real.won, mood: 'wow'}, {when: wins(SAM), say: SAYS.real.lost, mood: 'laugh'}],
    },
  ],
};
