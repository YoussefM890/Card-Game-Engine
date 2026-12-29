import {Component, DestroyRef, ElementRef, NgZone, OnDestroy, OnInit, ViewChild, effect, inject, output, input, untracked} from '@angular/core';
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {SignalRService} from "../../shared/services/signalr.service";
import {GameMessage, MessageStyleEnum, VoteShown} from "../../shared/models/classes/game-message";
import {AnimationClockService} from "../namespace/animation-clock.service";
import {SoundService} from "../../shared/services/sound.service";
import {TablePanelsService} from "../../shared/services/table-panels.service";
import {MessageTextComponent} from "./message-text.component";
import {MessageIconComponent} from "./message-icon.component";
import {contrastOf, isColor} from "../../shared/table-look/table-look";
import {parseMessageText, plainMessageText} from "./message-text";
import {Game} from "../namespace/classes/game";
import {VoteListComponent} from "../vote-list/vote-list.component";
import {seatName, votedFor} from "../vote-list/votes";
import {Box, cross, fitsLane, hidesNothing, overBar, toastLane, topInLane, topOverBar} from "./toast-place";
import {MatIcon} from "@angular/material/icon";

/** A toast stays this long, plus a little per character (long ones need reading time), at most MAX. */
const TOAST_MS = 3500, TOAST_PER_CHAR_MS = 50, TOAST_MAX_MS = 8000;
/** The most toasts at once; more wait their turn (first in, first out). */
const TOASTS_AT_ONCE = 2;
/** While others wait, a toast on screen leaves after this long. */
const TOAST_WAITING_MS = 1500;
/** The offer to play the game's music is on screen this long in all, and not again for a shorter rest than that. */
const OFFER_MS = 10000, OFFER_REST_MS = 1500;
/** A speech bubble stays this long, plus a little per character, at most MAX; then it fades out. */
const BUBBLE_MS = 2200, BUBBLE_PER_CHAR_MS = 45, BUBBLE_MAX_MS = 6000, BUBBLE_FADE_MS = 200;
/** The gap between a plate and the tip of its bubble's tail, and the bubble's keep-away from the table's edge. */
const BUBBLE_GAP = 9, BUBBLE_EDGE = 6;

/** A speech bubble on show: said by a player, drawn beside that player's seat plate. */
export interface Bubble {
  id: number;
  /** The message's number. */
  number?: number;
  playerId: number;
  text: string;
  color?: string | null;
  icon?: string | null;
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
/** v0.60: a strip is read at a glance, so it is shorter. */
const STRIP_MS = 1300;
/**
 * v0.60: a strip stays only so long once a later change of the game has one waiting, and only the strips of the last changes
 * wait (quick bots pass the turn faster than one reads). The strips of one rule each have their whole time.
 */
const STRIP_WAITING_MS = 700, CHANGES_WAITING = 2;
/** v0.60: a result with who voted what is read name by name. */
const VOTES_MS = 2600, MS_PER_VOTE = 450, VOTES_MAX_MS = 6500;
/** v0.61: the banners this player closed in the room this tab is in: one stays closed, also when Undo or a reload brings it back. */
const CLOSED_KEY = 'cge.closedBanners', CLOSED_KEPT = 60;
/** A splash stays this long (not counting its pop-in and fade-out), plus a little per character. */
const SPLASH_MS = 1600, SPLASH_PER_CHAR_MS = 45, SPLASH_MAX_MS = 5000, SPLASH_FADE_MS = 300;

/**
 * Shows the messages rules send to this player over the table, in the game's own look: toasts (small pills
 * with the turn banner, where no card lies, gone by themselves: toast-place.ts), one banner (a slim ribbon under the turn banner until replaced,
 * cleared by an empty banner, or closed), one big title (centred, until closed), splashes (very big text
 * in the middle for a moment) and strips (one line right across the table), these two one after another.
 */
@Component({
  selector: 'app-game-messages',
  imports: [MatIcon, MessageTextComponent, MessageIconComponent, VoteListComponent],
  templateUrl: './game-messages.component.html',
  styleUrl: './game-messages.component.scss',
  // A strip is read over the cards to choose from too, which stand before a dark table
  host: {'[class.over-question]': 'asking() && !!splash && isStrip(splash)'},
})
export class GameMessagesComponent implements OnInit, OnDestroy {
  /** v0.60: a question is on the table (its card stands in the middle). */
  readonly asking = input(false);
  /** v0.60: the viewer's own seat ("You" among the votes). */
  readonly mySeat = input<number | null>(null);
  readonly resultWords = {passed: 'Passed', declined: 'Declined', tie: 'A tie'};
  private signalrService = inject(SignalRService);
  private destroyRef = inject(DestroyRef);
  private zone = inject(NgZone);
  private clock = inject(AnimationClockService);
  private sound = inject(SoundService);
  private panels = inject(TablePanelsService);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Speech bubbles on show (one per player at most). The plates carry `data-player-id`; a bubble finds its plate there. */
  bubbles: Bubble[] = [];
  private bubbleId = 0;
  private bubbleResize: ResizeObserver | null = null;
  /** Toasts waiting for room on the table, first in first out. */
  private toastQueue: GameMessage[] = [];
  private toastTimers = new Map<GameMessage, ToastTimer>();
  /** The latest game, for a name when a bubble's speaker has no plate. */
  lastGame: any = null;

  toasts: GameMessage[] = [];
  banner: GameMessage | null = null;
  /** v0.61: the number of the banner that stands, also when this player closed it or it is one without words (0: none was sent). */
  private standing = 0;
  /**
   * The ribbon's bottom edge, in px from the table's top (0 without a ribbon): the table keeps its board under it,
   * so a ribbon never lies over the top seat's hand (v0.42).
   */
  readonly ribbon = output<number>();
  private ribbonObserver: ResizeObserver | null = null;
  private ribbonShown: HTMLElement | null = null;

  @ViewChild('ribbon') set ribbonEl(ribbon: ElementRef<HTMLElement> | undefined) {
    this.ribbonObserver?.disconnect();
    this.ribbonObserver = null;
    this.ribbonShown = ribbon?.nativeElement ?? null;
    if (!ribbon || typeof ResizeObserver === 'undefined') {
      this.ribbon.emit(0);
      return;
    }
    const el = ribbon.nativeElement;
    this.ribbonObserver = new ResizeObserver(() => this.zone.run(() => {
      const bottom = el.offsetTop + el.offsetHeight;
      this.ribbon.emit(bottom);
    }));
    this.ribbonObserver.observe(el);
  }

  /** Where the ribbon ends right now (the board asks between two steps, before the observer has told it). */
  ribbonNow(): number {
    const el = this.ribbonShown;
    return el ? el.offsetTop + el.offsetHeight : 0;
  }

  ngOnDestroy() {
    this.ribbonObserver?.disconnect();
    this.barObserver?.disconnect();
    this.table()?.classList.remove('bar-covered');
    this.bubbleResize?.disconnect();
    this.toastTimers.forEach(t => clearTimeout(t.timer));
    this.bubbles.forEach(b => clearTimeout(b.timer));
    clearTimeout(this.offerTimer);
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
  private splashShownAt = 0;
  /** Which change of the game each message came with (they are counted as the table is received). */
  private change = 0;
  private changeOf = new WeakMap<GameMessage, number>();

  ngOnInit() {
    // SignalR callbacks can arrive outside Angular's zone; handle each message inside it so the view updates.
    this.signalrService.gameMessage$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(message => this.zone.run(() => this.receive(message)));
    this.signalrService.game$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(game => {
      // (a game's messages come after it: nothing of the new one is lost)
      if (this.lastGame && this.lastGame.gameNumber !== game.gameNumber) this.zone.run(() => this.clear());
      this.lastGame = game;
      this.zone.run(() => this.catchUp(game));
      this.change++;
      this.placeToastsSoon(); // the bar may be gone, or another one
      if (!game.started || game.ended) this.putOfferAway();
      this.offerMusic();
    });
    if (typeof ResizeObserver !== 'undefined') {
      this.bubbleResize = new ResizeObserver(() => {
        this.placeBubbles();
        this.placeToasts();
      });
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

  /** A new game began: what the last one shows, and still had to say, is over. */
  private clear() {
    this.waiting = [];
    this.standing = 0;
    this.banner = this.title = null;
    this.toastQueue = [];
    this.newest = null;
    [...this.toasts].forEach(toast => this.forgetToast(toast));
    this.bubbles.forEach(bubble => clearTimeout(bubble.timer));
    this.bubbles = [];
    this.splashQueue = [];
    this.nextSplash();
  }

  /**
   * v0.61: what was said belongs to the game. What Undo took back goes, wherever it is, and at the top stands what the game
   * says stands there: after Undo, and for somebody who comes to a running game or takes another seat.
   */
  private catchUp(game: Game) {
    const back = (message: { number?: number } | null) => (message?.number ?? 0) > (game.said ?? 0);
    const banner = game.banner ?? {number: 0, text: '', style: MessageStyleEnum.Banner}, stands = banner.number ?? 0;
    this.waiting = this.waiting.filter(message => !back(message) && !(message.style === MessageStyleEnum.Banner && (message.number ?? 0) > stands));
    this.toastQueue = this.toastQueue.filter(toast => !back(toast));
    this.toasts.filter(back).forEach(toast => this.closeToast(toast));
    this.bubbles.filter(back).forEach(bubble => this.closeBubble(bubble));
    this.splashQueue = this.splashQueue.filter(splash => !back(splash));
    if (back(this.splash)) this.endSplash();
    if (back(this.title)) this.closeTitle();
    if (stands === this.standing || this.waiting.some(message => message.number === stands)) return;
    // The board may still have to reach it. Its own message, if it is only just being sent, comes right after and is heard
    if ((banner.step ?? 0) <= this.clock.reachedStep) this.stand(banner);
    else this.waiting.push({...banner, sound: 'none'});
  }

  /** This banner stands at the top now (one without words: none does). */
  private stand(banner: GameMessage) {
    this.standing = banner.number ?? 0;
    this.banner = !banner.title && !banner.text || this.closed().includes(this.standing) ? null : banner;
  }

  /** The numbers of the banners this player closed in this room. */
  private closed(): number[] {
    try {
      const {room, numbers} = JSON.parse(sessionStorage.getItem(CLOSED_KEY) ?? 'null') ?? {};
      return room === this.signalrService.userInfo?.roomId && Array.isArray(numbers) ? numbers : [];
    } catch {
      return [];
    }
  }

  private receive(message: GameMessage) {
    this.changeOf.set(message, this.change);
    // (the table said already that it will stand there)
    if (message.style === MessageStyleEnum.Banner && message.number) this.waiting = this.waiting.filter(other => other.number !== message.number);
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
    this.putOfferAway();
    // One of several in a row, on a board that doesn't play the steps between: the last one stands there already
    if (message.style === MessageStyleEnum.Banner && (message.number ?? 0) >= this.standing) this.stand(message);
    // (a banner with nothing in it cleared the banner: a game ends "Passing: pick 3 cards" this way)
    if (message.style === MessageStyleEnum.Banner && !message.title && !message.text) return;
    // v0.57: a message may bring its own sound, or say it is silent
    if (!message.sound || !this.sound.playNamed(message.sound)) this.sound.play('message');
    switch (message.style) {
      case MessageStyleEnum.Title:
        this.title = message;
        break;
      case MessageStyleEnum.Banner:
        break;
      case MessageStyleEnum.Splash:
      case MessageStyleEnum.Strip: {
        if (message.vote && this.asking()) {
          this.addToast(this.votesInWords(message));
          break;
        }
        this.splashQueue.push(message);
        const strips = this.splashQueue.filter(waiting => this.isStrip(waiting)), changes = [...new Set(strips.map(strip => this.changeOf.get(strip)))];
        const over = changes.slice(0, -CHANGES_WAITING);
        this.splashQueue = this.splashQueue.filter(waiting => !this.isStrip(waiting) || !over.includes(this.changeOf.get(waiting)));
        if (!this.splash) this.nextSplash();
        else if (this.isStrip(this.splash) && !this.splashLeaving && this.laterWaits(this.splash)) this.leaveAfter(this.splashShownAt + STRIP_WAITING_MS - Date.now());
        break;
      }
      case MessageStyleEnum.Bubble:
        this.showBubble(message);
        break;
      default:
        this.addToast(message);
    }
  }

  /** At most two toasts on screen (fewer when there is no room for two); the rest wait. */
  private addToast(message: GameMessage) {
    if (this.toasts.length >= TOASTS_AT_ONCE) {
      this.toastQueue.push(message);
      this.hurryToasts();
      return;
    }
    this.toasts = [...this.toasts, message];
    this.newest = message;
    this.placeToastsSoon();
    const length = plainMessageText((message.title ?? '') + (message.text ?? '')).length;
    const normal = Math.min(TOAST_MS + TOAST_PER_CHAR_MS * length, TOAST_MAX_MS);
    this.scheduleToast(message, this.toastQueue.length > 0 ? Math.min(normal, TOAST_WAITING_MS) : normal, Date.now());
  }

  /** The ones on screen go sooner while others wait. */
  private hurryToasts() {
    const now = Date.now();
    this.toastTimers.forEach((t, toast) => {
      const sooner = Math.max(t.shownAt + TOAST_WAITING_MS, now);
      if (sooner < t.endAt) this.scheduleToast(toast, sooner - now, t.shownAt);
    });
  }

  // ---- where the toasts stand (v0.54)

  /** A toast that came and has no place yet: it can still wait its turn when there is no room beside the other. */
  private newest: GameMessage | null = null;
  private barObserver: ResizeObserver | null = null;
  private bar: HTMLElement | null = null;

  /** Once what is on screen is drawn. */
  private placeToastsSoon() {
    requestAnimationFrame(() => this.placeToasts());
  }

  /**
   * Puts the toasts with the turn bar, where no card lies. One that doesn't fit there takes the bar's place for as
   * long as it stays, alone.
   */
  private placeToasts() {
    const table = this.table(), group = this.host.nativeElement.querySelector<HTMLElement>('.toasts');
    if (!table || !group) return;
    if (this.offer) {
      this.placeOffer(table, group);
      return;
    }
    const pills = Array.from(group.children) as HTMLElement[];
    const barEl = table.querySelector<HTMLElement>('.turn-banner'), cornerEl = table.closest('.stage')?.querySelector('.corner');
    this.watchBar(barEl);
    if (pills.length === 0 || pills.length !== this.toasts.length) {
      if (pills.length === 0) {
        table.classList.remove('bar-covered');
        cornerEl?.classList.remove('behind');
      }
      return;
    }
    const {area, box, bar, corner, taken, lane, put} = this.laneOn(table, group, barEl, cornerEl);
    const fits = fitsLane(lane, group.offsetHeight, pills.length);
    if (!fits && pills.length > 1) {
      this.zone.run(() => this.oneToastLess());
      return;
    }
    if (fits || !bar) {
      group.style.top = `${topInLane(lane, bar, group.offsetHeight, pills[0].offsetHeight)}px`;
    } else {
      const over = overBar(lane, area, corner);
      put('over', over.left, over.right);
      group.style.top = `${topOverBar(bar, taken, group.offsetHeight, lane, corner)}px`;
    }
    // Three lines on a phone can reach the corner buttons: they give way for as long as the message stays
    cornerEl?.classList.toggle('behind', !fits && !!corner && cross(box(group)!, corner));
    table.classList.toggle('bar-covered', !fits && !!bar);
    this.newest = null;
    pills.forEach(pill => pill.style.visibility = 'visible');
  }

  /** The messages' lane on the table as it is now; the group of messages is put there. */
  private laneOn(table: HTMLElement, group: HTMLElement, barEl: Element | null, cornerEl: Element | null | undefined) {
    const area = table.getBoundingClientRect();
    const box = (el: Element | null | undefined): Box | null => {
      const r = el?.getBoundingClientRect();
      return r && r.width > 0 ? {left: r.left - area.left, top: r.top - area.top, right: r.right - area.left, bottom: r.bottom - area.top} : null;
    };
    const bar = box(barEl), corner = box(cornerEl);
    const taken = Array.from(table.querySelectorAll('.board-wrap :is(.plate, app-card, .cell-name, .grid-item:not(.unused)), .banner'))
      .map(box).filter((b): b is Box => !!b);
    const lane = toastLane(area, bar, taken, corner, this.panels.turnBarMoved());
    const put = (spot: string, left: number, right: number) => {
      group.className = `toasts ${spot}`;
      group.style.left = `${left}px`;
      group.style.right = `${right}px`;
    };
    put(lane.spot, lane.box.left, Math.max(0, area.width - lane.box.right));
    return {area, box, bar, corner, taken, lane, put};
  }

  // ---- the offer to play the game's music (v0.57)

  /** On the table, for somebody who came to a running game. It gives way to every message, and hides nothing. */
  offer = false;
  private offerTimer: ReturnType<typeof setTimeout> | undefined;
  private offerSince = 0;
  private offerLeft = OFFER_MS;
  private offerTries = 5;

  /** (the tune may come later than the table) */
  private readonly tuneCame = effect(() => {
    if (this.sound.offerMusic()) untracked(() => this.offerMusic());
    else untracked(() => this.putOfferAway());
  });

  /** Offers it while nothing else is said. No room for it: it is tried again a few times, and when the game goes on. */
  private offerMusic() {
    const game = this.lastGame;
    if (this.offer || !game?.started || game.ended || this.asking() || !this.sound.offerMusic()) return;
    if (this.toasts.length || this.toastQueue.length || this.bubbles.length || this.splash || this.title) return;
    this.offer = true;
    this.placeToastsSoon();
  }

  private placeOffer(table: HTMLElement, group: HTMLElement) {
    const pill = group.querySelector<HTMLElement>('.music-offer');
    if (!pill) return;
    const barEl = table.querySelector<HTMLElement>('.turn-banner');
    this.watchBar(barEl);
    const {box, bar, corner, taken, lane} = this.laneOn(table, group, barEl, table.closest('.stage')?.querySelector('.corner'));
    group.style.top = `${topInLane(lane, bar, group.offsetHeight, pill.offsetHeight)}px`;
    const row = box(group), left = (row?.left ?? 0) + pill.offsetLeft, top = (row?.top ?? 0) + pill.offsetTop; // (it pops in: its own box is still small)
    const at: Box = {left, top, right: left + pill.offsetWidth, bottom: top + pill.offsetHeight};
    // (a player who moved the bar has no lane where nothing lies)
    const grip = box(table.closest('.stage')?.querySelector('.grip-top span'));
    if (!bar || !fitsLane(lane, group.offsetHeight, 1) || !hidesNothing(at, [...taken, bar, corner, grip])) {
      this.zone.run(() => this.putOfferAway());
      // A table that is still being laid out has no place yet
      if (this.offerTries-- > 0) this.offerTimer = setTimeout(() => this.zone.run(() => this.offerMusic()), 1000);
      return;
    }
    pill.style.visibility = 'visible';
    if (this.offerSince) return;
    this.offerSince = Date.now();
    this.offerTimer = setTimeout(() => this.zone.run(() => this.putOfferAway()), this.offerLeft);
  }

  /** It goes, and comes back for the rest of its time once the table is quiet; its time over, it was made. */
  private putOfferAway() {
    if (!this.offer) return;
    clearTimeout(this.offerTimer);
    if (this.offerSince) this.offerLeft -= Date.now() - this.offerSince;
    this.offerSince = 0;
    this.offer = false;
    if (this.offerLeft < OFFER_REST_MS) this.sound.musicAsked();
  }

  takeOffer() {
    this.sound.playMusic(true, true);
    this.putOfferAway();
  }

  /** No room for two: the one that just came waits its turn; else (the bar grew) the older one has been read. */
  private oneToastLess() {
    const newest = this.newest;
    if (!newest || !this.toasts.includes(newest)) {
      this.closeToast(this.toasts[0]);
      return;
    }
    this.newest = null;
    this.forgetToast(newest);
    this.toastQueue.unshift(newest);
    this.hurryToasts();
    this.placeToastsSoon();
  }

  /** The bar changes its words (and size) while toasts are up. */
  private watchBar(bar: HTMLElement | null) {
    if (bar === this.bar || typeof ResizeObserver === 'undefined') return;
    this.bar = bar;
    this.barObserver?.disconnect();
    this.barObserver = null;
    if (!bar) return;
    this.barObserver = new ResizeObserver(() => this.placeToastsSoon());
    this.barObserver.observe(bar);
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
      id: ++this.bubbleId, number: message.number, playerId: id, text: message.text, leaving: false, color: message.color, icon: message.icon,
      tail: side === 'above' ? 'up' : side === 'left' ? 'left' : side === 'right' ? 'right' : 'down',
    };
    this.bubbles = [...this.bubbles, bubble];
    const length = plainMessageText(message.text).length;
    bubble.timer = setTimeout(() => this.zone.run(() => this.closeBubble(bubble)),
      Math.min(BUBBLE_MS + BUBBLE_PER_CHAR_MS * length, BUBBLE_MAX_MS));
    requestAnimationFrame(() => this.placeBubbles());
  }

  /** v0.60: a question stands where a vote's result does: then the result is read with the toasts, in words. */
  private readonly votesMakeRoom = effect(() => {
    if (!this.asking()) return;
    untracked(() => {
      const waiting = this.splashQueue.filter(message => message.vote);
      this.splashQueue = this.splashQueue.filter(message => !message.vote);
      if (this.splash?.vote && !this.splashLeaving) {
        waiting.unshift(this.splash);
        this.endSplash();
      }
      waiting.forEach(message => this.addToast(this.votesInWords(message)));
    });
  });

  /** The vote was on own choices or players, not on a yes or no. */
  onChoices(vote: VoteShown): boolean {
    return vote.votes.some(given => given.choice != null) || vote.outcome != null;
  }

  /** What came out of a vote on own choices or players (null: the game's own rules say it). */
  outcomeOf(vote: VoteShown): { text: string, won: boolean } | null {
    if (!vote.outcome) return null;
    const won = vote.votes.find(given => given.won);
    return {text: won?.chosen != null ? seatName(this.lastGame, won.chosen, this.mySeat()) || vote.outcome : vote.outcome, won: !!won};
  }

  private votesInWords(message: GameMessage): GameMessage {
    const vote = message.vote!, came = vote.result ? this.resultWords[vote.result] : this.outcomeOf(vote)?.text;
    const name = (player: number) => seatName(this.lastGame, player, this.mySeat(), 'you');
    const names = (yes: boolean) => vote.votes.filter(given => given.yes === yes).map(given => name(given.player)).join(', ');
    const parts = [came ? `${vote.question} ${came}` : vote.question, ...this.onChoices(vote)
      ? votedFor(vote.votes, name).map(group => `${group.name}: ${group.voters.map(name).join(', ')}`)
      : [names(true) && `Yes: ${names(true)}`, names(false) && `No: ${names(false)}`]];
    return {...message, vote: null, style: MessageStyleEnum.Toast, text: parts.filter(part => part).join(' · ')};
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
    setTimeout(() => this.zone.run(() => {
      this.bubbles = this.bubbles.filter(b => b !== bubble);
      this.offerMusic();
    }), BUBBLE_FADE_MS);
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
    if (!next) {
      this.offerMusic();
      return;
    }
    this.splashShownAt = Date.now();
    const length = (next.title?.length ?? 0) + (next.text?.length ?? 0), strip = this.isStrip(next);
    this.leaveAfter(next.vote ? Math.min(VOTES_MS + MS_PER_VOTE * next.vote.votes.length, VOTES_MAX_MS)
      : strip && this.laterWaits(next) ? STRIP_WAITING_MS
      : Math.min((strip ? STRIP_MS : SPLASH_MS) + SPLASH_PER_CHAR_MS * length, SPLASH_MAX_MS));
  }

  /** A strip or splash of a later change of the game waits behind this one. */
  private laterWaits(shown: GameMessage): boolean {
    return this.splashQueue.some(waiting => this.changeOf.get(waiting)! > this.changeOf.get(shown)!);
  }

  private leaveAfter(ms: number) {
    clearTimeout(this.splashTimer);
    this.splashTimer = setTimeout(() => this.zone.run(() => this.endSplash()), Math.max(0, ms));
  }

  isStrip(message: GameMessage): boolean {
    return message.style === MessageStyleEnum.Strip;
  }

  /** The words on a strip of its own color: white or near black, whichever reads better on it (null: the accent's own ink). */
  stripInk(message: GameMessage): string | null {
    if (!isColor(message.color)) return null;
    return contrastOf('#ffffff', message.color) >= contrastOf('#14110d', message.color) ? '#ffffff' : '#14110d';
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
    this.forgetToast(toast);
    // The next one in line takes the place
    while (this.toasts.length < TOASTS_AT_ONCE && this.toastQueue.length > 0) this.addToast(this.toastQueue.shift()!);
    this.placeToastsSoon();
    this.offerMusic();
  }

  private forgetToast(toast: GameMessage) {
    const t = this.toastTimers.get(toast);
    if (t) clearTimeout(t.timer);
    this.toastTimers.delete(toast);
    this.toasts = this.toasts.filter(x => x !== toast);
  }

  closeBanner() {
    this.banner = null;
    try {
      const numbers = [...this.closed(), this.standing].slice(-CLOSED_KEPT);
      sessionStorage.setItem(CLOSED_KEY, JSON.stringify({room: this.signalrService.userInfo?.roomId, numbers}));
    } catch {
      // A closed store: a reload brings it back.
    }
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
    this.offerMusic();
  }
}
