import {Learner} from '../../shared/services/owner-stats.service';
import {CHAPTERS} from '../../tutorial/chapters';

/*
    v0.63: how far people came with Sam, in words. The server knows only the keys of the chapters; which number and title one has,
    and which comes after which, stands in tutorial/chapters.ts.
*/

const placeOf = (key: string) => CHAPTERS.findIndex(chapter => chapter.key === key);

/** "Chapter 5: First to three". One this page doesn't know (from another version of the app) is shown by its key. */
export function chapterWords(key: string): string {
  const chapter = CHAPTERS[placeOf(key)];
  return chapter ? `Chapter ${chapter.id}: ${chapter.title}` : key;
}

/** The last chapter in their order that somebody was in. (Who finished some can go back to an earlier one.) */
export const furthest = ({chapter, finished}: Pick<Learner, 'chapter' | 'finished'>): string =>
  finished.reduce((far, key) => placeOf(key) > placeOf(far) ? key : far, chapter);

/** "step 3 of 12": where they stopped in their last chapter, when they didn't finish it. */
export const stepWords = (one: Pick<Learner, 'chapter' | 'finished' | 'step' | 'steps'>): string =>
  one.finished.includes(one.chapter) || furthest(one) !== one.chapter ? '' : `step ${one.step} of ${one.steps}`;

/** "also Omar, Mia": other names that were used in the same browser. */
export const alsoWords = (one?: Pick<Learner, 'earlier'>): string => one?.earlier.length ? `also ${one.earlier.join(', ')}` : '';

/** "4 of 15 chapters finished". */
export const finishedWords = ({finished}: Pick<Learner, 'finished'>): string =>
  `${finished.filter(key => placeOf(key) >= 0).length} of ${CHAPTERS.length} chapters finished`;

/** How many finished the chapters where one looks for who stops, and all of them: [["chapter 1", 9], ..., ["all 15", 1]]. */
export function stops(learners: readonly Pick<Learner, 'finished'>[], at: readonly number[] = [1, 5, 10]): [string, number][] {
  const many = (...keys: string[]) => learners.filter(({finished}) => keys.every(key => finished.includes(key))).length;
  return [...at.map((id): [string, number] => [`chapter ${id}`, many(CHAPTERS[id - 1].key)]), [`all ${CHAPTERS.length}`, many(...CHAPTERS.map(chapter => chapter.key))]];
}
