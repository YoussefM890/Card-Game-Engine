import {ALWAYS, Place, placeOf, PLACES, placeSelector, splitPlace, wholeSelector} from './places';

/**
 * v0.63: what of the app is there while the tutorial hands it out bit by bit. `null`: no tutorial, and everything is there.
 * An id stands for all of its kind ("board.tool"), with a colon for one of them ("board.tool:Name"). What has no place on a page
 * but an entry in the lists of the rules goes by the catalog's own keys: "piece:moveCard", "piece:moveCard.toPosition".
 */
export type HandedOut = ReadonlySet<string> | null;

export function isHandedOut(ref: string, given: HandedOut): boolean {
  return !given || given.has(ref) || given.has(splitPlace(ref).id);
}

/**
 * The style sheet that takes everything off the pages that isn't handed out (empty: nothing). ":not(#_)" makes it stronger than a
 * control's own "display: … !important".
 */
export function sheetOf(given: HandedOut, places: readonly Place[] = PLACES): string {
  if (!given) return '';
  const gone = places.filter(place => place.whole !== ALWAYS && !given.has(place.id)).map(place => {
    const some = [...given].filter(ref => ref.startsWith(place.id + ':')).map(ref => splitPlace(ref).which);
    return wholeSelector(place, some);
  });
  return gone.length ? `:is(${gone.join(',\n')}):not(#_) { display: none !important; }` : '';
}

/** What is on its way keeps its room on the page, but isn't seen and can't be pressed yet. */
export function arrivingSheetOf(refs: readonly string[]): string {
  const places = refs.filter(ref => placeOf(ref)).map(ref => splitPlace(ref).which ? placeSelector(ref) : wholeSelector(placeOf(ref)!));
  return places.length ? `:is(${places.join(',\n')}):not(#_) { opacity: 0 !important; pointer-events: none !important; transition: none !important; }` : '';
}
