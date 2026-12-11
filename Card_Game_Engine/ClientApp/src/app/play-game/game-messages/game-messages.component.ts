import {Component, DestroyRef, ElementRef, NgZone, OnDestroy, OnInit, ViewChild, inject, output} from '@angular/core';
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {SignalRService} from "../../shared/services/signalr.service";
import {GameMessage, MessageStyleEnum} from "../../shared/models/classes/game-message";
import {AnimationClockService} from "../namespace/animation-clock.service";
import {SoundService} from "../../shared/services/sound.service";
import {MessageTextComponent} from "./message-text.component";
import {parseMessageText, plainMessageText} from "./message-text";

/** A toast stays this long, plus a little per character (long ones need reading time), at most MAX. */
const TOAST_MS = 3500, TOAST_PER_CHAR_MS = 50, TOAST_MAX_MS = 8000;
/** The most toasts at once; more wait their turn (first in, first out). */
const TOASTS_AT_ONCE = 2;
/** While others wait, a toast on screen leaves after this long. */
const TOAST_WAITING_MS = 1500;
/** A speech bubble stays this long, plus a little per character, at most MAX; then it fades out. */
const BUBBLE_MS = 2200, BUBBLE_PER_CHAR_MS = 45, BUBBLE_MAX_MS = 6000, BUBBLE_FADE_MS = 200;
/** The gap between a plate and the tip of its bubble's tail, and the bubble's keep-away from the table's edge. */
const BUBBLE_GAP = 9, BUBBLE_EDGE = 6;

/** A speech bubble on show: said by a player, drawn beside that player's seat plate. */
export interface Bubble {
  id: number;
  playerId: number;
  text: string;
  leaving: boolean;
  /** Which way the tail points (the side the plate stands on, as the plates say it). */
  tail: 'up' | 'down' | 'left' | 'right';
  timer?: ReturnType<typeof setTimeout>;
}

/** A toast on screen: when it came and when it leaves. */
interface ToastTimer {
  timer: ReturnType<typeof setTimeout>;
  shownAt: number;
  endAt: number;
}
/** A splash stays this long (not counting its pop-in and fade-out), plus a little per character. */
const SPLASH_MS = 1600, SPLASH_PER_CHAR_MS = 45, SPLASH_MAX_MS = 5000, SPLASH_FADE_MS = 300;

/**
 * Shows the messages rules send to this player over the table, in the game's own look: toasts (small pills
 * under the turn banner, gone by themselves), one banner (a slim ribbon under the turn banner until replaced,
 * cleared by an empty banner, or closed), one big title (centred, until closed) and splashes (very big text
 * in the middle for a moment, one after another).
 */
@Component({
  selector: 'app-game-messages',
  imports: [MessageTextComponent],
  templateUrl: './game-messages.component.html',
  styleUrl: './game-messages.component.scss'
})
export class GameMessagesComponent implements OnInit, OnDestroy {
  private signalrService = inject(SignalRService);
  private destroyRef = inject(DestroyRef);
  private zone = inject(NgZone);
  private clock = inject(AnimationClockService);
  private sound = inject(SoundService);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Speech bubbles on show (one per player at most). The plates carry `data-player-id`; a bubble finds its plate there. */
  bubbles: Bubble[] = [];
  private bubbleId = 0;
  private bubbleResize: ResizeObserver | null = null;
  /** Toasts waiting for room on the table, first in first out. */
  private toastQueue: GameMessage[] = [];
  private toastTimers = new Map<GameMessage, ToastTimer>();
  /** The latest game, for a name when a bubble's speaker has no plate. */
  private lastGame: any = null;

  toasts: GameMessage[] = [];
  banner: GameMessage | null = null;
  /**
   * The ribbon's bottom edge, in px from the table's top (0 without a ribbon): the table keeps its board under it,
   * so a ribbon never lies over the top seat's hand (v0.42).
   */
  readonly ribbon = output<number>();
  private ribbonObserver: ResizeObserver | null = null;

  @ViewChild('ribbon') set ribbonEl(ribbon: ElementRef<HTMLElement> | undefined) {
    this.ribbonObserver?.disconnect();
    this.ribbonObserver = null;
    const host = this.host.nativeElement;
    if (!ribbon || typeof ResizeObserver === 'undefined') {
      host.style.removeProperty('--ribbon-bottom');
      this.ribbon.emit(0);
      return;
    }
    const el = ribbon.nativeElement;
    this.ribbonObserver = new ResizeObserver(() => this.zone.run(() => {
      const bottom = el.offsetTop + el.offsetHeight;
      // The toasts line up under the ribbon, never on it
      host.style.setProperty('--ribbon-bottom', `${bottom}px`);
      this.ribbon.emit(bottom);
    }));
    this.ribbonObserver.observe(el);
  }

  ngOnDestroy() {
    this.ribbonObserver?.disconnect();
    this.bubbleResize?.disconnect();
    this.toastTimers.forEach(t => clearTimeout(t.timer));
    this.bubbles.forEach(b => clearTimeout(b.timer));
  }
  title: GameMessage | null = null;
  /** The splash on show, and whether it is fading out. */
  splash: GameMessage | null = null;
  splashLeaving = false;

  /** Messages whose step the board hasn't played yet. */
  private waiting: GameMessage[] = [];
  /** Splashes waiting for the one on show to go. */
  private splashQueue: GameMessage[] = [];
  private splashTimer: ReturnType<typeof setTimeout> | undefined;

  ngOnInit() {
    // SignalR callbacks can arrive outside Angular's zone; handle each message inside it so the view updates.
    this.signalrService.gameMessage$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(message => this.zone.run(() => this.receive(message)));
    this.signalrService.game$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(game => this.lastGame = game);
    if (typeof ResizeObserver !== 'undefined') {
      this.bubbleResize = new ResizeObserver(() => this.placeBubbles());
      this.bubbleResize.observe(this.host.nativeElement);
    }
    // As the board's animation moves on, show the messages it has reached.
    this.clock.reachedStep$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(step => this.zone.run(() => this.release(step)));
    // A tap anywhere on the table puts the splash away at once; it still reaches what was tapped (play goes on).
    const table = this.host.nativeElement.parentElement;
    const onTap = () => { if (this.splash) this.zone.run(() => this.endSplash()); };
    table?.addEventListener('pointerdown', onTap, true);
    this.destroyRef.onDestroy(() => {
      table?.removeEventListener('pointerdown', onTap, true);
      clearTimeout(this.splashTimer);
    });
  }

  private receive(message: GameMessage) {
    if ((message.step ?? 0) <= this.clock.reachedStep) this.show(message);
    else this.waiting.push(message);
  }

  private release(step: number) {
    const ready = this.waiting.filter(m => (m.step ?? 0) <= step);
    if (ready.length === 0) return;
    this.waiting = this.waiting.filter(m => !ready.includes(m));
    ready.forEach(m => this.show(m));
  }

  private show(message: GameMessage) {
    // A banner with nothing in it clears the banner (a game ends "Passing: pick 3 cards" this way)
    if (message.style === MessageStyleEnum.Banner && !message.title && !message.text) {
      this.banner = null;
      return;
    }
    this.sound.play('message');
    switch (message.style) {
      case MessageStyleEnum.Title:
        this.title = message;
        break;
      case MessageStyleEnum.Banner:
        this.banner = message;
        break;
      case MessageStyleEnum.Splash:
        this.splashQueue.push(message);
        if (!this.splash) this.nextSplash();
        break;
      case MessageStyleEnum.Bubble:
        this.showBubble(message);
        break;
      default:
        this.addToast(message);
    }
  }

  /** At most two toasts on screen; the rest wait, and the ones on screen go sooner while others wait. */
  private addToast(message: GameMessage) {
    if (this.toasts.length >= TOASTS_AT_ONCE) {
      this.toastQueue.push(message);
      const now = Date.now();
      this.toastTimers.forEach((t, toast) => {
        const sooner = Math.max(t.shownAt + TOAST_WAITING_MS, now);
        if (sooner < t.endAt) this.scheduleToast(toast, sooner - now, t.shownAt);
      });
      return;
    }
    this.toasts = [...this.toasts, message];
    const length = plainMessageText((message.title ?? '') + (message.text ?? '')).length;
    const normal = Math.min(TOAST_MS + TOAST_PER_CHAR_MS * length, TOAST_MAX_MS);
    this.scheduleToast(message, this.toastQueue.length > 0 ? Math.min(normal, TOAST_WAITING_MS) : normal, Date.now());
  }

  private scheduleToast(toast: GameMessage, ms: number, shownAt: number) {
    const old = this.toastTimers.get(toast);
    if (old) clearTimeout(old.timer);
    this.toastTimers.set(toast, {
      timer: setTimeout(() => this.zone.run(() => this.closeToast(toast)), ms),
      shownAt,
      endAt: Date.now() + ms,
    });
  }

  /** A speech bubble beside the speaker's plate; with no plate for that player it is a toast "Name: text". */
  private showBubble(message: GameMessage) {
    // A bubble says one thing: the text, or the title when only a title was given
    if (!message.text && message.title) message = {...message, text: message.title, title: null};
    const id = message.speakerId;
    const plate = id == null ? null : this.plateOf(id);
    if (id == null || !plate) {
      const name = this.nameOf(id);
      this.addToast({...message, style: MessageStyleEnum.Toast, text: name ? `${name}: ${message.text}` : message.text});
      return;
    }
    const old = this.bubbles.find(b => b.playerId === id);
    if (old) { clearTimeout(old.timer); this.bubbles = this.bubbles.filter(b => b !== old); }
    const side = ['above', 'below', 'left', 'right'].find(s => plate.classList.contains(s));
    const bubble: Bubble = {
      id: ++this.bubbleId, playerId: id, text: message.text, leaving: false,
      tail: side === 'above' ? 'up' : side === 'left' ? 'left' : side === 'right' ? 'right' : 'down',
    };
    this.bubbles = [...this.bubbles, bubble];
    const length = plainMessageText(message.text).length;
    bubble.timer = setTimeout(() => this.zone.run(() => this.closeBubble(bubble)),
      Math.min(BUBBLE_MS + BUBBLE_PER_CHAR_MS * length, BUBBLE_MAX_MS));
    requestAnimationFrame(() => this.placeBubbles());
  }

  private table(): HTMLElement | null {
    return this.host.nativeElement.parentElement;
  }

  private plateOf(playerId: number): HTMLElement | null {
    return this.table()?.querySelector<HTMLElement>(`.plate[data-player-id="${playerId}"]`) ?? null;
  }

  private nameOf(playerId: number | null | undefined): string {
    const game = this.lastGame;
    if (playerId == null || !game) return '';
    const person = game.userAssignments?.find((a: any) => a.playerId === playerId);
    return person?.userName ?? game.players?.find((p: any) => p.id === playerId)?.role ?? '';
  }

  /** The bubble fades out, then goes. A tap does the same at once. */
  closeBubble(bubble: Bubble) {
    if (bubble.leaving) return;
    clearTimeout(bubble.timer);
    bubble.leaving = true;
    setTimeout(() => this.zone.run(() => this.bubbles = this.bubbles.filter(b => b !== bubble)), BUBBLE_FADE_MS);
  }

  /** Puts each bubble on the table side of its plate, inside the table, with its tail towards the plate. */
  private placeBubbles() {
    const host = this.host.nativeElement;
    const area = host.getBoundingClientRect();
    for (const bubble of this.bubbles) {
      const el = host.querySelector<HTMLElement>(`.bubble[data-id="${bubble.id}"]`);
      const plate = this.plateOf(bubble.playerId);
      if (!el || !plate) continue;
      el.style.left = '0px';
      el.style.top = '0px';
      const w = el.offsetWidth, h = el.offsetHeight, p = plate.getBoundingClientRect();
      const cx = (p.left + p.right) / 2 - area.left, cy = (p.top + p.bottom) / 2 - area.top;
      let left = cx - w / 2, top = cy - h / 2;
      if (bubble.tail === 'up') top = p.bottom - area.top + BUBBLE_GAP;
      else if (bubble.tail === 'down') top = p.top - area.top - h - BUBBLE_GAP;
      else if (bubble.tail === 'left') left = p.right - area.left + BUBBLE_GAP;
      else left = p.left - area.left - w - BUBBLE_GAP;
      left = Math.max(BUBBLE_EDGE, Math.min(left, area.width - w - BUBBLE_EDGE));
      top = Math.max(BUBBLE_EDGE, Math.min(top, area.height - h - BUBBLE_EDGE));
      el.style.left = `${left}px`;
      el.style.top = `${top}px`;
      const along = bubble.tail === 'up' || bubble.tail === 'down' ? cx - left : cy - top;
      const size = bubble.tail === 'up' || bubble.tail === 'down' ? w : h;
      el.style.setProperty('--tail', `${Math.max(16, Math.min(along, size - 16))}px`);
      el.style.visibility = 'visible';
    }
  }

  private nextSplash() {
    const next = this.splashQueue.shift() ?? null;
    this.splash = next;
    this.splashLeaving = false;
    clearTimeout(this.splashTimer);
    if (!next) return;
    const length = (next.title?.length ?? 0) + (next.text?.length ?? 0);
    this.splashTimer = setTimeout(() => this.zone.run(() => this.endSplash()),
      Math.min(SPLASH_MS + SPLASH_PER_CHAR_MS * length, SPLASH_MAX_MS));
  }

  /** The splash fades out, then the next one (if any) comes. */
  private endSplash() {
    if (!this.splash || this.splashLeaving) return;
    this.splashLeaving = true;
    clearTimeout(this.splashTimer);
    this.splashTimer = setTimeout(() => this.zone.run(() => this.nextSplash()), SPLASH_FADE_MS);
  }

  /** A tap puts a toast away before its time. */
  closeToast(toast: GameMessage) {
    const t = this.toastTimers.get(toast);
    if (t) clearTimeout(t.timer);
    this.toastTimers.delete(toast);
    this.toasts = this.toasts.filter(x => x !== toast);
    // The next one in line takes the place
    while (this.toasts.length < TOASTS_AT_ONCE && this.toastQueue.length > 0) this.addToast(this.toastQueue.shift()!);
  }

  closeBanner() {
    this.banner = null;
  }

  /** On a touch screen a tap on the ribbon closes it (a mouse has the close button). */
  tapBanner() {
    if (matchMedia('(hover: none)').matches) this.closeBanner();
  }

  /** Whether a text takes several lines (a title card then reads left-aligned, like a list). */
  multiLine(text: string | null | undefined): boolean {
    return parseMessageText(text).length > 1;
  }

  closeTitle() {
    this.title = null;
  }
}
