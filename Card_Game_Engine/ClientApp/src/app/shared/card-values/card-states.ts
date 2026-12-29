import {HEIGHT, WIDTH} from "./look";
import {drawShapes, short} from "./shapes";
import {ReadyShow, lookAt, standing} from "./settings";
import {ShownValue} from "./model";

/** How long a state takes to come or go (the server waits as long: CardShow.StateMs). */
export const STATE_MS = 400;
/** How a card lies sideways (themes/_table.scss has the same). */
const SIDEWAYS = {turn: 90, size: 0.75};

/** Where a card is shown to be read it stays upright. */
const UPRIGHT = 'app-card-zoom, app-choose-card';

/**
 * v0.59: what a card is just now (frozen, asleep): it comes, stays with a quiet movement and goes. Each lies between the
 * picture and the values, in an element of its own: its movement is the browser's (_table.scss), nothing is drawn again.
 */
export class CardStates {
  private there = new Map<number, { el: HTMLElement, pace: number }>();
  /** The pace of the one that lies sideways: it stands up again the same way. */
  private lying = 1;
  private isSideways = false;
  private readonly card: HTMLElement | null;

  /** `over`: the drawing of the values, in the card. */
  constructor(private over: SVGSVGElement) {
    this.card = over.parentElement;
  }

  /** It lies sideways: what moves the card has to keep that. Null: it stands as always. */
  get lies(): typeof SIDEWAYS | null {
    return this.isSideways && !this.card?.closest(UPRIGHT) ? SIDEWAYS : null;
  }

  /** These are so now. `slower`: how fast a new one comes and an old one goes; null: at once (v0.61: also one whose pace is none). */
  show(states: { show: ReadyShow, value: ShownValue }[], slower: number | null) {
    for (const [id, {el, pace}] of this.there) {
      if (states.some(({show}) => show.id === id && el.dataset['look'] === show.settings.look)) continue;
      this.there.delete(id);
      if (!slower || !pace) el.remove();
      else el.animate([{opacity: 1, transform: 'none'}, {opacity: 0, transform: 'scale(1.12)'}], {duration: STATE_MS * 0.7 * slower * pace, easing: 'ease-in', fill: 'forwards'})
        .finished.then(() => el.remove(), () => el.remove());
    }
    for (const {show, value} of states) {
      const pace = show.pace ?? 1;
      if (this.there.has(show.id) || show.look.sideways || !this.card) continue;
      const el = document.createElement('div'), at = lookAt(show, value, standing(value), false, '');
      el.className = 'card-state';
      el.dataset['look'] = show.settings.look;
      for (const [shapes, way] of [[show.look.draw(at), null], [show.look.moving?.() ?? [], show.look.moves]] as const) {
        if (!shapes.length) continue;
        const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
        svg.setAttribute('viewBox', `0 0 ${WIDTH} ${short(HEIGHT)}`);
        svg.setAttribute('class', way ? `drawn-values state-${way}` : 'drawn-values');
        drawShapes(svg, shapes);
        el.append(svg);
      }
      this.over.before(el);
      this.there.set(show.id, {el, pace});
      if (slower && pace) el.animate([{opacity: 0, transform: 'scale(1.18)'}, {opacity: 1, transform: 'none'}], {duration: STATE_MS * slower * pace, easing: 'cubic-bezier(.2, .9, .3, 1.15)'});
    }
    const lying = states.find(({show}) => show.look.sideways), sideways = !!lying;
    if (lying) this.lying = lying.show.pace ?? 1;
    if (sideways === this.isSideways) return;
    this.isSideways = sideways;
    this.card?.classList.toggle('sideways', sideways);
    if (!slower || !this.lying || this.card?.closest(UPRIGHT)) return;
    const [lies, stands] = [{rotate: `${SIDEWAYS.turn}deg`, scale: `${SIDEWAYS.size}`}, {rotate: '0deg', scale: '1'}];
    this.card?.animate(sideways ? [stands, lies] : [lies, stands], {duration: STATE_MS * slower * this.lying, easing: 'cubic-bezier(.3, 1.3, .5, 1)'});
  }

  clear() {
    this.show([], null);
  }
}
