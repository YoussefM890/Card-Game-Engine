import {Injectable, NgZone, computed, inject, signal} from '@angular/core';
import {Card} from "../../play-game/namespace/classes/card";
import {ThemeService} from "./theme.service";

/** A card on the page that can be shown big. */
export interface ZoomSource {
  /** The card as it is now (a signal, so the big one follows it); null while there is nothing to see: face down, or not of a game. */
  card(): Card | null;
  /** v0.61: the cards that show through it, from the top down. */
  under(): Card[] | null;
}

type Point = Readonly<Record<'x' | 'y', number>>;
const isFar = (event: PointerEvent, from: Point) => Math.hypot(event.clientX - from.x, event.clientY - from.y) > MOVED;

/** The card shown big: which one, where it lies, and whether a finger asked for it. */
interface Zoomed {
  source: ZoomSource;
  from: DOMRect;
  touch: boolean;
}

/** How long a finger holds a card before it is shown big. Shorter would keep it from being dragged, longer would make a slow hold a tap. */
const HOLD_MS = 500;
/** How long the mouse rests on it is the player's choice (ThemeService); right after another card, this share of it. */
const NEXT = 0.3;
/** A finger that moved this far is dragging or scrolling, not holding. (A mouse: it was moved, it didn't only shake in the hand.) */
const MOVED = 10;

/**
 * v0.55: any card of a game can be seen big: hold it with a finger, or rest the mouse on it. One set of listeners on the
 * page serves every card (they are many, and a card being dragged keeps the pointer to itself). The release of a hold is
 * never a click on the card. A card left big by a finger costs no tap: the next tap on a card closes it and is that card's
 * tap; a tap anywhere else only closes it.
 */
@Injectable({providedIn: 'root'})
export class CardZoomService {
  private readonly zone = inject(NgZone);
  private readonly theme = inject(ThemeService);
  private readonly zoomed = signal<Zoomed | null>(null);
  readonly shown = computed(() => {
    const now = this.zoomed(), card = now?.source.card();
    return now && card ? {card, under: now.source.under() ?? [], from: now.from, touch: now.touch} : null;
  });

  private readonly sources = new Map<Element, ZoomSource>();
  private listening = false;
  /** What the mouse is on (it waits, or shows it), and until when the next one comes fast. */
  private over: Element | null = null;
  /** v0.63: where the mouse was moved to last, and where it stood when a card came to lie under it. */
  private mouse: Point | null = null;
  private stood: Point | null = null;
  private fastUntil = 0;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private press: { id: number, x: number, y: number, long?: boolean } | null = null;
  /** A hold has shown a card: until that finger lifts nothing under it moves, and its click goes nowhere. */
  private held: number | null = null;
  private noClickUntil = 0;
  /** The same for the browser's menu: a touch screen on Windows asks for it only when the finger lifts, after that click. */
  private noMenuUntil = 0;

  add(element: Element, source: ZoomSource) {
    this.sources.set(element, source);
    if (this.listening) return;
    this.listening = true;
    this.zone.runOutsideAngular(() => {
      const on = <K extends keyof DocumentEventMap>(name: K, act: (event: DocumentEventMap[K]) => void) =>
        document.addEventListener(name, act, {capture: true, passive: false});
      on('pointerover', event => this.onOver(event));
      on('pointermove', event => this.onMove(event));
      on('pointerdown', event => this.onDown(event));
      on('pointerup', event => this.onUp(event));
      on('pointercancel', event => this.onUp(event));
      on('click', event => this.onClick(event));
      on('contextmenu', event => this.onMenu(event));
      on('wheel', () => this.leave());
      on('keydown', event => event.key === 'Escape' && this.hide());
    });
  }

  remove(element: Element) {
    const source = this.sources.get(element);
    this.sources.delete(element);
    if (this.over === element) this.over = null;
    if (source && this.zoomed()?.source === source) this.hide();
  }

  hide() {
    this.wait(null);
    if (!this.zoomed()) return;
    if (!this.zoomed()!.touch) this.fastUntil = performance.now() + 400;
    this.zoomed.set(null);
  }

  private at(target: EventTarget | null): Element | null {
    for (let el = target instanceof Element ? target : null; el; el = el.parentElement) if (this.sources.has(el)) return el;
    return null;
  }

  /** v0.57: each player can switch it off (Look & feel), v0.61: and a game for its table (Look & sound). */
  private get on(): boolean {
    return this.theme.current.cardZoom;
  }

  private show(element: Element, touch: boolean) {
    const source = this.sources.get(element);
    if (this.on && source?.card() && element.isConnected) this.zoomed.set({source, from: element.getBoundingClientRect(), touch});
  }

  private wait(then: (() => void) | null, ms = 0) {
    if (this.timer) clearTimeout(this.timer);
    this.timer = then && setTimeout(() => {
      this.timer = null;
      then();
    }, ms);
  }

  // ---- the mouse

  private onOver(event: PointerEvent) {
    if (event.pointerType !== 'mouse') return;
    const element = this.at(event.target);
    if (element === this.over) return;
    this.leave();
    this.over = element;
    // A card that lands under a mouse that stands still isn't looked at: big, it would hide what happens beside it
    const came = this.mouse?.x === event.clientX && this.mouse.y === event.clientY;
    this.stood = came ? this.mouse : null;
    if (!event.buttons && !came) this.rest();
  }

  /** The mouse has to come to rest: crossing a hand of cards shows none of them. */
  private rest() {
    const element = this.over, after = this.theme.current.cardZoomAfter * 1000;
    if (element && this.sources.get(element)?.card()) this.wait(() => this.show(element, false), performance.now() < this.fastUntil ? after * NEXT : after);
  }

  private leave() {
    if (!this.zoomed()?.touch) this.hide();
  }

  // ---- a finger (and what both do)

  private onDown(event: PointerEvent) {
    this.noClickUntil = this.noMenuUntil = 0; // a press of its own: the click to leave out was the one before (a phone may send none)
    if (this.zoomed()?.touch) {
      if ((event.target as Element | null)?.closest?.('app-card-zoom')) return; // a tap on the big card closes it
      this.hide();
      if (!this.at(event.target)) {
        this.held = event.pointerId;
        event.stopPropagation();
        return;
      }
    }
    if (event.pointerType === 'mouse') {
      this.leave();
      return;
    }
    const element = this.at(event.target);
    if (this.zoomed() || !element || !event.isPrimary) return;
    this.press = {id: event.pointerId, x: event.clientX, y: event.clientY};
    this.wait(() => {
      if (!this.on) {
        // Nothing to look at, so the card may still be dragged; but a hold is no tap on it either
        if (this.press) this.press.long = !!this.sources.get(element)?.card();
        return;
      }
      this.held = this.press?.id ?? null;
      this.press = null;
      this.show(element, true);
      if (!this.zoomed()) this.held = null;
    }, HOLD_MS);
  }

  private onMove(event: PointerEvent) {
    if (event.pointerId === this.held) {
      event.stopPropagation(); // the card under the finger is being looked at, not dragged
    } else if (event.pointerType === 'mouse') {
      this.mouse = {x: event.clientX, y: event.clientY};
      const looks = this.stood && !event.buttons && isFar(event, this.stood);
      if (looks) this.stood = null;
      if (looks || this.timer && !this.press) this.rest();
    } else if (this.press?.id === event.pointerId && isFar(event, this.press)) {
      this.endPress();
    }
  }

  private onUp(event: PointerEvent) {
    if (event.pointerId === this.held || this.press?.id === event.pointerId && this.press.long) {
      this.held = null;
      this.noClickUntil = this.noMenuUntil = performance.now() + 400;
    }
    if (this.press?.id === event.pointerId) this.endPress();
  }

  private endPress() {
    this.press = null;
    this.wait(null);
  }

  private onClick(event: MouseEvent) {
    if (performance.now() >= this.noClickUntil) return;
    this.noClickUntil = 0;
    event.stopPropagation();
    event.preventDefault();
  }

  /** No save or copy menu from holding a card. */
  private onMenu(event: Event) {
    if (this.press || this.held !== null || performance.now() < this.noMenuUntil) event.preventDefault();
  }
}
