import {ActionParameterEnum} from '../../_reusable-components/parameter/namespace/enums/parameter.enums';
import {everyStep} from '../../_reusable-components/rule/namespace/rule-items';
import {longestTime, plainNumber, stepsSayTheTime} from './time-left';
import {TimerDefinition} from './timers';
import {timeWords} from './timer-times';

/**
 * v0.61: timers of less than a second, as the Timers page says it: with the words of the game check
 * (Engine/Checks/GameChecker.ShortTimers.cs), and the numbers of Engine/Timers/TimerDefinition.cs.
 */
export const LEAST_SECONDS = 0.2, SHORT_UNDER = 1;

/** It never runs a second or more, as far as the game says it: a beat of the game, not a clock for players. */
export function isShort(timer: TimerDefinition, rules: any[]): boolean {
  const longest = longestTime(timer, rules);
  return longest !== null && longest > 0 && longest < SHORT_UNDER;
}

/** Why so few seconds are too few (null: they aren't, or a formula says it). */
export function tooShort(written: unknown): string | null {
  const seconds = plainNumber(written);
  return seconds === null || seconds <= 0 || seconds >= LEAST_SECONDS ? null
    : `${seconds} seconds are too short, so it runs ${LEAST_SECONDS}: a tap takes about 0.1 seconds to reach everybody, and most phones can't draw more than five steps a second.`;
}

/** A question it limits: nobody can answer so quickly. */
export function limitsAQuestion(timer: TimerDefinition, rules: any[]): boolean {
  const name = (timer.name ?? '').trim().toLowerCase();
  return (rules ?? []).flatMap(everyStep).some(step => (step?.parameters ?? []).some((p: any) => Number(p?.id) === ActionParameterEnum.TimeLimit &&
    [String(timer.id), name].includes(String(p?.value ?? '').trim().toLowerCase()) && !!String(p?.value ?? '').trim()));
}

/** What is wrong with the time of a short timer (null: nothing). */
export function shortProblem(timer: TimerDefinition, rules: any[]): string | null {
  return (stepsSayTheTime(timer, rules) ? null : tooShort(timer.time)) ?? (isShort(timer, rules) && limitsAQuestion(timer, rules)
    ? `Nobody can answer in ${longestTime(timer, rules)} seconds, and it limits a question. Give the question a timer of its own.` : null);
}

/** What a short timer is for, under its time. */
export const shortSays = (seconds: number): string =>
  `${timeWords(Math.max(seconds, LEAST_SECONDS))}: for a game that goes on by itself. A rule that runs at its end does one step and starts it again. ` +
  'It keeps an even pace, and waits while cards move.';
