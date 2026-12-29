import {ShownValue} from "./model";
import {HEIGHT, LookAt, WHOLE, WIDTH, Wash} from "./look";
import {Change, TRAVELS} from "./changes";
import {EFFECTS, EffectFrame, Moved} from "./effects";
import {DARK, Drawn, PALE, clamp, drawShapes, group, path, short, written} from "./shapes";
import {ReadyShow, Spot, isThere, lookAt, sideOfNormal, spotOf, standing} from "./settings";
import {SpeedWatch} from "./speed";
import {CardStates} from "./card-states";

/** Below this many pixels a card shows its first two values, bigger, and bars without a number. */
export const SMALL_CARD = 45;
const ON_SMALL = 2;

const GOOD = '#6df0c9', BAD = '#ff5a6e';

/** A change being seen. */
interface Playing {
  time: number;
  length: number;
  change: Change;
  travel: string;
  effects: string[];
}

interface OneValue {
  show: ReadyShow;
  value: ShownValue;
  playing: Playing | null;
  spot: Spot;
  /** How it is drawn while it doesn't change: the same shapes are used again for every picture. */
  still?: {at: LookAt, drawn: Drawn[], small: boolean};
}

let drawings = 0;

/** Where nothing has been drawn yet. */
const NOWHERE: Spot = {...WHOLE, scale: 1};
/** The effect every device can draw: how much it changed. */
const LIGHT = 'float';
/** A card is moved this much of what its value would be: it is that much bigger. */
const CARD_SWELLS = 0.3;

/** Where something is while it changes, with everything that moves it at once. */
class Moving {
  x = 0;
  y = 0;
  wide = 1;
  tall = 1;
  turn = 0;
  opacity = 1;

  add(move: Moved | undefined) {
    if (!move) return;
    this.x += move.x ?? 0;
    this.y += move.y ?? 0;
    this.turn += move.turn ?? 0;
    this.wide *= (move.scale ?? 1) * (move.wide ?? 1) * (move.flat ?? 1);
    this.tall *= (move.scale ?? 1) * (move.tall ?? 1);
    this.opacity *= move.opacity ?? 1;
  }

  scaled(by: number): string {
    return this.wide === this.tall ? short(by * this.wide) + '' : `${short(by * this.wide)} ${short(by * this.tall)}`;
  }
}

/**
 * The values of one card, drawn in an SVG laid over its picture (the picture itself is never drawn again). It is only
 * drawn when something changes; while a change plays, once for every picture on the screen. What leaves the card (a
 * floating number) is drawn in a layer over the table, because a card cuts off what hangs over it.
 */
export class CardValues {
  private readonly id = `cv${++drawings}-`;
  private all: OneValue[] = [];
  private small = false;
  private outside: SVGSVGElement | null = null;
  /** What changes the colors of the picture lies between it and the values, by how it does that. */
  private washes = new Map<Wash['blend'], SVGSVGElement>();
  private moved = false;
  /** Everything it shows, its states too. */
  private shown: { show: ReadyShow, value: ShownValue }[] = [];
  private readonly states: CardStates;
  /** (kept: the drawing leaves the card before it is ended) */
  private readonly card: HTMLElement | null;

  constructor(private svg: SVGSVGElement) {
    this.card = svg.parentElement;
    this.states = new CardStates(svg);
    drawingOf.set(svg, this);
    svg.setAttribute('viewBox', `0 0 ${WIDTH} ${short(HEIGHT)}`);
    svg.classList.add('drawn-values');
  }

  /** What each value shows now, or is on its way to. */
  get now(): ShownValue[] {
    return this.shown.map(one => one.value);
  }

  /** How its values look, as they are shown now. */
  get looks(): ReadyShow[] {
    return this.shown.map(one => one.show);
  }

  /** What there is to show; those that are states come or go. Gives the values that are drawn. */
  private take(shows: ReadyShow[], values: ShownValue[], slower: number | null) {
    this.shown = shows.flatMap(show => {
      const value = values.find(v => v.id === show.id);
      return value && isThere(value) ? [{show, value}] : [];
    });
    this.states.show(this.shown.filter(one => one.show.look.state), slower);
    return this.shown.filter(one => !one.show.look.state);
  }

  /** Shows these values at once. */
  set(shows: ReadyShow[], values: ShownValue[]) {
    this.stop();
    this.all = this.take(shows, values, null).map(({show, value}) => ({show, value, playing: null, spot: NOWHERE}));
    this.draw();
  }

  /**
   * Shows these values, playing the change from what it shows now. Whatever plays already goes on from where it is. Says
   * whether one of them is another one now.
   */
  play(shows: ReadyShow[], values: ShownValue[], slower = 1): boolean {
    const before = new Map(this.all.map(one => [one.show.id, one])), changes = (old: ShownValue, now: ShownValue) => old.number !== now.number || old.text !== now.text;
    const other = values.some(now => isThere(now) && before.has(now.id) && changes(before.get(now.id)!.value, now));
    // (v0.59: the card is held up before the eyes: the change is seen there)
    if (this.svg.closest('.held-up')) {
      this.set(shows, values);
      return other;
    }
    this.all = this.take(shows, values, slower).map(({show, value}): OneValue => {
      const old = before.get(show.id);
      if (!old) return {show, value, playing: null, spot: NOWHERE};
      const pace = slower * (show.pace ?? 1), playing = !changes(old.value, value) ? old.playing : pace ? this.start(show, old, value, pace) : null;
      return {show, value, playing, spot: old.spot};
    });
    // (v0.61: when nobody waits for a change, the next one can come before it ended, again and again)
    if (this.all.some(one => one.playing && one.playing !== before.get(one.show.id)?.playing)) this.placeAgain();
    this.draw();
    if (this.playing) run(this);
    return other;
  }

  get playing(): boolean {
    return this.all.some(one => one.playing);
  }

  /** Ends what plays: every value stands as it ends. */
  finish() {
    if (!this.playing) return;
    this.all.forEach(one => one.playing = null);
    this.stop();
    this.draw();
  }

  /** The card is this many pixels wide now. */
  size(width: number) {
    this.placeAgain();
    const small = width > 0 && width < SMALL_CARD;
    if (small === this.small) return;
    this.small = small;
    this.draw();
  }

  destroy() {
    this.stop();
    this.washes.forEach(wash => wash.remove());
    this.washes.clear();
    this.states.clear();
    this.frame(0);
    this.shown = this.all = [];
  }

  private stop() {
    active.delete(this);
    this.outside?.remove();
    this.outside = null;
    this.moveCard(null, []);
    closeLayer();
  }

  private start(show: ReadyShow, old: OneValue, value: ShownValue, slower: number): Playing {
    const {settings} = show;
    const from = old.value.number ?? 0, to = value.number ?? 0;
    const by = old.value.number === null || value.number === null || value.text ? 0 : to - from;
    const up = to > from;
    const good = settings.higher === 'neither' || to === from ? null : up === (settings.higher === 'good');
    // How big a change it is: a part of full, or of the bigger of the two numbers
    const whole = Math.max(1, (value.full ?? 0) - (value.empty ?? 0) || Math.max(Math.abs(from), Math.abs(to)));
    const {spot} = old;
    return {
      time: 0, length: Math.max(1, settings.duration * slower), travel: settings.travel,
      effects: to === from ? ['pop'] : up ? settings.up : settings.down,
      change: {
        from, to, by, was: old.value.text ?? written(from), is: value.text ?? written(to),
        least: Math.min(value.empty ?? 0, from, to), most: Math.max(value.full ?? 0, from, to), force: (0.65 + 1.1 * Math.min(1, Math.abs(to - from) / whole)) * settings.force,
        color: good === null ? PALE : good ? GOOD : BAD, x: spot.x, y: spot.y, w: spot.w, h: spot.h,
      },
    };
  }

  /** A moment later; false once everything has ended. */
  tick(ms: number): boolean {
    for (const one of this.all) {
      const {playing} = one;
      if (!playing) continue;
      playing.time += ms;
      const longest = Math.max(1, ...playing.effects.map(id => EFFECTS[id].long ?? 1));
      if (playing.time >= playing.length * longest) one.playing = null;
    }
    this.draw();
    if (this.playing) return true;
    this.stop();
    return false;
  }

  private draw() {
    const whole: Drawn[] = [], under: Drawn[] = [], values: Drawn[] = [], over: Drawn[] = [], outside: Drawn[] = [];
    const washes = new Map<Wash['blend'], Drawn[]>(), card = new Moving(), holes: NonNullable<EffectFrame['holes']> = [];
    let frame = 0;
    (this.small ? this.all.slice(0, ON_SMALL) : this.all).forEach((one, i) => {
      const {show, value, playing} = one;
      const p = playing ? clamp(playing.time / playing.length) : 1;
      const changing = playing && p < 1 ? TRAVELS[playing.travel].at(playing.change, p) : null;
      if (!changing && one.still?.small !== this.small) {
        const at = lookAt(show, value, standing(value), this.small, this.id + i);
        one.still = {at, drawn: show.look.draw(at), small: this.small};
      }
      const at = changing ? lookAt(show, value, changing, this.small, this.id + i) : one.still!.at;
      const move = new Moving();
      for (const id of playing?.effects ?? []) {
        const long = playing!.length * (EFFECTS[id].long ?? 1);
        if (playing!.time >= long || (speed.pace === 'light' && id !== LIGHT)) continue;
        const frame = EFFECTS[id].at(playing!.change, playing!.time / long);
        move.add(frame.move);
        card.add(frame.card);
        under.push(...frame.under ?? []);
        over.push(...frame.over ?? []);
        outside.push(...frame.outside ?? []);
        holes.push(...frame.holes ?? []);
      }
      const low = show.settings.blink && at.level <= 0.3 && at.level > 0 ? 'low' : null;
      const drawn = changing ? show.look.draw(at) : one.still!.drawn, opacity = move.opacity < 1 ? short(move.opacity) : null;
      const spot = one.spot = spotOf(show, at, this.small);
      const wash = show.look.wash?.(at);
      if (wash) washes.set(wash.blend, [...washes.get(wash.blend) ?? [], ...wash.shapes]);
      frame = Math.max(frame, show.look.frame?.(at) ?? 0);
      if (show.look.whole) {
        if (show.look.middle) {
          // One in a corner or at a side holds on to it: it would leave the card if it swelled around its middle
          const [x, y] = show.look.places ? [[at.sideX, WIDTH, spot.x], [at.sideY, HEIGHT, spot.y]].map(([side, end, middle]) => side < 0 ? 0 : side ? end : middle) : [spot.x, spot.y];
          whole.push(group(drawn, {
            class: low, opacity, transform: `translate(${short(x + move.x)} ${short(y + move.y)}) rotate(${short(move.turn)}) scale(${move.scaled(1)}) translate(${short(-x)} ${short(-y)})`,
          }));
        } else {
          // The card itself is the value: it is the card that shakes and swells, less than a small number would
          whole.push(group(drawn, {class: low, opacity}));
          const swell = (by: number) => by < 1 && move.wide !== move.tall && move.tall === 1 ? by : 1 + (by - 1) * CARD_SWELLS;
          card.add({x: move.x, y: move.y, turn: move.turn, wide: swell(move.wide), tall: swell(move.tall)});
        }
        return;
      }
      const away = this.small ? 0 : sideOfNormal(show.settings, value);
      // Above or below normal, told without any color: a small arrow on the side where there is room
      const arrow = away ? path('M-4 3.4L0-3.6L4 3.4Z', {
        transform: `translate(0 ${short((spot.y < HEIGHT * 0.4 ? 1 : -1) * (spot.h / spot.scale / 2 + 4.5))}) ${away < 0 ? 'rotate(180)' : ''}`,
        fill: PALE, stroke: DARK, 'stroke-width': 1.8, 'paint-order': 'stroke',
      }) : null;
      values.push(group([group([...drawn, arrow], {class: low})], {
        'data-value': show.id, opacity,
        transform: `translate(${short(spot.x + move.x)} ${short(spot.y + move.y)}) rotate(${short(move.turn)}) scale(${move.scaled(spot.scale)})`,
      }));
    });
    this.wash(washes);
    drawShapes(this.svg, [group(whole), group(under), group(values), group(over)]);
    if (outside.length) this.over();
    if (this.outside) drawShapes(this.outside, outside);
    this.moveCard(card, holes);
    this.frame(frame);
  }

  /** v0.61: the picture makes room for a frame this thick (.framed in _table.scss); 0: it fills the card. */
  private frame(thick: number) {
    if (!this.card || !thick && !this.card.classList.contains('framed')) return;
    this.card.classList.toggle('framed', thick > 0);
    this.card.style.setProperty('--frame', `${short(thick)}`);
  }

  /** What changes the colors of the picture. A drawing only blends with what lies under it as a whole, so each way has one of its own. */
  private wash(washes: Map<Wash['blend'], Drawn[]>) {
    for (const [blend, svg] of this.washes) {
      if (washes.has(blend)) continue;
      svg.remove();
      this.washes.delete(blend);
    }
    for (const [blend, shapes] of washes) {
      let svg = this.washes.get(blend);
      if (!svg) {
        svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
        svg.setAttribute('viewBox', `0 0 ${WIDTH} ${short(HEIGHT)}`);
        svg.setAttribute('class', 'drawn-values');
        svg.style.mixBlendMode = blend;
        this.washes.set(blend, svg);
      }
      if (svg.nextElementSibling !== this.svg && this.svg.parentElement && !svg.parentElement) this.svg.before(svg);
      drawShapes(svg, shapes);
    }
  }

  /** Moves the card itself, and makes holes in it; null: it lies as it always does. */
  private moveCard(at: Moving | null, holes: { x: number, y: number, r: number }[]) {
    const card = this.svg.parentElement;
    const still = !at || !holes.length && !at.x && !at.y && !at.turn && at.wide === 1 && at.tall === 1;
    // (v0.59: one that lies sideways stays so while it shakes)
    const {turn, size} = at && this.states.lies || {turn: 0, size: 1};
    if (!card || still && !this.moved) return;
    this.moved = !still;
    // All of it in parts of the card: asking how wide it is would lay the whole page out again, for every card and picture
    const tall = (v: number) => short(v / HEIGHT * 100);
    Object.assign(card.style, still ? {translate: '', rotate: '', scale: '', maskImage: '', maskComposite: ''} : {
      translate: `${short(at.x)}% ${tall(at.y)}%`, rotate: `${short(at.turn + turn)}deg`, scale: at.scaled(size),
      maskImage: holes.map(({x, y, r}) => `radial-gradient(${short(r)}% ${tall(r)}% at ${short(x)}% ${tall(y)}%, #0000 97%, #000)`).join(', '),
      maskComposite: holes.length ? 'intersect' : '',
    } as Partial<CSSStyleDeclaration>);
  }

  /** The card may lie elsewhere by now (a phone was turned): what is drawn over the table is placed anew with the next picture. */
  private placeAgain() {
    this.outside?.remove();
    this.outside = null;
  }

  /** The drawing over the table, as big as the card and where the card lies now. */
  private over() {
    const card = this.svg.parentElement;
    if (this.outside || !card) return;
    const r = card.getBoundingClientRect();
    const host = card.closest<HTMLElement>('[data-values-over]') ?? layer();
    const from = host.getBoundingClientRect();
    const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    svg.setAttribute('viewBox', `0 0 ${WIDTH} ${short(HEIGHT)}`);
    svg.setAttribute('class', 'drawn-values outside');
    // A card in a fan lies turned: its box on the page is bigger than the card, its middle is the same. (One that is held
    // up is drawn big and scaled down: its box is right.)
    const {width, height} = card.closest('.air-card') ? r : {width: card.offsetWidth, height: card.offsetHeight};
    Object.assign(svg.style, {
      left: `${r.left + r.width / 2 - width / 2 - from.left}px`, top: `${r.top + r.height / 2 - height / 2 - from.top}px`,
      width: `${width}px`, height: `${height}px`,
    } as Partial<CSSStyleDeclaration>);
    host.appendChild(svg);
    this.outside = svg;
  }
}

/** Which drawing an svg is drawn by. */
const drawingOf = new WeakMap<Element, CardValues>();
const DRAWN = '.drawn-values, .card-state';

/**
 * v0.59: a copy of a card as it is once its values have changed. (While they change, a plain copy would keep a number
 * nobody ever had.)
 */
export function settledCopy(card: HTMLElement, width: number): HTMLElement {
  const copy = card.cloneNode(true) as HTMLElement, drawing = [...card.querySelectorAll('svg.drawn-values')].map(svg => drawingOf.get(svg)).find(one => one);
  copy.style.maskImage = '';
  if (drawing?.playing) {
    copy.querySelectorAll(DRAWN).forEach(el => el.remove());
    drawValuesOn(copy, drawing.looks, drawing.now, width);
  }
  return copy;
}

/** v0.59: draws the values of a card on a picture of it that has them already, so that they can change on the picture too. */
export function ownValuesOn(picture: HTMLElement, shows: ReadyShow[], values: ShownValue[], width: number): CardValues {
  picture.querySelectorAll(DRAWN).forEach(el => el.remove());
  return drawValuesOn(picture, shows, values, width);
}

/** Draws the values of a card as they stand on a picture of it (a card in the air). */
export function drawValuesOn(picture: HTMLElement, shows: ReadyShow[], values: ShownValue[], width: number): CardValues {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  picture.appendChild(svg);
  const drawing = new CardValues(svg);
  drawing.size(width);
  drawing.set(shows, values);
  return drawing;
}

let copies = 0;

/**
 * A copy of a drawn card gets ids of its own. The browser looks an id up in the whole page and takes the first: the card
 * the copy was made of, and what a hidden card clips is not drawn at all (a flying heart would lose its red).
 */
export function ownIds(copy: HTMLElement) {
  const own = `copy${++copies}-`;
  copy.querySelectorAll('[id]').forEach(el => el.id = own + el.id);
  copy.querySelectorAll('[clip-path]').forEach(el => el.setAttribute('clip-path', el.getAttribute('clip-path')!.replace('url(#', `url(#${own}`)));
}

// ---- the layer over the page

let over: HTMLElement | null = null;

function layer(): HTMLElement {
  if (!over) {
    over = document.createElement('div');
    over.className = 'drawn-values-layer';
    document.body.appendChild(over);
  }
  return over;
}

function closeLayer() {
  if (over && !over.childElementCount) {
    over.remove();
    over = null;
  }
}

// ---- one clock for all of them

const active = new Set<CardValues>();
const speed = new SpeedWatch();
let last = 0, frame = 0, skipped = false;

function run(drawing: CardValues) {
  active.add(drawing);
  if (frame) return;
  last = 0;
  speed.start();
  frame = requestAnimationFrame(tick);
}

function tick(now: number) {
  frame = requestAnimationFrame(tick);
  // The first picture says nothing about how long one takes
  if (!last) last = now;
  if (speed.pace === 'half' && !skipped && now > last) {
    skipped = true;
    return;
  }
  // After a hidden tab or a long stop it goes on where it was, not at the end
  const ms = Math.min(50, now - last);
  if (now > last) speed.picture((now - last) / (skipped ? 2 : 1));
  last = now;
  skipped = false;
  for (const drawing of [...active]) drawing.tick(ms);
  if (active.size) return;
  cancelAnimationFrame(frame);
  frame = 0;
}
