import {findPlace, isShown, placeOf, splitPlace, wholeSelector} from '../shared/places/places';

/** What is new flies from Sam to its place this long (ms), one after the other. */
const FLIGHT = 750, APART = 130;

/** Everything of it on the page: one control, all of its kind, or a column with its head. */
export function partsOf(ref: string): HTMLElement[] {
  const place = placeOf(ref);
  if (!place || splitPlace(ref).which) return [findPlace(ref)].filter(it => !!it);
  return Array.from(document.querySelectorAll<HTMLElement>(wholeSelector(place))).filter(isShown);
}

/**
 * v0.63: Sam hands something out: a small parcel flies from him to where it belongs, and there the thing appears with a sparkle.
 * It is on the page already, but nobody sees it before `landed` (HandedOutService.hideUntil): the page doesn't jump, and nothing
 * shows for a moment before it flies. With less motion the things are simply there. `leaves`: the first one is on its way.
 */
export async function handOut(from: HTMLElement | null, refs: readonly string[], leaves: () => void, landed: (ref: string) => void, still: boolean): Promise<void> {
  await new Promise(done => setTimeout(done, 60)); // (Angular draws the menu again)
  const things = refs.map(ref => ({ref, parts: partsOf(ref)})).filter(({parts}) => parts.length);
  things[0]?.parts[0].scrollIntoView({block: 'nearest'});
  if (still || !from || !things.length) return things.slice(0, 1).forEach(({ref}) => landed(ref));
  leaves();
  const start = middleOf(from.getBoundingClientRect());
  await Promise.all(things.map(async ({ref, parts}, i) => {
    const place = parts.at(-1)!;
    await new Promise(done => setTimeout(done, i * APART));
    const end = middleOf(place.getBoundingClientRect());
    const parcel = layer('sam-parcel', '★');
    const at = (x: number, y: number, size: number, turn: number) => ({transform: `translate(${x}px, ${y}px) translate(-50%, -50%) scale(${size}) rotate(${turn}deg)`});
    // An arc: up first, then down on its place
    await parcel.animate([at(...start, .4, 0), at((start[0] + end[0]) / 2, Math.min(start[1], end[1]) - 60, 1.25, 200), at(...end, .8, 380)],
      {duration: FLIGHT, easing: 'cubic-bezier(.4, .1, .5, 1)', fill: 'both'}).finished.catch(() => null);
    parcel.remove();
    landed(ref);
    parts.forEach(part => part.animate([{opacity: 0, transform: 'scale(.7)'}, {opacity: 1, transform: 'scale(1.06)'}, {opacity: 1, transform: 'none'}], {duration: 380, easing: 'ease-out'}));
    sparkle(place.getBoundingClientRect());
  }));
}

const middleOf = (box: DOMRect): [number, number] => [box.left + box.width / 2, box.top + Math.min(box.height, 60) / 2];

/** Something small over everything, dialogs too, that no click can hit. */
function layer(name: string, text: string): HTMLElement {
  const element = document.createElement('div');
  element.className = name;
  element.textContent = text;
  element.setAttribute('aria-hidden', 'true');
  element.setAttribute('popover', 'manual');
  document.body.append(element);
  element.showPopover();
  return element;
}

function sparkle(box: DOMRect) {
  for (let i = 0; i < 9; i++) {
    const [x, y] = [box.left + box.width * (i % 3) / 2, box.top + Math.min(box.height, 60) * Math.floor(i / 3) / 2];
    const angle = i * 2.4, star = layer('sam-spark', '✦');
    const at = (far: number, size: number) => `translate(${x + Math.cos(angle) * far}px, ${y + Math.sin(angle) * far}px) translate(-50%, -50%) scale(${size})`;
    star.animate([{transform: at(0, .3), opacity: 1}, {transform: at(20, 1.2), opacity: 1}, {transform: at(38, .2), opacity: 0}], {duration: 700 + i * 30, easing: 'ease-out', fill: 'both'})
      .finished.catch(() => null).then(() => star.remove());
  }
}

/** An element comes from where another one was: Sam goes from the middle to his strip, and back. */
export function comeFrom(element: HTMLElement, box: DOMRect | null, still: boolean) {
  const own = element.getBoundingClientRect();
  if (still || !box?.width || !own.width) return;
  element.animate([
    {transformOrigin: '0 0', transform: `translate(${box.left - own.left}px, ${box.top - own.top}px) scale(${box.width / own.width})`},
    {transformOrigin: '0 0', transform: 'none'},
  ], {duration: 520, easing: 'cubic-bezier(.3, .9, .3, 1)'});
}
