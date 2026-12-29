import {ActionEnum} from '../../_reusable-components/action/namespace/enums/action.enum';
import {ActionParameterEnum, TriggerParameterEnum} from '../../_reusable-components/parameter/namespace/enums/parameter.enums';
import {everyRule, everyStep} from '../../_reusable-components/rule/namespace/rule-items';
import {TriggerEnum} from '../../_reusable-components/trigger/namespace/enums/trigger.enum';
import {TimerDefinition} from './timers';

/**
 * v0.60: rules that start when a timer has so much time left ("Turn_Clock has 10 seconds left"), as the builder writes and
 * reads them. What never comes is said beside the box, with the checker's words (Engine/Checks/GameChecker.TimeLeft.cs).
 */
export const SECONDS = 'seconds', PERCENT = 'percent';

/** One rule's moment: how much is left, as it is written, and in what. */
export interface TimeLeft {
  left: string;
  percent: boolean;
}

interface Element {
  id?: any;
  parameters?: { id?: any, value?: any }[];
}

const given = (element: Element | null | undefined, id: number): string =>
  String((element?.parameters ?? []).find(p => Number(p?.id) === id)?.value ?? '').trim();

const isTimer = (timer: TimerDefinition, named: string): boolean =>
  !!named && (named === String(timer.id) || named.toLowerCase() === (timer.name ?? '').trim().toLowerCase());

/** A plain number of seconds or percent (null: a formula, or nothing). */
export function plainNumber(written: unknown): number | null {
  const text = String(written ?? '').trim().replace(',', '.');
  return /^-?\d+(\.\d+)?$/.test(text) ? Number(text) : null;
}

/** What a trigger says, and of which timer (null: it is another trigger). */
export function timeLeftOf(trigger: Element | null | undefined): TimeLeft & { timer: string } | null {
  if (Number(trigger?.id) !== TriggerEnum.TimeLeft) return null;
  return {
    timer: given(trigger, TriggerParameterEnum.Timer), left: given(trigger, TriggerParameterEnum.TimeLeft),
    percent: given(trigger, TriggerParameterEnum.TimeUnit).toLowerCase() === PERCENT,
  };
}

export const timerNamed = (timers: TimerDefinition[] | null | undefined, named: string): TimerDefinition | null =>
  (timers ?? []).find(t => isTimer(t, named)) ?? null;

/** The moments of a timer that start rules, each once, the one that comes first in front (seconds and percent apart). */
export function momentsOf(timer: TimerDefinition, rules: any[]): TimeLeft[] {
  const found = new Map<string, TimeLeft>();
  for (const rule of everyRule(rules)) for (const trigger of rule?.triggers ?? []) {
    const moment = timeLeftOf(trigger);
    if (moment?.left && isTimer(timer, moment.timer)) found.set(momentWords(moment), {left: moment.left, percent: moment.percent});
  }
  return [...found.values()].sort((a, b) => Number(b.percent) - Number(a.percent) || (plainNumber(b.left) ?? 0) - (plainNumber(a.left) ?? 0));
}

/** "10 seconds left", "half of its time left". */
export function momentWords(moment: TimeLeft): string {
  if (!moment.percent) return `${moment.left} ${plainNumber(moment.left) === 1 ? 'second' : 'seconds'} left`;
  return plainNumber(moment.left) === 50 ? 'half of its time left' : `${moment.left} percent of its time left`;
}

/** "a", "a and b", "a, b and c". */
export const listed = (words: string[]): string =>
  words.length < 2 ? words.join('') : `${words.slice(0, -1).join(', ')} and ${words[words.length - 1]}`;

/** What a new rule starts with: 10 seconds, or half of the time of a timer that is that short. */
export function usualLeft(timer: TimerDefinition | null): string {
  const seconds = plainNumber(timer?.time);
  if (seconds === null || seconds <= 0 || seconds > 10) return '10';
  return String(seconds >= 2 ? Math.floor(seconds / 2) : Math.round(seconds * 50) / 100);
}

/** Every step that starts it says for how long, and it is no question's limit: its own time counts nowhere (the engine: TimerActionParams.StepsSayTheTime). */
export function stepsSayTheTime(timer: TimerDefinition, rules: any[]): boolean {
  const steps = (rules ?? []).flatMap(everyStep);
  if (steps.some(step => isTimer(timer, given(step, ActionParameterEnum.TimeLimit)))) return false;
  const starts = steps.filter(step => Number(step.id) === ActionEnum.StartTimer && isTimer(timer, given(step, ActionParameterEnum.Timer)));
  return starts.length > 0 && starts.every(step => !!given(step, ActionParameterEnum.Seconds));
}

/** The most seconds a timer has as far as the game says it (null: a formula says it, or it can get more). */
export function longestTime(timer: TimerDefinition, rules: any[]): number | null {
  let longest = plainNumber(timer.time);
  for (const step of (rules ?? []).flatMap(everyStep)) {
    const seconds = given(step, ActionParameterEnum.Seconds);
    if (!seconds || !isTimer(timer, given(step, ActionParameterEnum.Timer))) continue;
    const starts = Number(step.id) === ActionEnum.StartTimer;
    if (!starts && !(Number(step.id) === ActionEnum.ChangeTimer && given(step, ActionParameterEnum.TimerChange) === 'add')) continue;
    const number = plainNumber(seconds);
    if (number === null || !starts && number > 0) return null;
    if (starts) longest = longest === null ? null : Math.max(longest, number);
  }
  return longest;
}

/** Why the timer never comes down to that (null: it does, or nobody knows before it is played). */
export function whyNever(timer: TimerDefinition, moment: TimeLeft, rules: any[], rule = 'this rule'): string | null {
  const amount = plainNumber(moment.left), name = (timer.name ?? '').trim();
  if (amount === null) return null;
  if (amount <= 0)
    return `With ${amount} ${moment.percent ? 'percent' : 'seconds'} left its time is over, so ${rule} never runs. Let it run when ${name} ends.`;
  if (moment.percent) return amount < 100 ? null
    : `${amount} percent is ${amount > 100 ? 'more than ' : ''}all of its time, so ${name} never comes down to it and ${rule} never runs. Write less than 100: 50 is half of its time.`;
  const longest = longestTime(timer, rules);
  return longest === null || amount < longest ? null
    : `${name} runs ${longest} seconds, so it never comes down to ${amount} and ${rule} never runs. Write less than ${longest}.`;
}
