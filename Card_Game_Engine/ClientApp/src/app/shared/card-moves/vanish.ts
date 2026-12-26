import {burn} from './fire';
import {LEAVES} from './looks';
import type {Act} from './moves';
import {Pose} from './path';
import {BREAKS_AT} from './timing';

/**
 * How a card goes where it does not slide off: it fades, burns up or breaks. `card` is where it is drawn, `body` holds
 * its sides, `shown` is the one it shows by then.
 */
export function vanish(card: HTMLElement, body: HTMLElement, shown: HTMLElement, how: NonNullable<Act['vanish']>, timing: { duration: number, delay: number }, drawn: Pose): Animation[] {
  const whole: KeyframeAnimationOptions = {...timing, fill: 'forwards'}, {look} = how;
  if (look === LEAVES.burns) return burn(card, body, shown, timing, drawn, how.nth ?? 0, how.of ?? 1, timing.delay - (how.after ?? 0) * timing.duration / how.ms);
  if (look === LEAVES.shatters) return shatter(body, shown, whole, drawn);
  return [body.animate([{opacity: 1, transform: 'none'}, {opacity: 0, transform: `translateY(${drawn.width * .08}px) scale(.88)`}], {...whole, easing: 'ease-in'})];
}

/** The pieces a card breaks into, as shapes over it (percent). They meet at a point a little off the middle. */
const CRACKS: number[][][] = (() => {
  const rim = [[0, 0], [38, 0], [72, 0], [100, 0], [100, 34], [100, 68], [100, 100], [60, 100], [26, 100], [0, 100], [0, 62], [0, 28]];
  const heart = [54, 45];
  return rim.map((point, i) => [point, rim[(i + 1) % rim.length], heart]);
})();

/** The card trembles, then flies apart. */
function shatter(body: HTMLElement, shown: HTMLElement, timing: KeyframeAnimationOptions, drawn: Pose): Animation[] {
  const ms = timing.duration as number, delay = timing.delay ?? 0;
  const whole = document.createElement('div');
  Object.assign(whole.style, {position: 'absolute', inset: '0'} as Partial<CSSStyleDeclaration>);
  whole.append(...Array.from(body.children));
  body.append(whole);
  const side = Array.from(whole.children).indexOf(shown);
  const crack = BREAKS_AT;
  const px = drawn.width * .04;
  const all = [
    whole.animate([0, -1, 1, -1, 1, 0].map(x => ({transform: `translateX(${x * px}px)`})), {duration: ms * crack, delay}),
    whole.animate([{opacity: 1}, {opacity: 0}], {duration: 1, delay: delay + ms * crack, fill: 'forwards'}),
  ];
  for (const [i, shape] of CRACKS.entries()) {
    const piece = whole.cloneNode(true) as HTMLElement;
    // (a copy knows nothing of the turn that brought the other side up)
    Array.from(piece.children).forEach((one, nth) => (one as HTMLElement).style.opacity = nth === side ? '1' : '0');
    const middle = [0, 1].map(axis => shape.reduce((sum, point) => sum + point[axis], 0) / 3 - 50);
    const far = 1 + (i * 5 % 4) * .22, spin = (i % 2 ? 1 : -1) * (40 + i * 23 % 70);
    Object.assign(piece.style, {clipPath: `polygon(${shape.map(([x, y]) => `${x}% ${y}%`).join(', ')})`, opacity: '0', transformOrigin: `${middle[0] + 50}% ${middle[1] + 50}%`});
    body.append(piece);
    const x = middle[0] / 100 * drawn.width * 1.5 * far, y = middle[1] / 100 * drawn.width * 1.7 * far;
    all.push(piece.animate([
      {transform: 'none', opacity: 1, easing: 'cubic-bezier(.1,.6,.4,1)'},
      {transform: `translate(${x}px, ${y}px) rotate(${spin * .7}deg)`, opacity: 1, offset: .55, easing: 'ease-in'},
      {transform: `translate(${x * 1.2}px, ${y * 1.1 + drawn.width * .5}px) rotate(${spin}deg) scale(.8)`, opacity: 0},
    ], {duration: ms * (1 - crack), delay: delay + ms * crack, fill: 'forwards'}));
  }
  return all;
}
