import {shareOf, sortedAsChosen} from '../../shared/card-moves/animations';
import {CardMotionKind, type Game} from './classes/game';

/**
 * Whether an update has nothing to watch: the table just looks different. (A step that only changes a score is nothing either; a
 * value on a card that counts while nobody waits, and cards put in order the way the maker chose, are something.)
 */
export function isStill(update: Game): boolean {
  const steps = update.steps ?? [];
  return !update.motions?.length && steps.filter(step => step.cells.length).length <= 1 &&
    !steps.some(step => step.values || step.valuesChange || sortedAsChosen(step, update.appearance?.sounds));
}

/**
 * v0.61: whether nothing in an update takes time: it has nothing to watch, or its cards are at their new places at once (None,
 * Glow, and Glide, whose cards are only drawn on their way there). Such a table is drawn once, as it ends, and taps go on.
 */
export function takesNoTime(update: Game): boolean {
  return isStill(update) || !!update.motions?.length && update.motions.every(m => m.kind === CardMotionKind.Move && !shareOf(m.animation)) &&
    !(update.steps ?? []).some(step => step.values || step.valuesChange || sortedAsChosen(step, update.appearance?.sounds));
}

/**
 * v0.61: how many of the updates that wait, from the first on, are drawn with the one after them: a game that goes on by itself
 * can send tables faster than a slow phone draws them. One that takes time to play is always shown, and so is the one right
 * before it (its moves start from there), one that refuses a tap, and a start or an end.
 */
export function outdated(waiting: Game[]): number {
  let count = 0;
  while (count + 1 < waiting.length) {
    const [one, next] = [waiting[count], waiting[count + 1]];
    if (!takesNoTime(one) || !takesNoTime(next) || one.picking?.refused || !!one.started !== !!next.started || !!one.ended !== !!next.ended) break;
    count++;
  }
  return count;
}
