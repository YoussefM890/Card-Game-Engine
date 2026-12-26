import {Pose} from './path';
import {BURNT_AT, MOVE_MS} from './timing';

/*
 * v0.56: a card burns away from a corner: a charred, glowing edge goes over it, a warm light goes with it, sparks fly up.
 * Everything here only moves, grows or fades (transform and opacity): that the graphics card does by itself, so it runs
 * smoothly however busy the page is. Nothing that burns is ever drawn anew while it burns: no filter, no moving mask, no
 * film strip (the first fire had them and lagged). Lengths are shares of the card's width.
 */
/** Sparks from one card, and from all that burn together. */
const SPARKS = 9, ALL_SPARKS = 40;

/** How high a card is, for a width of 1. */
const HIGH = 4 / 3;
/** How far the edge is by when: it takes hold slowly, then runs. The rest of the time the light goes out. */
const RUNS: [number, number][] = [[.05, 0], [.14, .09], [.5, .5], [BURNT_AT, 1.09]];
/** The fire is there so long before the first card burns: the page has drawn it by then. */
const READY_MS = 120;
/** The sparks are gone by the time the card has come in elsewhere. */
const OVER = 1 + MOVE_MS.appear / MOVE_MS.burn;

type Paint = string | CanvasGradient;

/**
 * The pictures of the fire, drawn once in the browser (own work, no files): small finished pictures, so that the first card
 * that burns doesn't wait for anything.
 */
function picture(width: number, height: number, sharp: number, draw: (fill: (path: string, paint: Paint) => void, to: CanvasRenderingContext2D) => void): string {
  const canvas = document.createElement('canvas');
  [canvas.width, canvas.height] = [width * sharp, height * sharp];
  const to = canvas.getContext('2d', {willReadFrequently: true})!;
  to.scale(sharp, sharp);
  draw((path, paint) => { to.fillStyle = paint; to.fill(new Path2D(path)); }, to);
  return `url(${canvas.toDataURL()})`;
}

/** The burning edge: so far it reaches over what is left (scorched paper) and past the cut, and to both sides (more than the longest cut). */
const EDGE = {before: .22, past: .11, half: .98};

function burningEdge(): string {
  // (200 = a card's width)
  const long = EDGE.half * 400, wide = (EDGE.before + EDGE.past) * 200, cut = EDGE.past * 200;
  /** A line down the picture that waves, never past the cut on the side of the card. */
  const wave = (x: number, deep: number, seed: number) => Array.from({length: 29}, (_, i) =>
    [x + deep * (Math.sin(i * 1.9 + seed) * .35 + Math.sin(i * .55 + seed * 2) * .65), i * long / 28]);
  const between = (a: number[][], b: number[][]) => `M${[...a, ...b.reverse()].map(point => point.map(n => n.toFixed(1)).join(' ')).join('L')}Z`;
  return picture(wide, long, 1.5, (fill, to) => {
    const scorched = to.createLinearGradient(0, 0, wide, 0);
    scorched.addColorStop(0, 'rgba(107, 52, 16, .85)');
    scorched.addColorStop(1, 'rgba(138, 74, 24, 0)');
    fill(between(wave(cut + 8, 6, 2), [[wide, 0], [wide, long]]), scorched);
    fill(between(wave(cut - 6, 10, 1), wave(cut + 17, 8, 1.7)), '#2b1610');
    fill(between(wave(cut - 10, 10, 1), wave(cut, 9, 1.25)), '#ff7a1a');
    fill(between(wave(cut - 12, 10, 1), wave(cut - 6, 10, 1.12)), '#ffd968');
  });
}

let drawn: { edge: string, glow: string } | null = null;
/** Draws the pictures, the first time only (a few milliseconds). */
const fire = () => drawn ??= {
  edge: burningEdge(),
  glow: picture(64, 64, 1, (_, to) => {
    const light = to.createRadialGradient(32, 32, 0, 32, 32, 32);
    [[0, .5], [.25, .36], [.55, .16], [.8, .04], [1, 0]].forEach(([at, strong]) => light.addColorStop(at, `rgba(255, 130, 40, ${strong})`));
    to.fillStyle = light;
    to.fillRect(0, 0, 64, 64);
  }),
};

/** Draws them in a quiet moment, so that the first card that burns doesn't wait: a table asks for it as it opens. */
export function prepareFire() {
  // (Safari has no requestIdleCallback)
  if (!drawn) (window.requestIdleCallback ?? ((run: () => void) => setTimeout(run, 500)))(() => void fire());
}

/**
 * What may be laid over a whole card (a shade, scorched paper) as styles for it: a card's own shape. A card that has
 * nothing behind it (v0.57, class see-through) is only what is drawn on it: a picture lends its shape, words have none
 * (null: nothing is laid over them, or it would paint a box where there is no card).
 */
export function shapeOf(side: HTMLElement | null): Partial<CSSStyleDeclaration> | null {
  const bare = side?.querySelector<HTMLElement>('.see-through');
  if (!bare) return {borderRadius: '8% / 6%'};
  const picture = bare instanceof HTMLImageElement ? bare : bare.querySelector('img');
  if (!picture?.src) return null;
  const fit = picture.style.objectFit;
  return {
    maskImage: `url("${picture.src}")`, maskRepeat: 'no-repeat', maskPosition: 'center',
    maskSize: fit === 'fill' ? '100% 100%' : fit === 'cover' ? 'cover' : 'contain',
  };
}

const box = (style: Partial<CSSStyleDeclaration>, parent: HTMLElement) => {
  const el = document.createElement('div');
  Object.assign(el.style, {position: 'absolute', pointerEvents: 'none', ...style});
  parent.append(el);
  return el;
};
const px = (n: number) => `${n.toFixed(2)}px`;

/**
 * Burns what lies in `body` (the sides of the card, which fills `card`); `shown`: the side it shows by then. `nth` of `of`:
 * so many cards burn together, and they don't all burn the same way. `first`: when the first of them catches fire.
 */
export function burn(card: HTMLElement, body: HTMLElement, shown: HTMLElement | null, timing: { duration: number, delay: number }, at: Pose, nth: number, of: number, first = 0): Animation[] {
  const {duration: ms, delay} = timing, w = at.width, h = w * HIGH, {edge, glow} = fire(), all: Animation[] = [];
  // Everything on one card starts and ends together: whenever an animation starts or ends the page has to draw, and thirteen
  // cards with their own sparks would keep it busy. So all times are offsets in one long one
  const whole: KeyframeAnimationOptions = {delay, duration: ms * OVER, fill: 'both'};
  /** They all run on the clock of this one, also those that come later. */
  const clock = card.animate([], whole);
  const play = (el: HTMLElement, frames: Keyframe[]) => {
    const last = frames[frames.length - 1];
    const run = el.animate([...frames.map(frame => ({...frame, offset: frame.offset! / OVER})), ...(last.offset! < OVER ? [{...last, offset: 1}] : [])], whole);
    if (clock.startTime !== null) run.startTime = clock.startTime;
    all.push(run);
  };
  const by = (k: number) => (nth * 37 + k * 53 + 11) % 100 / 100;
  const shape = shapeOf(shown);

  // From a lower corner to the one across, a little steeper or flatter each time
  const left = [true, true, false, false, true, false, true, false][nth % 8], angle = (47 + by(3) * 13) * Math.PI / 180;
  const cos = Math.cos(angle), sin = Math.sin(angle), far = cos + HIGH * sin;
  /** The two ends of the edge once it is `d` from the corner: measured from there, x along the bottom, y up. */
  const ends = (d: number) => {
    const x = Math.min(1, d / cos), y = Math.min(HIGH, d / sin);
    return [{x, y: (d - x * cos) / sin}, {x: (d - y * sin) / cos, y}];
  };
  const place = (p: { x: number, y: number }) => ({x: (left ? p.x : 1 - p.x) * w, y: h - p.y * w});
  // Between two of these moments every point of the edge goes straight on, so the graphics card needs no others
  // (it comes from outside: a card that waits to burn has no brown corner yet)
  const runs: [number, number][] = [[0, -EDGE.before - .02], ...RUNS.map(([at, share]): [number, number] => [at, share * far])];
  const when = (d: number) => {
    const i = runs.findIndex(([, to]) => to >= d), [a, from] = runs[i - 1], [b, to] = runs[i];
    return a + (b - a) * (d - from) / (to - from);
  };
  const moments = [...runs, ...[cos, HIGH * sin].map((d): [number, number] => [when(d), d])].sort((a, b) => a[0] - b[0]);

  const catches = () => {
    // What is left of the card: a window that moves over it, while the card in it moves back and so stays where it is
    const sides = Array.from(body.children) as HTMLElement[];
    sides.forEach(side => side.style.filter = '');
    if (shape && !shape.maskImage) {
      const shadow = box({inset: '3%', borderRadius: '8% / 6%', boxShadow: `0 ${px(w * .05)} ${px(w * .09)} rgba(0, 0, 0, .45)`}, body);
      play(shadow, [{opacity: 1, offset: 0}, {opacity: 0, offset: .38}]);
    }
    const cut = box({inset: '0', ...shape, ...(shape && !shape.maskImage && {overflow: 'hidden'})}, body);
    const turn = left ? -angle : angle - Math.PI, away = w * 2.4, corner = place({x: 0, y: 0});
    const along = (d: number) => ({x: (left ? cos : -cos) * d * w, y: -sin * d * w});
    const front = box({left: px(corner.x), top: px(corner.y), width: '0', height: '0', transformOrigin: '0 0'}, cut);
    const window = box({left: '0', top: px(-away), width: px(away), height: px(away * 2), overflow: 'hidden'}, front);
    const still = box({left: '0', top: px(away), width: '0', height: '0', transformOrigin: '0 0'}, window);
    const held = box({left: px(-corner.x), top: px(-corner.y), width: px(w), height: px(h)}, still);
    held.append(...sides);
    const steps = (frame: (x: number, y: number) => string) => runs.map(([offset, d]) => { const {x, y} = along(d); return {offset, transform: frame(x, y)}; });
    play(front, steps((x, y) => `translate(${px(x)}, ${px(y)}) rotate(${turn.toFixed(4)}rad)`));
    play(still, steps((x, y) => `rotate(${(-turn).toFixed(4)}rad) translate(${px(-x)}, ${px(-y)})`));
    if (shape) box({left: px(-EDGE.past * w), top: px(-EDGE.half * w), width: px((EDGE.before + EDGE.past) * w), height: px(EDGE.half * 2 * w), backgroundImage: edge, backgroundSize: '100% 100%'}, front);

    // The light goes with the middle of the edge, stronger the longer the edge is
    const glowing = box({left: px(-w * .95), top: px(-w * 1.05), width: px(w * 1.9), height: px(w * 1.9), backgroundImage: glow, backgroundSize: '100% 100%', opacity: '0', zIndex: '-1'}, card);
    const lit = moments.map(([offset, d]) => {
      const [a, b] = ends(Math.min(Math.max(d, 0), far)), {x, y} = place({x: (a.x + b.x) / 2, y: (a.y + b.y) / 2});
      return {offset, transform: `translate(${px(x)}, ${px(y)})`, opacity: offset === 0 ? 0 : Math.min(1, .45 + Math.hypot(a.x - b.x, a.y - b.y) * .5)};
    });
    play(glowing, [...lit, {...lit[lit.length - 1], offset: .95, opacity: 0}]);

    const sparks = Math.max(2, Math.min(SPARKS, Math.round(ALL_SPARKS / of)));
    for (let i = 0; i < sparks; i++) {
      const at = .08 + (i + by(i)) / sparks * .72, [a, b] = ends(Math.min(far, far * at * 1.1)), share = by(i * 3 + 1);
      const from = place({x: a.x + (b.x - a.x) * share, y: a.y + (b.y - a.y) * share}), size = w * (.035 + by(i * 5) * .03), sway = (by(i * 7 + 2) - .5) * w * .7, up = w * (.7 + by(i * 2) * .7);
      const spark = box({left: px(from.x), top: px(from.y), width: px(size), height: px(size), borderRadius: '50%', background: i % 3 === 1 ? '#ff8a24' : '#ffd257', opacity: '0'}, card);
      const flies = Math.min(.42 + by(i * 11) * .2, OVER - at - .01);
      play(spark, [
        {offset: 0, transform: 'none', opacity: 0}, {offset: at, transform: 'none', opacity: 0}, {offset: at + .01, transform: 'none', opacity: 1},
        {offset: at + flies * .45, transform: `translate(${px(sway)}, ${px(-up * .45)}) scale(1.1)`, opacity: 1},
        {offset: at + flies, transform: `translate(${px(sway * .55)}, ${px(-up)}) scale(.3)`, opacity: 0},
      ]);
    }
  };
  // Everything of the fire comes only as the first card is about to catch fire, for all cards of the step at once: until
  // then a card is one picture, not ten (thirteen big ones on their way up missed every fifth picture with them)
  const wait = first - READY_MS;
  if (wait <= 0) {
    catches();
    return [clock, ...all];
  }
  const until = card.animate([], {duration: wait});
  until.finished.then(() => card.isConnected && catches(), () => undefined);
  return [clock, until];
}
