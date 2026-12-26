import {shapeOf} from './fire';
import {Act, FLYING} from './moves';
import {groundOf, shadeOf} from './near';
import {keyframesOf, lengthOf, Pose, posesOf, transformOf} from './path';
import {vanish} from './vanish';

/** Between the cards that wait and those that fly: the shadows of cards held up (the dark under them: marks.ts). */
const SHADOWS = 160;

/**
 * A card drawn in the layer over the page: `el` moves, `body` turns over in it, its sides lie in `body`. What a side
 * draws has no box of its own: the shadow follows what is drawn, so a card without a background throws no square.
 */
export class AirCard {
  readonly el = document.createElement('div');
  private body = document.createElement('div');
  /** Held up before the eyes: its shadow, below on the table. */
  private ground: HTMLElement | null = null;
  /** Where and how big `el` is drawn; every pose is a transform of that. */
  readonly drawn: Pose;
  /** It has turned over: `other` is the side it shows. */
  private turned = false;

  /**
   * `biggest`: the widest it gets on its way, so it is drawn that big and stays sharp. `shadow`: off for the cards in
   * the middle of a stack (a dozen shadows on one spot make a black hole).
   */
  constructor(private layer: HTMLElement, at: Pose, biggest: number, private side: HTMLElement, private other: HTMLElement | null = null, private shadow = true) {
    const width = Math.max(at.width, biggest), height = width * 4 / 3;
    this.drawn = {...at, width, rotate: 0};
    this.el.className = 'air-card';
    Object.assign(this.el.style, {
      position: 'absolute', left: `${at.x - width / 2}px`, top: `${at.y - height / 2}px`, width: `${width}px`, height: `${height}px`,
      transform: transformOf(at, this.drawn),
    } as Partial<CSSStyleDeclaration>);
    Object.assign(this.body.style, {position: 'absolute', inset: '0'} as Partial<CSSStyleDeclaration>);
    this.lay(side);
    if (other) this.lay(other).style.opacity = '0';
    this.el.append(this.body);
    layer.append(this.el);
  }

  private lay(side: HTMLElement): HTMLElement {
    Object.assign(side.style, {position: 'absolute', inset: '0', filter: this.shadow ? 'drop-shadow(0 6px 7px rgba(0,0,0,.32))' : ''} as Partial<CSSStyleDeclaration>);
    this.body.append(side);
    return side;
  }

  /** Until it sets off it lies here, on this layer (see waiting); null: it isn't drawn yet. */
  waits(over: number | null) {
    if (over === null) this.el.style.visibility = 'hidden';
    else this.el.style.zIndex = `${over}`;
  }

  /** Plays one act; `slower`: the speed the player set. Returns the animations: it is done when all have finished. */
  play(act: Act, slower: number, over: number): Animation[] {
    const total = lengthOf(act.legs) * slower, wait = act.wait * slower;
    // The way itself changes nothing but where the card is drawn: such an animation the browser plays by itself, however busy
    // the page is. What only changes as it sets off (it is seen, on its layer) is set in that moment
    const off = {visibility: act.unseen ? 'hidden' : 'visible', zIndex: FLYING + over};
    const all = [
      this.el.animate(keyframesOf(act.start, act.legs, this.drawn), {duration: total, delay: wait, fill: 'forwards'}),
      this.el.animate([off, off], {duration: 1, delay: wait, fill: 'forwards'}),
    ];
    if (act.shows) all.push(this.body.animate([{opacity: 0}, {opacity: 1}], {duration: act.shows * slower, delay: wait, fill: 'both'}));
    if (this.other) act.turns.forEach((turn, i) => all.push(...this.turnOver(turn.at * slower + wait, turn.ms * slower, i % 2 === 1)));
    const shown = this.other && act.turns.length % 2 ? this.other : this.side;
    if (act.near) all.push(...this.heldUp(act, {duration: total, delay: wait}, shown));
    if (act.vanish) all.push(...vanish(this.el, this.body, shown, act.vanish, {duration: act.vanish.ms * slower, delay: act.vanish.at * slower + wait}, this.drawn));
    return all;
  }

  /** Before the eyes a card gets darker as it turns from the light, and its shadow stays on the table, the paler the higher it is. */
  private heldUp(act: Act, timing: { duration: number, delay: number }, shown: HTMLElement): Animation[] {
    const eye = act.near!, points = posesOf(act.start, act.legs), whole = lengthOf(act.legs), all: Animation[] = [];
    const add = (style: Partial<CSSStyleDeclaration>, parent: HTMLElement, frames: Keyframe[], how = timing) => {
      const el = document.createElement('div');
      Object.assign(el.style, {position: 'absolute', opacity: '0', ...style});
      parent.append(el);
      all.push(el.animate(frames, {...how, fill: 'forwards'}));
      return el;
    };
    const shape = shapeOf(shown);
    // (until it goes up there: by then it hardly turns any more)
    const until = act.vanish ? act.vanish.at / whole : 1;
    if (shape) add({inset: '0', background: '#0c0a1e', ...shape}, this.body, points.filter(({offset}) => offset <= until)
      .map(({offset, pose}) => ({offset: offset / until, opacity: shadeOf(pose).toFixed(3)})), {...timing, duration: timing.duration * until});
    // One that goes up there has no shadow any more when little is left of it. Cards that go on to one place bring one
    // shadow, the last card's: all of theirs on one spot make a black hole
    const share = (from: number, to: number, at: number) => Math.min(1, Math.max(0, (at * whole - from) / (to - from)));
    const {vanish: gone} = act, leaves = act.legs[0].ms;
    const left = (at: number) => 1 - (gone ? share(gone.at + gone.ms * .37, gone.at + gone.ms * .74, at) : eye.last ? 0 : share(leaves, leaves + 150, at));
    const width = act.start.width * 1.3;
    this.ground = add({
      left: `${-width / 2}px`, top: `${-width * 2 / 3}px`, width: `${width}px`, height: `${width * 4 / 3}px`, zIndex: `${SHADOWS}`, borderRadius: '30%',
      background: 'radial-gradient(closest-side, rgba(0, 0, 0, .75), rgba(0, 0, 0, .42) 55%, transparent)',
    }, this.layer, points.map(({offset, pose}) => {
      const {x, y, high} = groundOf(eye, pose);
      return {
        offset, opacity: ((.62 - high * .45) * left(offset)).toFixed(3),
        transform: `translate(${x.toFixed(1)}px, ${y.toFixed(1)}px) rotate(${pose.rotate.toFixed(1)}deg) scale(${(1 + high * 1.5).toFixed(3)})`,
      };
    }));
    return all;
  }

  /** The side it shows turns to its edge, the other one turns in from there (`back`: to the side it showed first). */
  turnOver(delay: number, duration: number, back = false): Animation[] {
    this.turned = !back;
    const turn = (deg: number) => `perspective(900px) rotateY(${deg}deg)`;
    const timing: KeyframeAnimationOptions = {delay, duration, fill: 'forwards'};
    // (by opacity: a side that is "visible" would show in a card that still waits unseen)
    const swap = (first: number, then: number) => [{opacity: first, offset: 0}, {opacity: first, offset: .5}, {opacity: then, offset: .5}, {opacity: then, offset: 1}];
    return [
      this.body.animate([
        {transform: turn(0), easing: 'ease-in', offset: 0}, {transform: turn(90), offset: .5},
        {transform: turn(-90), easing: 'ease-out', offset: .5}, {transform: turn(0), offset: 1},
      ], timing),
      this.side.animate(back ? swap(0, 1) : swap(1, 0), timing),
      this.other!.animate(back ? swap(1, 0) : swap(0, 1), timing),
    ];
  }

  /** It turns over to a new side: what it shows now is its first one from here on. */
  turnTo(next: HTMLElement, duration: number): Animation[] {
    const shown = this.turned ? this.other! : this.side;
    (this.turned ? this.side : this.other)?.remove();
    shown.getAnimations().forEach(swap => swap.cancel());
    shown.style.opacity = '';
    this.side = shown;
    this.other = this.lay(next);
    next.style.opacity = '0';
    return this.turnOver(0, duration);
  }

  /** It is held up no more: its shadow on the table goes. */
  lower(ms: number) {
    this.ground?.animate([{opacity: getComputedStyle(this.ground).opacity}, {opacity: 0}], {duration: ms, fill: 'forwards'});
  }

  remove() {
    this.ground?.remove();
    this.el.remove();
  }
}
