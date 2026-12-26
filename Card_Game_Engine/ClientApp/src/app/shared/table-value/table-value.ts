import {LookAt} from "../card-values/look";
import {ShownValue} from "../card-values/model";
import {ReadyShow, lookAt, readyShow, standing} from "../card-values/settings";
import {drawShapes, group} from "../card-values/shapes";

/*
 * v0.60: a value drawn on the table instead of on a card, in the looks a card's values have (shared/card-values). It
 * knows nothing of what the value is: a timer today, any number a game wants to show on its table later. Where it
 * stands is another matter (table-spot.component.ts).
 */

/** How it looks; what is left out comes from the look itself. */
export interface TableLook {
  look?: string | null;
  colors?: string[] | null;
  shape?: string | null;
  icon?: string | null;
}

/** What it shows now: so much of full, written like this, all in one color where something is up. */
export interface TableValue {
  n: number;
  full: number;
  text: string;
  color?: string | null;
}

/** The looks for a value on the table: those that aren't about the card they are on, and don't compare with a usual value. */
export const TABLE_LOOKS = [
  'number', 'badge', 'pill', 'fraction', 'flag', 'flap', 'digital', 'bar', 'sidebar', 'thermometer', 'cells', 'rising', 'ring', 'dial', 'pie', 'liquid',
  'battery', 'clip', 'fuse', 'hourglass', 'moon', 'candle', 'plant', 'icons', 'dots', 'coins', 'tally', 'dice', 'petals', 'orbit', 'beads',
];

export const readyLook = (look: TableLook, usual: string): ReadyShow => readyShow({
  show: {
    id: 0, value: '', look: look.look && TABLE_LOOKS.includes(look.look) ? look.look : usual,
    ...look.colors ? {colors: look.colors as [string, string, string], colorMode: 'blend'} : {},
    ...look.shape ? {shape: look.shape} : {}, ...look.icon ? {icon: look.icon} : {},
  }, name: '',
});

/** Its size as the look draws it, and at what it is drawn. */
interface Drawing {
  at: LookAt;
  w: number;
  h: number;
}

function drawing(show: ReadyShow, value: TableValue, id: string): Drawing {
  const shown: ShownValue = {id: 0, number: value.n, text: value.text, normal: null, full: value.full, empty: 0};
  const colored = value.color ? {...show, settings: {...show.settings, colors: [value.color, value.color, value.color] as [string, string, string], colorMode: 'one' as const}} : show;
  const at = lookAt(colored, shown, standing(shown), false, id);
  const [w, h] = [show.look.w, show.look.h].map(side => Math.max(1, typeof side === 'function' ? side(at) : side));
  return {at, w, h};
}

/** The pale edge of a look reaches this far past its size. */
const EDGE = 2;

/** The pictures of a value now and when it was full, and what fits both in this room. */
function fitted(show: ReadyShow, value: TableValue, room: { w: number, h: number }, full: string, id: string) {
  const now = drawing(show, value, id), widest = drawing(show, {...value, n: value.full, text: full}, id);
  const w = Math.max(now.w, widest.w) + EDGE * 2, h = Math.max(now.h, widest.h) + EDGE * 2;
  return {at: now.at, w, h, scale: Math.min(room.w / w, room.h / h)};
}

/** How big (px) a full value is drawn in this room. */
export function sizeOfTableValue(show: ReadyShow, value: TableValue, room: { w: number, h: number }, id: string): { w: number, h: number } {
  const {w, h, scale} = fitted(show, value, room, value.text, id);
  return {w: w * scale, h: h * scale};
}

/**
 * Draws a value into its picture, as big as fits `room` (px). As wide as it was when full, so a clock that goes from 1:00
 * to 59 doesn't jump. `turned`: a quarter to the right, `room` is still its own width and height.
 */
export function drawTableValue(svg: SVGSVGElement, show: ReadyShow, value: TableValue, room: { w: number, h: number }, full: string, id: string, turned = false) {
  const {at, w, h, scale} = fitted(show, value, room, full, id);
  const [across, down] = turned ? [h, w] : [w, h];
  const size = [`${-across / 2} ${-down / 2} ${across} ${down}`, `${Math.round(across * scale)}`, `${Math.round(down * scale)}`];
  if (svg.getAttribute('viewBox') !== size[0]) svg.setAttribute('viewBox', size[0]);
  if (svg.getAttribute('width') !== size[1]) svg.setAttribute('width', size[1]);
  if (svg.getAttribute('height') !== size[2]) svg.setAttribute('height', size[2]);
  const shapes = show.look.draw(at);
  drawShapes(svg, turned ? [group(shapes, {transform: 'rotate(90)'})] : shapes);
}
