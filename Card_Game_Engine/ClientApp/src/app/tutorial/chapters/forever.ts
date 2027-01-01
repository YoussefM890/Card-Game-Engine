import {Chapter, ME, SAM, State, Task} from '../chapter';
import {AGAIN, FOREVER as SAYS, NAMING} from '../sam-says';
import {begins} from './cheating';
import {checkClock, CLOCK, clockAt, clockRuleAt, END_RULE, START_RULE, STOP_RULE, timers, WHOLE} from './clock';
import {roundOf, scoreOf} from './first-to-three';
import {HIS_HAND} from './hand';
import {HIS, hisCard, list, lookAt, myCard, playButton} from './high-card';
import {CHOOSING, choosing, handMatch, inThree, samTakesThree, takesThree, wentOn} from './luck';
import {checkRule, RuleWish} from './wishes';

/** One rule of the clock, and the name Sam gives it. */
const ruleTask = (wish: RuleWish, says: Pick<Task, 'lines' | 'good'> & { name: string, note: string }): Task => ({
  lines: says.lines, good: says.good, check: now => checkRule(now, wish, WHOLE),
  name: {
    ...NAMING, ask: says.name, has: game => !!list(game.rules)[clockRuleAt(game, wish)]?.description?.trim(),
    fields: now => [{type: 'rules.name:/' + clockRuleAt(now.draft, wish), text: says.note}],
  },
});
const made = (wish: RuleWish) => (now: State) => clockRuleAt(now.game, wish) >= 0;

const chosen = (now: State) => myCard(now) || wentOn(now, now), hisPlayed = (now: State) => hisCard(now) || wentOn(now, now);
/** The round after the first one: the player's card lies there, and Sam's doesn't yet. */
const chosenNext = (now: State) => roundOf(now) > 2 || roundOf(now) > 1 && myCard(now) && !hisCard(now);
/** A card of Sam's lies there again, and nobody played it but the clock. (Not when the clock was faster than Sam: then that was his card.) */
const playedAgain = (now: State) => hisCard(now) && !myCard(now);

/** In the match: every third round Sam thinks for too long. */
const thinks = (now: State) => roundOf(now) % 3 === 2;
const MATCH = handMatch(SAYS.real);

/** Chapter 10, Sam takes forever: a clock on the table, and three rules: one starts it, one plays for him when it is over, one stops it. */
export const TAKES_FOREVER: Chapter = {
  key: 'forever',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.wait}, {from: 'idea', name: SAYS.parts.clock}, {from: 'starts', name: SAYS.parts.rules}, {from: 'start-clock', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello, mood: 'think'},
    {...begins('start', 'forever', SAYS.start, ['J♥ 4♠ 8♦ 9♣ 2♥ Q♦']), ...inThree, elsewhere: SAYS.start.elsewhere},
    takesThree('take', 'forever', SAYS.take),
    samTakesThree('sam-takes', 'forever', SAYS.samTakes),
    {id: 'you', on: 'table', ...inThree, redo: 'forever', say: SAYS.you.say, again: SAYS.you.again, done: chosen, works: CHOOSING, light: choosing(SAYS.you.put), rest: 900},
    {id: 'thinks', on: 'table', ...inThree, say: SAYS.thinks.say, next: SAYS.thinks.next, mood: 'think', light: lookAt(HIS_HAND)},
    {id: 'more', on: 'table', ...inThree, say: SAYS.more.say, next: SAYS.more.next, mood: 'think', light: lookAt(HIS_HAND)},
    {id: 'forever', on: 'any', say: SAYS.forever.say, choices: SAYS.forever.choices, mood: 'think'},

    {id: 'idea', on: 'any', talk: SAYS.idea},
    {
      id: 'features', on: 'features', ...inThree, go: SAYS.features.go, gives: ['features.feature:timers'], tells: SAYS.features.tells, say: SAYS.features.say,
      done: now => list(now.game.modules).includes('timers'), light: [{at: 'features.switch:timers'}], rest: 500,
    },
    {
      id: 'add', on: 'timers', ...inThree, go: SAYS.add.go, gives: ['menu:timers', 'timers.add', 'timers.name'], tells: SAYS.add.tells, say: SAYS.add.say, again: SAYS.add.again,
      done: now => timers(now.game).some(it => it.name?.trim()), unapplied: true, redo: 'clock',
      fill: {label: SAYS.add.fill, say: SAYS.add.ask, without: 'timers.add', fields: [{type: 'timers.name:0', text: CLOCK}]}, light: [{at: 'timers.name:0', look: true}],
    },
    {
      id: 'clock', on: 'timers', ...inThree, gives: ['timers.time', 'timers.where', 'timers.look'], tells: SAYS.clock.tells, say: SAYS.clock.say,
      later: [{gives: ['timers.remove'], when: now => timers(now.draft).length > 1, say: SAYS.clock.two}],
      task: {lines: SAYS.clock.lines, good: SAYS.clock.good, check: checkClock},
      keeps: now => !checkClock({...now, draft: now.game}).length && timers(now.game)[clockAt(now.game)].name === CLOCK,
    },

    {
      id: 'starts', on: 'rules', ...inThree, go: SAYS.starts.go, gives: ['piece:startTimer', 'piece:startTimer.timer'], tells: SAYS.starts.tells, say: SAYS.starts.say,
      task: ruleTask(START_RULE, SAYS.starts), keeps: made(START_RULE),
    },
    {
      id: 'ends', on: 'rules', ...inThree, gives: ['piece:timerEnds', 'piece:timerEnds.timer'], tells: SAYS.ends.tells, say: SAYS.ends.say,
      task: ruleTask(END_RULE, SAYS.ends), keeps: made(END_RULE),
    },

    // (one round for the clock, one for Sam. He has a king for the second)
    {...begins('start-clock', 'why', SAYS.startClock, ['9♠ 6♦ Q♥ K♣ 7♠ 3♦']), ...inThree},
    takesThree('take-again', 'why', SAYS.takeAgain),
    samTakesThree('sam-takes-again', 'why', SAYS.samTakesAgain),
    {id: 'you-again', on: 'table', ...inThree, redo: 'why', say: SAYS.youAgain.say, again: SAYS.youAgain.again, done: chosen, works: CHOOSING, light: choosing(SAYS.youAgain.put), rest: 300},
    {id: 'ticks', on: 'table', ...inThree, say: SAYS.ticks, mood: 'think', done: hisPlayed, light: [{at: 'table.clock', there: true, look: true}, ...lookAt(HIS_HAND)], rest: 1300},
    {
      id: 'bang', on: 'table', ...inThree, say: SAYS.bang.same, next: SAYS.bang.next, mood: 'wow', light: lookAt(HIS),
      asides: [{when: now => scoreOf(now, SAM) > 0, say: SAYS.bang.his, mood: 'wow'}, {when: now => scoreOf(now, ME) > 0, say: SAYS.bang.mine, mood: 'wow'}],
    },
    {
      id: 'next', on: 'table', ...inThree, redo: 'why', say: SAYS.next.say, again: SAYS.next.again, mood: 'laugh', done: chosenNext, works: now => [playButton(now), ...CHOOSING(now)],
      light: [...choosing(SAYS.next.put), ...lookAt(HIS)], rest: 300,
    },
    {
      id: 'fast', on: 'table', ...inThree, redo: 'why', say: SAYS.fast, again: AGAIN.sam, mood: 'laugh', done: now => hisCard(now) || roundOf(now) > 2, light: lookAt(HIS_HAND), rest: 1300,
      samMoves: now => hisCard(now) ? null : {from: HIS_HAND, to: HIS, card: 'K♣'},
    },
    {id: 'still', on: 'table', ...inThree, say: SAYS.still, mood: 'think', done: now => !now.table.clock, light: [{at: 'table.clock', there: true, look: true}, ...lookAt(HIS)], rest: 1300},
    {
      id: 'why', on: 'table', ...inThree, say: SAYS.why.say, choices: SAYS.why.choices, mood: 'wow', light: lookAt(HIS),
      asides: [{when: now => !playedAgain(now), say: SAYS.why.faster, mood: 'wow'}],
    },

    {
      id: 'stop', on: 'rules', ...inThree, go: SAYS.stop.go, gives: ['piece:changeTimer', 'piece:changeTimer.timer', 'piece:changeTimer.timerChange'], tells: SAYS.stop.tells, say: SAYS.stop.say,
      task: ruleTask(STOP_RULE, SAYS.stop), keeps: made(STOP_RULE),
    },
    {...begins('start-real', 'end', SAYS.startReal, []), ...inThree},
    {
      id: 'real', ...MATCH, samMoves: now => thinks(now) ? null : MATCH.samMoves!(now),
      remarks: [...MATCH.remarks!, {when: (now, before) => thinks(now) && myCard(now) && !myCard(before), say: SAYS.real.thinks, mood: 'think'}],
    },
  ],
};
