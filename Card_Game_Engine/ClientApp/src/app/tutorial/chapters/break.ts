import {Chapter, Check, Finding, Light, ME, SAM, State, Step} from '../chapter';
import {BREAK as SAYS} from '../sam-says';
import {begins} from './cheating';
import {DRAWS, HAND, ruleOf, rulesOf} from './hand';
import {buttonOf, list, lookAt, MINE, myCard, playButton} from './high-card';
import {handMatch, inThree} from './luck';
import {checkLine, lineOf, linesOf, mayBoth} from './permissions';
import {cellBox, checkMove, doesMove, MoveWish} from './rule-check';

const TO = [2, 8], FAR = 88;
const draws = (game: any, player: number) => list(game.rules).some(rule => doesMove(rule, DRAWS[player], game));
const bothDraw = (game: any) => draws(game, ME) && draws(game, SAM);

const landsOn = (cell: number) => (game: any) => {
  for (const step of rulesOf(game, ME).flatMap(rule => list(rule.actions))) for (const it of list(step.parameters)) if (TO.includes(it.id)) it.value = String(cell);
};
/**
 * What Sam breaks: a card that lands beside the board, a bracket that is gone from the player's line, the rule of Sam's own button, and
 * a card that lands on the player's place instead of in his hand. That one is a good rule, only not the one he wants: no check finds it.
 */
export const TRICKS = {
  far: landsOn(FAR),
  bracket(game: any) {
    const line = linesOf(game)[lineOf(game, ME)], text = String(line?.when ?? ''), at = text.indexOf(')');
    if (at >= 0) line.when = text.slice(0, at) + text.slice(at + 1);
  },
  rule(game: any) { game.rules = list(game.rules).filter((_, i) => i !== ruleOf(game, SAM)); },
  place: landsOn(MINE),
};
const hides = (id: string, says: { say: string, next: string }, does: (game: any) => void, until: string): Step => ({
  id, on: 'builder', ...inThree, say: says.say, next: says.next, mood: 'laugh', trick: {when: now => bothDraw(now.game) && mayBoth(now.game), does, until},
});

/** The box that says where the player's card lands. */
const landing = (now: State): string => {
  const at = ruleOf(now.draft, ME), steps = list(now.draft.rules[at]?.actions), which = steps.findIndex(step => list(step.parameters).some(it => TO.includes(it.id)));
  return `rules.value:/${at}/actions/${which}|${list(steps[which]?.parameters).findIndex(it => TO.includes(it.id)) + 1}`;
};

/** From wherever he is: first where it is written, then the page of the rules. */
const WAY: readonly Light[] = [{at: 'checks.go', there: true}, {at: 'rules.add', there: true}, {at: 'menu:rules', when: now => now.page === 'buttons'}, {at: 'builder.checks', name: SAYS.findTwo.name}];
/** Sam's rule. A second one for the player's button is on its way to be Sam's: he copied his own. */
export const SAMS: MoveWish = {
  ...DRAWS[SAM],
  others: game => DRAWS[SAM].others!(game).filter(rule => rule === list(game.rules)[ruleOf(game, ME)] || !list(rule.triggers).some(it => it.id === buttonOf(game, ME)?.id)),
};
/** Sam's button has no rule: the player finds that out himself. Once he builds it, his work is looked at as always. */
function checkAlone(now: State): Finding[] {
  const his = checkMove(now, SAMS), left = his.length ? his : checkMove(now, DRAWS[ME]), {say, more, hint} = SAYS.alone.gone;
  if (left[0]?.key === 'none') return [0, 1].map(line => ({key: 'gone' + line, line, say, more, hint: hint[now.page as 'rules'] ?? hint.any, light: WAY}));
  return left.map(it => ({...it, line: 1, ...now.page === 'rules' ? {} : {say: SAYS.alone.page, hint: SAYS.alone.page, light: [{at: 'menu:rules'}]}}));
}

/** The player saw where his card landed; which rule does that he finds himself. (A rule beside it that his button doesn't start harms nobody here.) */
function checkPlace(now: State): Finding[] {
  const left = checkMove(now, DRAWS[ME]).filter(({key}) => !key.startsWith('second:') || rulesOf(now.draft, ME).includes(now.draft.rules[+key.split(':')[1]])), says = SAYS.fixFour.wrong, box = landing(now);
  if (left[0]?.key !== 'to-wrong' || ruleOf(now.draft, ME) < 0) return left;
  const light = [{at: 'rules.closed:/' + ruleOf(now.draft, ME), there: true}, ...cellBox(HAND, box)];
  return [0, 1].map(line => ({...left[0], key: 'place' + line, line, ...says, light}));
}

const nameless = (now: State) => list(now.game.rules)[ruleOf(now.game, SAM)]?.description !== buttonOf(now.game, SAM)?.name;
const repaired: Check = now => draws(now.game, ME);

/**
 * Chapter 9, Break it on purpose: Sam hides three mistakes, and the page Checks knows where they are. The last of them the player repairs
 * alone. And then there is one that no check can find: only who plays his own game sees it.
 */
export const BREAK_IT: Chapter = {
  key: 'break',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.first}, {from: 'hide-two', name: SAYS.parts.second}, {from: 'hide-three', name: SAYS.parts.alone}, {from: 'hide-four', name: SAYS.parts.secret}, {from: 'start-end', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    hides('hide', SAYS.hide, TRICKS.far, 'fix'),
    {...begins('start', 'checks', SAYS.start, []), ...inThree, mended: {when: repaired, say: SAYS.press.faster}},
    {
      id: 'press', on: 'table', ...inThree, say: SAYS.press.say, again: SAYS.press.again, mood: 'laugh', done: now => now.pressed(playButton(now)), light: [{at: playButton}], rest: 1500,
      mended: {when: repaired, say: SAYS.press.faster},
    },
    {id: 'nothing', on: 'table', ...inThree, say: SAYS.nothing.say, next: SAYS.nothing.next, mood: 'think', mended: {when: repaired}},
    {
      id: 'checks', on: 'checks', ...inThree, go: SAYS.checks.go, way: SAYS.checks.way, gives: ['menu:checks', 'checks.finding', 'checks.go'], talk: SAYS.checks.talk, tells: SAYS.checks.tells, say: SAYS.checks.say,
      done: now => now.pressed('checks.go'), keeps: () => true, light: [{at: 'checks.go'}], mended: {when: repaired},
    },
    {
      id: 'fix', on: 'rules', ...inThree, go: SAYS.fix.go, say: SAYS.fix.say, done: now => bothDraw(now.game), until: 'deals/hello',
      light: cellBox(HAND, landing), rest: 900,
    },
    {id: 'clean', on: 'builder', ...inThree, gives: ['builder.checks'], tells: SAYS.clean},

    hides('hide-two', SAYS.hideTwo, TRICKS.bracket, 'fix-two'),
    {
      id: 'find-two', on: 'builder', ...inThree, say: SAYS.findTwo.say, mood: 'laugh', done: now => now.pressed('checks.go') || now.page === 'permissions', keeps: () => true, rest: 300,
      light: [{at: 'checks.go', there: true, say: SAYS.findTwo.there}, {at: 'builder.checks', name: SAYS.findTwo.name}], mended: {when: now => mayBoth(now.game)},
    },
    {
      id: 'fix-two', on: 'permissions', ...inThree, say: SAYS.fixTwo.say, mended: {when: (_, before) => mayBoth(before.game)},
      task: {lines: SAYS.fixTwo.lines, good: SAYS.fixTwo.good, check: now => checkLine(now, ME, {effect: 0, players: 0, moving: 0, cells: 0, when: 0})},
      keeps: now => mayBoth(now.game),
    },

    hides('hide-three', SAYS.hideThree, TRICKS.rule, 'alone'),
    {
      id: 'alone', on: 'builder', ...inThree, say: SAYS.alone.say, mood: 'laugh', mended: {when: (_, before) => bothDraw(before.game)},
      task: {lines: SAYS.alone.lines, good: SAYS.alone.good, check: checkAlone},
      keeps: now => bothDraw(now.game), until: 'deals/hello',
    },
    {
      id: 'named', on: 'rules', ...inThree, go: SAYS.named.go, say: SAYS.named.say, mood: 'laugh', done: now => !nameless(now), until: 'deals/hello',
      fill: {label: SAYS.named.fill, when: nameless, fields: now => [{type: 'rules.name:/' + ruleOf(now.draft, SAM), text: buttonOf(now.draft, SAM)?.name ?? ''}]},
      light: [{at: now => 'rules.name:/' + ruleOf(now.draft, SAM), look: true}],
    },

    hides('hide-four', SAYS.hideFour, TRICKS.place, 'fix-four'),
    {id: 'green', on: 'builder', ...inThree, say: SAYS.green.say, next: SAYS.green.next, mood: 'think', light: [{at: 'builder.checks', look: true}], mended: {when: repaired, say: SAYS.press.faster}},
    {...begins('start-four', 'mind', SAYS.startFour, []), ...inThree, mended: {when: repaired, say: SAYS.press.faster}},
    {
      id: 'press-four', on: 'table', ...inThree, redo: 'mind', say: SAYS.pressFour.say, again: SAYS.pressFour.again, mood: 'laugh', done: myCard, light: [{at: playButton}], rest: 1500,
      mended: {when: repaired, say: SAYS.press.faster},
    },
    {id: 'why', on: 'table', ...inThree, say: SAYS.why.say, choices: SAYS.why.choices, mood: 'wow', light: lookAt(MINE), mended: {when: repaired}},
    {id: 'mind', on: 'any', talk: SAYS.mind},
    {
      id: 'fix-four', on: 'rules', ...inThree, go: SAYS.fixFour.go, way: SAYS.fixFour.way, say: SAYS.fixFour.say, mended: {when: (_, before) => draws(before.game, ME)},
      task: {lines: SAYS.fixFour.lines, good: SAYS.fixFour.good, check: checkPlace},
      keeps: repaired, until: 'deals/hello',
    },

    {...begins('start-end', 'end', SAYS.startEnd, []), ...inThree},
    {id: 'real', ...handMatch(SAYS.real)},
  ],
};
