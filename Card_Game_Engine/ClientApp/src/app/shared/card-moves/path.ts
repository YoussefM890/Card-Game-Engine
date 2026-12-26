/** Where a card is seen on the page: its centre, its size before turning, and its turn in degrees. */
export interface Spot {
  x: number;
  y: number;
  width: number;
  height: number;
  rotate: number;
}

/** A card on its way: its middle, how wide it is and its turn. Held up, it tilts too: its upper edge (rx) or a side (ry) goes back. */
export interface Pose {
  x: number;
  y: number;
  width: number;
  rotate: number;
  rx?: number;
  ry?: number;
}

export type Ease = 'out' | 'in' | 'inOut' | 'steady';

/** A stretch of a card's way: to there (what is left out stays as it is), in so many milliseconds. */
export interface Leg extends Partial<Pose> {
  ms: number;
  ease?: Ease;
  /** Half way it is this many pixels higher, or to the left of its way. */
  rise?: number;
  bow?: number;
  /** Half way it is this much bigger (1.1) and leans over this many degrees more. */
  swell?: number;
  tilt?: number;
  /** Worked out point by point instead (0 to 1): the whole stretch, its end too (near.ts). */
  path?: (t: number) => Pose;
}

const EASES: Record<Ease, (t: number) => number> = {
  out: t => 1 - Math.pow(1 - t, 2.7),
  in: t => t * t,
  inOut: t => t * t * (3 - 2 * t),
  steady: t => t,
};
const CSS_EASES: Record<Ease, string> = {
  out: 'cubic-bezier(.22,.7,.3,1)', in: 'cubic-bezier(.5,0,.9,.6)', inOut: 'cubic-bezier(.4,0,.6,1)', steady: 'linear',
};
/** A bent stretch is drawn as this many short straight ones. */
const BENDS = 10;
/** One that is worked out point by point: a picture every so many milliseconds. */
const POINT_MS = 24;

export const poseOf = (spot: Spot): Pose => ({x: spot.x, y: spot.y, width: spot.width, rotate: spot.rotate});

/** The turn from one angle to another the short way round (a card never spins more than half a turn). */
export function shortTurn(from: number, to: number): number {
  return ((to - from) % 360 + 540) % 360 - 180;
}

export const lengthOf = (legs: Leg[]): number => legs.reduce((sum, leg) => sum + leg.ms, 0);

/** The widest a card gets. */
export const widestOf = (start: Pose, legs: Leg[]): number =>
  Math.max(start.width, ...legs.flatMap(leg => leg.path ? pointsOf(leg).map(t => leg.path!(t).width) : leg.width ?? 0));

/**
 * The CSS transform that puts a card drawn at `drawn` (its style's place and size) into a pose. `tilts`: the way it belongs
 * to tilts somewhere (all its poses are then written the same way, so the browser goes straight from one to the next).
 */
export function transformOf(pose: Pose, drawn: Pose, tilts = false): string {
  if (tilts) {
    return `translate(${round(pose.x - drawn.x)}px, ${round(pose.y - drawn.y)}px) scale(${round(pose.width / drawn.width, 4)}) perspective(${round(drawn.width * 2.3)}px) ` +
      `rotateX(${round(pose.rx ?? 0)}deg) rotateY(${round(pose.ry ?? 0)}deg) rotate(${round(pose.rotate)}deg)`;
  }
  return `translate(${round(pose.x - drawn.x)}px, ${round(pose.y - drawn.y)}px) rotate(${round(pose.rotate)}deg) scale(${round(pose.width / drawn.width)})`;
}

/** A pose on a card's way: when (0 to 1), and how it goes from there to the next one. */
export interface Point {
  offset: number;
  easing: string;
  pose: Pose;
}

const pointsOf = (leg: Leg): number[] => {
  const count = Math.max(1, Math.ceil(leg.ms / POINT_MS));
  return Array.from({length: count}, (_, i) => i / count);
};

/** A card's whole way as keyframes of one animation; `drawn`: where and how big its element was drawn. */
export function keyframesOf(start: Pose, legs: Leg[], drawn: Pose): Keyframe[] {
  const tilts = legs.some(leg => leg.path);
  return posesOf(start, legs).map(({offset, easing, pose}) => ({offset, easing, transform: transformOf(pose, drawn, tilts)}));
}

export function posesOf(start: Pose, legs: Leg[]): Point[] {
  const total = lengthOf(legs) || 1;
  const points: Point[] = [];
  let from = start, passed = 0;
  for (const leg of legs) {
    const to = after(from, leg);
    const ease = leg.ease ?? 'out';
    if (leg.path) {
      points.push(...pointsOf(leg).map(t => ({offset: (passed + leg.ms * t) / total, easing: 'linear', pose: leg.path!(t)})));
    } else if (leg.rise || leg.bow || leg.swell || leg.tilt) {
      const far = Math.hypot(to.x - from.x, to.y - from.y) || 1;
      const side = {x: (to.y - from.y) / far, y: -(to.x - from.x) / far};
      for (let i = 0; i < BENDS; i++) {
        const t = i / BENDS, k = EASES[ease](t), half = Math.sin(k * Math.PI);
        points.push({
          offset: (passed + leg.ms * t) / total, easing: 'linear',
          pose: {
            x: from.x + (to.x - from.x) * k + side.x * (leg.bow ?? 0) * half,
            y: from.y + (to.y - from.y) * k + side.y * (leg.bow ?? 0) * half - (leg.rise ?? 0) * half,
            width: (from.width + (to.width - from.width) * k) * (1 + ((leg.swell ?? 1) - 1) * half),
            rotate: from.rotate + (to.rotate - from.rotate) * k + (leg.tilt ?? 0) * half,
          },
        });
      }
    } else {
      points.push({offset: passed / total, easing: CSS_EASES[ease], pose: from});
    }
    passed += leg.ms;
    from = to;
  }
  points.push({offset: 1, easing: 'linear', pose: from});
  return points;
}

function after(from: Pose, leg: Leg): Pose {
  const to = leg.path?.(1) ?? leg;
  return {
    x: to.x ?? from.x, y: to.y ?? from.y, width: to.width ?? from.width, rotate: from.rotate + shortTurn(from.rotate, to.rotate ?? from.rotate),
    rx: to.rx ?? from.rx, ry: to.ry ?? from.ry,
  };
}

/** Where a card is after all its legs. */
export function endOf(start: Pose, legs: Leg[]): Pose {
  return legs.reduce(after, start);
}

const round = (n: number, digits = 2) => Math.round(n * 10 ** digits) / 10 ** digits;
