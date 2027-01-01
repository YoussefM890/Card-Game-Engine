import {Chapter} from './chapter';
import type {SentGame} from './sent';
import type {KeptStops} from './back';

/**
 * v0.63: what the browser remembers of the tutorial, and how it is read again. Chapters go by their key: in a later version others can
 * stand between them, so a number would mean another one there.
 */

/** The chapters as they stood while only a number was kept ("3": the first three of these). It stays as it is, whatever comes later. */
const NUMBERED = ['two', 'joins', 'cheating', 'won', 'three', 'yours', 'luck', 'twice', 'break', 'forever', 'beats', 'sister', 'deals', 'power', 'own'];

/** Where the player is in a chapter; kept for the tab, so a reload goes on there. */
export interface Lesson {
  /** Its key. */
  chapter: string;
  at: number;
  /** The steps of the chapter, by name, as it was played: in another version it can have others. */
  steps?: readonly string[];
  /** It had changed, so it was begun again. */
  anew?: boolean;
  /** The furthest he came: the steps before it he goes through a second time. */
  most?: number;
  /** The game as it was when the step began (text of the file). */
  base?: string;
  /** The step's question was answered right, or Sam checked what the player made and it was right. */
  answered?: boolean;
  /** The game as it was when all was well (text of the file): put back when something is gone. */
  good?: string;
  /** The game as it was before Sam broke it on purpose (text of the file). */
  whole?: string;
  /** What was sent to the table. */
  sent?: SentGame;
  /** How all was at every step so far, for the way back. */
  trail?: KeptStops;
}

const read = (kept: string | null): any => { try { return JSON.parse(kept ?? 'null'); } catch { return null; } };

/** The finished chapters. (Also those that this version doesn't know: they aren't lost when an older page is opened once.) */
export function finishedIn(kept: string | null): string[] {
  const it = read(kept);
  return typeof it === 'number' ? NUMBERED.slice(0, Math.max(0, it)) : Array.isArray(it) ? it.filter(key => typeof key === 'string') : [];
}

export function lessonIn(kept: string | null): Lesson | null {
  const it = read(kept), chapter = typeof it?.chapter === 'number' ? NUMBERED[it.chapter - 1] : it?.chapter;
  return chapter ? {...it, chapter} : null;
}

export const namesOf = (chapter: Chapter) => chapter.steps.map(step => step.id);

/**
 * Where he goes on in this chapter. Null: it has other steps now than when he played it, so it has to begin again. Only his own game is
 * never begun again: there Sam stands at the same step, or where the building begins.
 */
export function goesOn(chapter: Chapter, lesson: Lesson): Lesson | null {
  const names = namesOf(chapter), {at, most, steps} = lesson;
  if (!at && !most || steps?.join() === names.join()) return lesson;
  if (!chapter.own) return null;
  const same = names.indexOf(steps?.[at] ?? ''), to = same < 0 ? names.indexOf(chapter.parts[1].from) : same;
  return {...lesson, at: to, most: to, answered: undefined, base: undefined, trail: undefined};
}
