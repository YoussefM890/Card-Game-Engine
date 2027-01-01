import {Chapter, Check, ME, SAM, State} from '../chapter';
import {AGAIN, NAMING, WON as SAYS} from '../sam-says';
import {begins} from './cheating';
import {HIS, hisCard, list, lookAt, MINE, myCard, playButton, samPlays} from './high-card';
import {checkAmount, checkSeen, checkVariable, isSeen, isVariableRight, named, pointsAt, POINTS_RULE, SCORE, variableBox, variableOf, variables} from './points';
import {Asks, checkRule, ruleWith} from './wishes';

/** The rule grows piece by piece: each step asks for one more, and what was built before has to stay. */
const WHEN: Asks = {when: 0}, IF_MINE: Asks = {mine: 0, 'mine.point': 1}, IF_HIS: Asks = {his: 0, 'his.point': 1};
export const BUILT_IN_4: Asks = {...WHEN, ...IF_MINE, ...IF_HIS};
const has = (asks: Asks) => (now: State) => !!ruleWith(now.game, POINTS_RULE, asks);
export const pointsRule = (asks: Asks) => (game: any) => ruleWith(game, POINTS_RULE, asks);
const NAME = 'Who gets the point?';
/** The rule in the game, and the notes of its two inner rules. */
const NOTES: Readonly<Record<string, string>> = {mine: 'My card is higher', his: 'Sam’s card is higher'};
const theRule = (game: any) => ruleWith(game, POINTS_RULE, BUILT_IN_4);
/** What has no name yet: the rule, and each of its Ifs. */
function unnamed(game: any): { type: string, text: string }[] {
  const at = list(game.rules).indexOf(theRule(game)), ifs = list(game.rules[at]?.actions).map((step, i) => ({step, i})).filter(({step}) => step.rule);
  const isMine = ({step}: { step: any }) => !!ruleWith({...game, rules: [...list(game.rules).slice(0, at), {...game.rules[at], actions: [step]}]}, POINTS_RULE, IF_MINE);
  return [
    ...game.rules[at]?.description?.trim() ? [] : [{type: 'rules.name:/' + at, text: NAME}],
    ...ifs.filter(({step}) => !step.rule.description?.trim()).map(it => ({type: `rules.name:/${at}/actions/${it.i}/rule`, text: NOTES[isMine(it) ? 'mine' : 'his']})),
  ];
}
/** Where the first inner rule of the rule is, for the line about its copy button. */
const firstIf = (now: State) => {
  const at = list(now.draft.rules).indexOf(ruleWith(now.draft, POINTS_RULE, IF_MINE)), rule = list(now.draft.rules)[at];
  return `/${at}/actions/${list(rule?.actions).findIndex(step => step.rule)}/rule`;
};
const score = (now: State, player: number) => now.table.value('Score', player);
const RANKS = ['Ace', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'Jack', 'Queen', 'King'];
/** How much higher the player's card is than Sam's. (The points are hidden, but the cards aren't.) */
const higher = (now: State) => {
  const [mine, his] = [MINE, HIS].map(cell => RANKS.indexOf(now.table.top(cell)?.name.replace(/ of .*/, '') ?? ''));
  return mine - his;
};
const seen = (now: State) => isSeen(variableOf(now.game, SCORE.name));
/** Nobody hid them, or the player has them back already. */
const wasSeen: Check = (_, before) => seen(before);
/** The Amounts that stand in the rule, Sam's first. */
const amounts = (now: State) => pointsAt(now.draft).filter(step => step.amount).reverse();

/** Chapter 4, Who won?: the first variable, and a rule that looks at both cards and gives the point. */
export const WHO_WON: Chapter = {
  key: 'won',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.score}, {from: 'when', name: SAYS.parts.rule}, {from: 'start', name: SAYS.parts.round}, {from: 'see', name: SAYS.parts.seen}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    {
      id: 'features', on: 'features', go: SAYS.features.go, gives: ['menu:features', 'features.feature:variables'], tells: SAYS.features.tells, say: SAYS.features.say,
      done: now => list(now.game.modules).includes('variables') || variables(now.game).length > 0,
      light: [{at: 'features.switch:variables'}], rest: 500,
    },
    {
      id: 'add-score', on: 'variables', go: SAYS.addScore.go, talk: SAYS.addScore.talk, gives: ['menu:variables', 'variables.add', 'variables.row'], say: SAYS.addScore.say, again: SAYS.addScore.again,
      done: now => variables(now.game).length > 0, unapplied: true, redo: 'score', light: [{at: 'variables.add'}],
    },
    {
      id: 'score', on: 'variables', gives: ['variables.name', 'variables.belongs-to', 'variables.start', 'variables.delete'], tells: SAYS.score.tells, say: SAYS.score.say, apply: SAYS.score.apply,
      task: {lines: SAYS.score.lines, good: SAYS.score.good, check: now => checkVariable(now, SCORE), name: named(SCORE)},
      keeps: now => isVariableRight(now.game, SCORE),
    },

    {
      id: 'when', on: 'rules', go: SAYS.when.go, talk: SAYS.when.talk, gives: ['piece:condition', 'piece:condition.condition', 'word:and'], say: SAYS.when.say,
      // (while the player builds the rule, Sam hides the points: he finds out at the table)
      trick: {when: seen, does: game => { variableOf(game, SCORE.name).visibility = {audiences: [], playerIds: [], teamIds: []}; }},
      task: {lines: SAYS.when.lines, good: SAYS.when.good, check: now => checkRule(now, POINTS_RULE, WHEN)},
      keeps: has(WHEN),
    },
    {
      id: 'mine', on: 'rules', talk: SAYS.mine.talk, gives: ['rules.add-if', 'piece:addToVariable', 'piece:addToVariable.variable', 'word:cell', 'word:top', 'word:rank'],
      say: SAYS.mine.say,
      later: [{
        gives: ['rules.option', 'rules.remove-option', 'piece:addToVariable.players', 'piece:addToVariable.value'], when: now => pointsAt(now.draft).length > 0, say: SAYS.mine.extra,
      }],
      task: {
        goesOn: pointsRule(WHEN), lines: SAYS.mine.lines, good: SAYS.mine.good,
        check: now => {
          const amount = checkAmount(now);
          // (an option that is still open can be the Amount)
          return [...checkRule(now, POINTS_RULE, {...IF_MINE, when: 0}).filter(found => !amount.length || found.key !== 'mine.point-option'), ...amount];
        },
      },
      keeps: has(IF_MINE),
    },
    {
      id: 'his', on: 'rules', gives: ['rules.copy-inner'], tells: [{at: now => 'rules.copy-inner:' + firstIf(now), say: SAYS.his.copy}], say: SAYS.his.say,
      task: {
        goesOn: pointsRule({...WHEN, ...IF_MINE}), lines: SAYS.his.lines, good: SAYS.his.good, check: now => checkRule(now, POINTS_RULE, {...IF_HIS, when: 0}),
        name: {
          ...NAMING, ask: SAYS.his.name,
          has: game => !!theRule(game) && !unnamed(game).length,
          fields: now => unnamed(now.draft),
        },
      },
      keeps: has(BUILT_IN_4),
    },
    {
      id: 'amount', on: 'rules', say: SAYS.amount.say, next: SAYS.amount.next, mood: 'laugh',
      light: [{at: now => amounts(now).slice(0, 1).flatMap(it => [`rules.setting:${it.place}|${it.amount}`, `rules.remove-option:${it.place}|${it.amount}`]), look: true}],
      works: now => amounts(now).map(it => `rules.remove-option:${it.place}|${it.amount}`), mended: {when: now => !amounts(now).length},
    },

    begins('start', 'see', SAYS.start, ['4♣ 9♦']),
    {id: 'you', on: 'table', redo: 'see', say: SAYS.you.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 700},
    {id: 'sam', on: 'table', redo: 'see', say: SAYS.sam.say, again: AGAIN.sam, done: hisCard, samPlays, light: lookAt(HIS), rest: 1500},
    {
      id: 'hidden', on: 'table', caught: true, say: SAYS.hidden.his, next: SAYS.hidden.next, mood: 'laugh', light: [{at: 'table.players', look: true}], mended: {when: wasSeen},
      asides: [{when: now => higher(now) > 0, say: SAYS.hidden.mine, mood: 'laugh'}, {when: now => higher(now) === 0, say: SAYS.hidden.same, mood: 'laugh'}],
    },
    {
      id: 'see', on: 'variables', go: SAYS.see.go, way: SAYS.see.way, gives: ['variables.seen-by'], tells: SAYS.see.tells.map(it => ({...it, at: (now: State) => variableBox(variableOf(now.draft, SCORE.name), 'seen-by')})), say: SAYS.see.say, apply: SAYS.see.apply,
      works: ['variables.seen-by', 'list.option'], mended: {when: wasSeen},
      task: {lines: SAYS.see.lines, good: SAYS.see.good, check: now => checkSeen(now, SCORE)},
      keeps: seen,
    },

    begins('start-seen', 'end', SAYS.startSeen, ['Q♠ 7♥']),
    {id: 'you-seen', on: 'table', redo: 'end', say: SAYS.youSeen.say, again: AGAIN.you, done: myCard, light: [{at: playButton}], rest: 700},
    {id: 'sam-seen', on: 'table', redo: 'end', say: SAYS.samSeen.say, again: AGAIN.sam, done: hisCard, samPlays, light: lookAt(HIS), rest: 1500},
    {
      id: 'point', on: 'table', say: SAYS.point.same, next: SAYS.point.next, mood: 'laugh', light: [{at: 'table.players', look: true}],
      asides: [{when: now => score(now, SAM) > 0, say: SAYS.point.his, mood: 'laugh'}, {when: now => score(now, ME) > 0, say: SAYS.point.mine, mood: 'wow'}],
    },
    {id: 'stuck', on: 'table', say: SAYS.stuck.say, next: SAYS.stuck.next, mood: 'think', light: lookAt(MINE, HIS)},
  ],
};
