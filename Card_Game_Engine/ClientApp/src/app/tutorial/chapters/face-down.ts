import {ME, SAM, State, Step} from '../chapter';
import {TWICE as SAYS} from '../sam-says';
import {begins} from './cheating';
import {bothColours, checkOwn, HANDS, ruleOf, takenOut} from './hand';
import {HIS, MINE} from './high-card';
import {asBuilt, BEFORE, inThree} from './luck';
import {POINTS_RULE} from './points';
import {checkRule, RuleWish, ruleWith, StepWish} from './wishes';
import {rewrites} from './yours';

/** v0.63: in "Three cards" both play face down: each place is seen by its owner only, and the rule turns both cards over once they lie there. */

const PLACES = [{player: ME, cell: MINE}, {player: SAM, cell: HIS}];
const checkPlaces = (now: State) => checkOwn(now, PLACES, SAYS.down);

export const TURN = 14;
const AT = 5, WHO = [4, 11, 17], ALL = '2'; // (who sees them is one box: a choice, or players, or teams)
const cellsIn = (value: string) => value.split(',').map(it => it.trim());
const turns: StepWish = {
  key: 'turn', id: TURN, option: 'Change Visibility', missing: SAYS.turn.missing,
  settings: [
    {
      ids: [AT], option: 'At Positions', comes: true, missing: SAYS.turn.noCells, cell: [MINE, HIS],
      wrong: value => {
        const cells = cellsIn(value), [mine, his] = [MINE, HIS].map(cell => cells.includes('' + cell)), says = SAYS.turn;
        return !value ? says.empty : cells.some(cell => ![MINE, HIS].map(String).includes(cell)) ? says.others : mine && his ? null : says.only[mine ? ME : SAM];
      },
    },
    {
      ids: WHO, option: 'Visible to', optional: true, missing: SAYS.turn.hidden, pick: 'All Players',
      wrong: value => ['', ALL].includes(value) || [ME, SAM].every(player => cellsIn(value).includes('' + player)) ? null : SAYS.turn.hidden,
    },
  ],
};
const [IF_MINE, IF_HIS, ...REST] = POINTS_RULE.does;
/** The rule of the points, with the two cards that turn over: any time before they lie there for a moment. (The rules that draw a card are there, too.) */
export const DOWN_RULE: RuleWish = {
  ...POINTS_RULE, others: game => [...POINTS_RULE.others(game), ...HANDS.map(({player}) => game.rules?.[ruleOf(game, player)])],
  does: [IF_MINE, IF_HIS, turns, ...REST], order: [...POINTS_RULE.order!, {first: 'turn', then: 'pause', words: SAYS.turn.order, pull: 'first'}],
};
/** The whole rule as chapter 8 left it. */
export const builtDown = (game: any) => ruleWith(game, DOWN_RULE, {...BEFORE, turn: 0});

/** What chapter 8 builds of it. */
export const FACE_DOWN: readonly Step[] = [
  {id: 'unfair', on: 'any', ...inThree, say: SAYS.unfair.say, choices: SAYS.unfair.choices, mood: 'laugh'},
  {
    id: 'down', on: 'board', ...inThree, go: SAYS.down.go, way: SAYS.down.way, talk: SAYS.down.talk, say: SAYS.down.say,
    task: {cells: PLACES.map(it => it.cell), lines: SAYS.down.lines, good: SAYS.down.good, check: checkPlaces, notes: [...bothColours(PLACES), ...takenOut(PLACES)]},
    keeps: now => !checkPlaces({...now, draft: now.game}).length,
  },
  {
    id: 'turn', on: 'rules', ...inThree, go: SAYS.turn.go, way: SAYS.turn.go, gives: ['piece:changeVisibility', 'piece:changeVisibility.atPositions', 'piece:changeVisibility.visibleTo'], say: SAYS.turn.say,
    task: {goesOn: asBuilt, lines: SAYS.turn.lines, good: SAYS.turn.good, check: now => checkRule(now, DOWN_RULE, {when: 0, pause: 1, turn: 0})},
    keeps: now => !!builtDown(now.game),
  },
  {id: 'words-down', on: 'about', ...inThree, go: SAYS.wordsDown.go, way: SAYS.wordsDown.go, ...rewrites(SAYS.wordsDown, ...SAYS.downLines)},
  {...begins('start-down', 'end', SAYS.startDown), ...inThree},
];
