/** What fills the screen (Engine/Running/Endings.cs decides which one a player sees). */
export type Ending = 'confetti' | 'fireworks' | 'calm';

const PARTY_COLORS = ['#ffd166', '#ff5d73', '#4fe39a', '#58b8ff', '#c28bff', '#ffffff'];

/** The same number every time, so that an ending looks the same on every screen of its size. */
const chance = (n: number) => { const v = Math.sin(n * 91.7 + 4.3) * 43758.5453; return v - Math.floor(v); };

/**
 * v0.59: the end of a game over the whole screen: confetti or fireworks for who won, a calm light for the others. Drawn once
 * and only moved (transform, opacity); every piece goes away by itself when its movement ends.
 * @param card Where the end card is, in front of it: the light comes from there and the rockets go past it.
 * @param done Everything went away by itself.
 * @return Takes away what is still there.
 */
export function playEnding(kind: Ending, layer: HTMLElement, card: DOMRect | null, done: () => void): () => void {
  const wide = layer.clientWidth, high = layer.clientHeight;
  let stopped = false;
  const put = (style: Partial<CSSStyleDeclaration>, frames: Keyframe[], delay: number, duration: number, easing = 'linear') => {
    const el = document.createElement('div');
    Object.assign(el.style, {position: 'absolute', opacity: '0', ...style});
    layer.append(el);
    const away = () => {
      el.remove();
      if (!stopped && !layer.childElementCount) done();
    };
    el.animate(frames, {delay, duration, easing}).finished.then(away, away);
  };
  if (kind === 'calm') {
    put({inset: '0', background: 'radial-gradient(ellipse at 50% 35%, rgba(120, 150, 255, .28), rgba(20, 16, 50, .42) 70%)'},
      [{opacity: 0}, {opacity: 1, offset: .3}, {opacity: 1, offset: .7}, {opacity: 0}], 0, 2600, 'ease-in-out');
  } else {
    rays(put, wide, high, card);
    if (kind === 'confetti') confetti(put, wide, high); else fireworks(put, wide, high, card);
  }
  return () => {
    stopped = true;
    layer.replaceChildren();
  };
}

type Put = (style: Partial<CSSStyleDeclaration>, frames: Keyframe[], delay: number, duration: number, easing?: string) => void;
const px = (n: number) => `${n.toFixed(0)}px`;

/** Rays that turn slowly behind the card. */
function rays(put: Put, wide: number, high: number, card: DOMRect | null) {
  const big = Math.hypot(wide, high) * 1.3;
  const x = card ? card.x + card.width / 2 : wide / 2, y = card ? card.y + card.height / 2 : high * .42;
  put({left: px(x - big / 2), top: px(y - big / 2), width: px(big), height: px(big), borderRadius: '50%',
    background: 'repeating-conic-gradient(rgba(255, 214, 110, .2) 0 11deg, transparent 11deg 24deg)', maskImage: 'radial-gradient(closest-side, #000 25%, transparent)'},
    [{transform: 'rotate(0deg) scale(.6)', opacity: 0}, {transform: 'rotate(18deg) scale(1)', opacity: 1, offset: .16},
      {transform: 'rotate(80deg) scale(1)', opacity: 1, offset: .75}, {transform: 'rotate(108deg) scale(1.05)', opacity: 0}], 0, 4600);
}

/** From both lower corners up, then down over the whole screen; more pieces on a bigger one. */
function confetti(put: Put, wide: number, high: number) {
  const pieces = Math.min(90, Math.round(wide * high / 14000) + 34);
  for (let i = 0; i < pieces; i++) {
    const side = i % 2 ? 1 : -1, size = 8 + chance(i) * 8;
    const reach = wide * (.12 + chance(i + 7) * .8) * side, up = high * (.45 + chance(i + 13) * .55);
    const spin = 360 * (1 + chance(i + 5) * 3) * side, sway = (chance(i + 23) - .5) * 120;
    put({left: px(i % 2 ? -10 : wide + 10), top: px(high * .92), width: px(size), height: px(size * (chance(i + 3) > .5 ? .5 : 1.4)),
      background: PARTY_COLORS[i % PARTY_COLORS.length], borderRadius: chance(i + 9) > .8 ? '50%' : '2px'}, [
      {transform: 'translate(0, 0) rotate(0deg)', opacity: 1, easing: 'cubic-bezier(.1,.7,.4,1)'},
      {transform: `translate(${px(reach * .8)}, ${px(-up)}) rotate(${(spin * .4).toFixed(0)}deg) scaleX(-1)`, opacity: 1, offset: .3, easing: 'cubic-bezier(.4,0,.8,.7)'},
      {transform: `translate(${px(reach + sway)}, ${px(high * .2)}) rotate(${spin.toFixed(0)}deg) scaleX(1)`, opacity: 1},
    ], chance(i + 31) * 900, 2400 + chance(i + 17) * 1300);
  }
}

/** Six rockets, one after the other, each a ring of sparks that sinks, where the card doesn't hide them. */
function fireworks(put: Put, wide: number, high: number, card: DOMRect | null) {
  const small = Math.min(wide, high), low = high > wide ? .76 : .5;
  const spot = (n: number): [number, number] => [wide * (.12 + chance(n + 2) * .76), high * (.12 + chance(n * 3 + 8) * low)];
  const hidden = ([x, y]: [number, number]) => !!card && x > card.left && x < card.right && y > card.top && y < card.bottom;
  for (let n = 0; n < 6; n++) {
    let pick = n;
    while (hidden(spot(pick)) && pick < 60) pick += 6;
    const [x, y] = spot(pick), color = PARTY_COLORS[n % 5];
    const at = n * 480, far = small * (.22 + chance(n) * .1);
    put({left: px(x - 2), top: px(y), width: '4px', height: '26px', borderRadius: '4px', background: `linear-gradient(${color}, transparent)`},
      [{transform: `translateY(${px(high - y)})`, opacity: 1}, {transform: 'none', opacity: 1}], at, 520, 'cubic-bezier(.1,.6,.4,1)');
    for (let i = 0; i < 18; i++) {
      const turn = i / 18 * Math.PI * 2 + n, reach = far * (i % 2 ? .62 : 1) * (.85 + chance(i + n * 9) * .25), dot = Math.max(8, small * (i % 2 ? .014 : .02));
      const to = (part: number, sinks: number) => `translate(${px(Math.cos(turn) * reach * part)}, ${px(Math.sin(turn) * reach * part + sinks)})`;
      put({left: px(x - dot / 2), top: px(y - dot / 2), width: px(dot), height: px(dot), borderRadius: '50%', background: i % 3 ? color : '#fff'}, [
        {transform: 'translate(0, 0) scale(1)', opacity: 1, easing: 'cubic-bezier(.1,.7,.3,1)'},
        {transform: `${to(1, 0)} scale(1)`, opacity: 1, offset: .55}, {transform: `${to(1.08, 46)} scale(.3)`, opacity: 0}], at + 500, 1200);
    }
  }
}
