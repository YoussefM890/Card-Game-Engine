import {computed, effect, inject, Injectable, signal, untracked} from '@angular/core';
import {SignalRService} from './signalr.service';

/**
 * v0.40: how a player has arranged the play screen: full screen, where the side panels sit, and panels they moved.
 * Each player's own choice, kept in this browser for every game (PO, 2026-12-09), apart for each screen shape so a
 * phone held on its side can be set up differently from the desktop.
 */

/** The panels beside the table, in the order they are shown. */
export type PanelId = 'players' | 'variables' | 'host' | 'bots' | 'debug' | 'log';
export const PANEL_ORDER: PanelId[] = ['players', 'variables', 'host', 'bots', 'debug', 'log'];

/**
 * Where the side panel sits: a column beside the table (docked) or hidden until the corner button is pressed
 * (button). (A column floating over the table, a bar on top and sliding in from the edge were dropped by the PO; a
 * stored 'floating' or 'top' loads as the default, a stored 'slide' as 'button'.) A phone has no choice: its panel
 * opens from its button or its grip only.
 */
export type PanelMode = 'docked' | 'button';
export const PANEL_MODES: { id: PanelMode, name: string, icon: string }[] = [
  {id: 'docked', name: 'Docked beside the table', icon: 'view_sidebar'},
  {id: 'button', name: 'Only with the button', icon: 'view_sidebar'},
];

/** v0.42: the size of the text in the side panel and on the copies (the CSS variable --text-scale). */
export const TEXT_SIZES: { scale: number, name: string }[] = [
  {scale: 0.85, name: 'Small'},
  {scale: 1, name: 'Normal'},
  {scale: 1.15, name: 'Large'},
  {scale: 1.3, name: 'Larger'},
];

/** desktop: anything but a phone; upright / side: a phone held upright or on its side. */
export type ScreenShape = 'desktop' | 'upright' | 'side';

/** A side panel's own state: folded to its title. */
export interface PanelLook {
  collapsed?: boolean;
}

/**
 * Players and Variables can also be shown on the table itself, as copies beside the side panel (which keeps them
 * too: PO, 2026-12-09). Each copy is placed, sized and styled by the player.
 */
export type WidgetId = 'players' | 'variables' | 'turn';
/**
 * `bare` (v0.60): it brings its own look, so it has no card, no title and no background of its own; and it is moved, not
 * copied: while it is here the table doesn't show it at its usual place.
 */
export const WIDGETS: { id: WidgetId, title: string, bare?: boolean }[] = [
  {id: 'players', title: 'Players'},
  {id: 'variables', title: 'Variables'},
  {id: 'turn', title: 'Turn bar', bare: true},
];

/**
 * A copy on the table. `at`: where, as a share of the room left around it (0 left/top, 1 right/bottom), so it keeps
 * its corner whatever the table's size. `size`: set by the player (px), else as big as its text. `background`: 0 (none,
 * only the text) to 1. `minimal`: no title, only the lines.
 */
export interface WidgetLook {
  shown?: boolean;
  at?: { x: number, y: number };
  size?: { w: number, h: number } | null;
  background?: number;
  minimal?: boolean;
}

/** Where a copy first appears: Players at the top left, Variables under the corner buttons on the right. */
const WIDGET_START: Record<WidgetId, { x: number, y: number }> = {players: {x: 0, y: 0}, variables: {x: 1, y: 0.1}, turn: {x: 0.5, y: 0.03}};

/**
 * v0.42: on a phone a copy first appears where it covers neither the turn banner (top centre), the corner buttons (top
 * right) nor the action buttons (the bottom row upright, the right column on its side): low at the edges.
 */
const PHONE_WIDGET_START: Record<'upright' | 'side', Record<WidgetId, { x: number, y: number }>> = {
  upright: {players: {x: 0, y: 1}, variables: {x: 1, y: 1}, turn: {x: 0.5, y: 0.08}},
  side: {players: {x: 0, y: 0.45}, variables: {x: 0, y: 1}, turn: {x: 0.5, y: 0.03}},
};

export interface ShapeSettings {
  fullScreen: boolean;
  mode: PanelMode;
  /** v0.42: text size in the panels and on the copies (0.85 to 1.3). */
  textScale: number;
  panels: Partial<Record<PanelId, PanelLook>>;
  widgets: Partial<Record<WidgetId, WidgetLook>>;
  /** Copies on the table snap to the table's edges and middle, and to each other, while they are moved. */
  snap: boolean;
}

export type TablePanelsSettings = Record<ScreenShape, ShapeSettings>;

/**
 * Today's play screen on a desktop; phones keep the panels out of the way until asked for (v0.40 plan C). A phone on
 * its side starts in full screen (v0.42): the top bar would take an eighth of its height from the cards.
 */
const DEFAULTS: TablePanelsSettings = {
  desktop: {fullScreen: false, mode: 'docked', textScale: 1, panels: {}, widgets: {}, snap: true},
  upright: {fullScreen: false, mode: 'button', textScale: 0.85, panels: {}, widgets: {}, snap: true},
  side: {fullScreen: true, mode: 'button', textScale: 0.85, panels: {}, widgets: {}, snap: true},
};

/** The screen shape now. A phone: a touch screen whose short side is under 600 px (as the v0.39 turn hint). */
export function screenShape(): ScreenShape {
  if (typeof window === 'undefined') return 'desktop';
  const touch = window.matchMedia?.('(pointer: coarse)').matches;
  const phone = touch && Math.min(screen.width, screen.height) < 600;
  // A small window held on its side is laid out like a phone on its side by the styles (v0.39), so it counts as one.
  const sideLayout = window.matchMedia?.('(max-height: 500px) and (orientation: landscape)').matches;
  if (phone) return window.matchMedia('(orientation: portrait)').matches ? 'upright' : 'side';
  return sideLayout ? 'side' : 'desktop';
}

/**
 * A touch phone whose browser has a way to hold the screen upright or on its side. Whether it does so now is known only by
 * trying: most want their own full screen first, an installed app may do without on some phones.
 */
function canLockScreen(): boolean {
  return typeof window !== 'undefined' && typeof (screen?.orientation as any)?.lock === 'function'
    && !!window.matchMedia?.('(pointer: coarse)').matches;
}

/** So long (ms) a phone may take to turn its screen; some never answer. */
const TURN_TAKES = 4000;

@Injectable({providedIn: 'root'})
export class TablePanelsService {
  private readonly room = inject(SignalRService);
  private readonly OWN = 'cge-table-panels';
  /** v0.63: a table to practise at is arranged for itself: what is put on it there lies on no other table, and the other way round. */
  private readonly key = computed(() => this.room.practice() ? this.OWN + '-practice' : this.OWN);

  private readonly all = signal<TablePanelsSettings>(this.load());
  readonly shape = signal<ScreenShape>(screenShape());

  /** The settings for the screen in use. */
  readonly current = computed(() => this.all()[this.shape()]);

  /** A phone, upright or on its side: no choice of where the side panel sits; it opens from its button or grip. */
  readonly phone = computed(() => this.shape() !== 'desktop');
  /** Where the side panel sits now (a phone always has it hidden until opened). */
  readonly mode = computed<PanelMode>(() => this.phone() ? 'button' : this.current().mode);
  readonly textScale = computed(() => this.current().textScale);

  /**
   * v0.42: a game is being played (set by the play screen): on a phone the app's top bar then stays away until it is
   * pulled down, and the table takes its room.
   */
  readonly gameOn = signal(false);
  readonly barHidden = computed(() => this.phone() && this.gameOn());

  /**
   * v0.41, Fill the table on this screen: every player starts with the game's own setting (its board.fill) and may
   * switch it for themselves while they play that game. Not saved: the next game, or the next visit, starts from the
   * game's setting again. On a phone every game starts with it on (v0.42): the screen is too small to leave table
   * unused, and a hand a finger can pick from matters more than card-shaped squares. The free space (v0.61, board.freeSpace)
   * goes the same way; it says something only while the table is filled and the game's gaps are smaller than usual (`hasFreeSpace`).
   */
  readonly playing = signal('');
  readonly gameFills = signal(false);
  readonly gameFreeSpace = signal(true);
  readonly smallGaps = signal(false);
  private readonly ownSize = signal<{game: string, fill?: boolean, freeSpace?: boolean}>({game: ''});
  private readonly sizeNow = computed(() => this.ownSize().game === this.playing() ? this.ownSize() : null);
  readonly fillTable = computed(() => this.sizeNow()?.fill ?? (this.gameFills() || this.shape() !== 'desktop'));
  readonly freeSpace = computed(() => this.sizeNow()?.freeSpace ?? this.gameFreeSpace());
  readonly hasFreeSpace = computed(() => this.fillTable() && this.smallGaps());

  setFillTable(on: boolean): void {
    this.ownSize.set({...this.sizeNow(), game: this.playing(), fill: on});
  }

  setFreeSpace(on: boolean): void {
    this.ownSize.set({...this.sizeNow(), game: this.playing(), freeSpace: on});
  }

  /** v0.42: the game has player variables shown to players (set by the Players panel); phones then show scores first. */
  readonly scoresShown = signal(false);

  /** Arrange mode: the copies on the table can be moved, sized and styled (not saved). */
  readonly arranging = signal(false);

  /** Full screen: the top bar was brought back over the table (not saved). */
  readonly topBarShown = signal(false);

  /** A one-time tip shown on entering full screen where the browser can't hide its own bar (iPhone). */
  readonly tip = signal<string | null>(null);
  private readonly TIP_KEY = 'cge-full-screen-tip';

  /** The browser's own full screen was asked for by us: leaving it leaves the app's full screen too. */
  private browserFullScreen = false;

  constructor() {
    effect(() => {
      this.key();
      untracked(() => this.all.set(this.load()));
    });
    if (typeof document === 'undefined') return;
    // Watched here, not by the play screen: the phone may be turned or folded on any page before a game opens
    window.addEventListener('resize', () => this.refreshShape());
    window.matchMedia?.('(pointer: coarse)').addEventListener?.('change', () => this.refreshShape());
    document.addEventListener('fullscreenchange', () => {
      if (document.fullscreenElement) return;
      if (this.browserFullScreen && this.current().fullScreen) this.change({fullScreen: false});
      this.browserFullScreen = false;
    });
  }

  /** Re-reads the screen shape (window resized, phone turned or folded, a mouse connected). */
  refreshShape(): void {
    const shape = screenShape();
    if (shape !== this.shape()) this.shape.set(shape);
  }

  /**
   * Full screen on or off. On, it also asks the browser's own full screen where it is allowed (it must come from a
   * click or a key); an iPhone's Safari has none for a page, so it gets a tip once instead.
   */
  setFullScreen(on: boolean): void {
    this.topBarShown.set(false);
    this.change({fullScreen: on});
    if (!on) this.letGoOfScreen();
    if (typeof document === 'undefined') return;
    const root = document.documentElement;
    if (on && !document.fullscreenElement && root.requestFullscreen && document.fullscreenEnabled) {
      this.browserFullScreen = true;
      root.requestFullscreen({navigationUI: 'hide'}).catch(() => this.browserFullScreen = false);
    } else if (on && !document.fullscreenEnabled) {
      this.showTipOnce();
    } else if (!on && document.fullscreenElement && this.browserFullScreen) {
      this.browserFullScreen = false;
      document.exitFullscreen?.().catch(() => undefined);
    }
  }

  /**
   * v0.43: the screen can be turned from a button, for players who keep their phone's auto-rotate off. Only where the
   * browser has a way to hold the screen (Android; an iPhone gives a page none, so the button is not shown there). A
   * failed try never takes the button away: the next one may work, and an installed app stays open for days. Asked anew
   * on every look, so it can't keep an old answer.
   */
  canTurn(): boolean {
    return this.phone() && canLockScreen();
  }

  /** The screen is being turned: another tap waits (a second turn would cancel the first). */
  private turning = false;
  /** The screen is held without the browser's full screen, so nothing but this page lets go of it. */
  private heldAlone = false;

  /** Turns the screen the other way, or the way asked for. Must come from a tap (it enters full screen first). */
  async turnScreen(to?: 'upright' | 'side'): Promise<void> {
    if (this.turning || !canLockScreen()) return;
    this.turning = true;
    this.tip.set(null); // what an earlier try said
    const target = to ?? (window.matchMedia('(orientation: portrait)').matches ? 'side' : 'upright');
    const entered = await this.enterFullScreen();
    this.heldAlone = !document.fullscreenElement;
    try {
      // Also without full screen: an installed app may be allowed to. The phone's own answer is the only sure one.
      await Promise.race([
        (screen.orientation as any).lock(target === 'side' ? 'landscape' : 'portrait'),
        new Promise((_, late) => setTimeout(() => late(new Error('The phone did not answer')), TURN_TAKES)),
      ]);
      this.topBarShown.set(false);
      // The turned screen is another shape with its own settings: it is in full screen too (the browser lets go of
      // the screen when full screen is left, and the fullscreenchange listener above then switches this off again).
      this.change({fullScreen: true}, target);
    } catch (problem) {
      console.warn('Turn screen:', problem);
      if (entered) {
        this.browserFullScreen = false;
        document.exitFullscreen?.().catch(() => undefined);
      }
      this.say((problem as DOMException)?.name === 'NotSupportedError'
        ? 'This phone does not let the app turn the screen. Switch on auto-rotate and turn the phone.'
        : 'The screen did not turn this time. Try again, or switch on auto-rotate and turn the phone.');
    } finally {
      this.turning = false;
    }
  }

  /** Asks for the browser's full screen; false when it was on already or is refused. */
  private async enterFullScreen(): Promise<boolean> {
    if (document.fullscreenElement || !document.fullscreenEnabled) return false;
    this.browserFullScreen = true;
    try {
      await document.documentElement.requestFullscreen({navigationUI: 'hide'});
      return true;
    } catch {
      return this.browserFullScreen = false;
    }
  }

  /** Gives a screen held without full screen back to the phone (with full screen, leaving that does it). */
  letGoOfScreen(): void {
    if (!this.heldAlone) return;
    this.heldAlone = false;
    screen.orientation.unlock?.();
  }

  private say(text: string): void {
    this.tip.set(text);
    setTimeout(() => { if (this.tip() === text) this.tip.set(null); }, 8000);
  }

  private showTipOnce(): void {
    const ios = /iPhone|iPad|iPod/.test(navigator.userAgent) ||
      (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    const standalone = (navigator as any).standalone === true;
    if (!ios || standalone || localStorage.getItem(this.TIP_KEY)) return;
    localStorage.setItem(this.TIP_KEY, 'shown');
    this.say('Tip: Share, then Add to Home Screen, plays without Safari\'s bar.');
  }

  setMode(mode: PanelMode): void {
    this.change({mode});
  }

  setTextScale(scale: number): void {
    this.change({textScale: scale});
  }

  look(id: PanelId): PanelLook {
    return this.current().panels[id] ?? {};
  }

  setLook(id: PanelId, change: Partial<PanelLook>): void {
    const panels = {...this.current().panels, [id]: {...this.look(id), ...change}};
    this.change({panels});
  }

  widget(id: WidgetId): WidgetLook {
    return this.current().widgets[id] ?? {};
  }

  widgetAt(id: WidgetId): { x: number, y: number } {
    const shape = this.shape();
    return this.widget(id).at ?? (shape === 'desktop' ? WIDGET_START[id] : PHONE_WIDGET_START[shape][id]);
  }

  widgetBackground(id: WidgetId): number {
    const value = this.widget(id).background;
    return typeof value === 'number' ? Math.min(1, Math.max(0, value)) : 1;
  }

  setWidget(id: WidgetId, change: Partial<WidgetLook>): void {
    const widgets = {...this.current().widgets, [id]: {...this.widget(id), ...change}};
    this.change({widgets});
  }

  /** v0.60: the player put the turn bar somewhere else: the table doesn't show it at its usual place. */
  readonly turnBarMoved = computed(() => !!this.current().widgets.turn?.shown);

  /** The copies back to where, how big and how they first appear (still shown); the turn bar back to its usual place. */
  resetWidgets(): void {
    const widgets: Partial<Record<WidgetId, WidgetLook>> = {};
    for (const {id, bare} of WIDGETS) if (!bare && this.widget(id).shown) widgets[id] = {shown: true};
    this.change({widgets});
  }

  setSnap(on: boolean): void {
    this.change({snap: on});
  }

  private change(change: Partial<ShapeSettings>, shape: ScreenShape = this.shape()): void {
    const next = {...this.all(), [shape]: {...this.all()[shape], ...change}};
    this.all.set(next);
    try {
      localStorage.setItem(this.key(), JSON.stringify(next));
    } catch {
      // A full or blocked storage: the choice still holds until the page is left.
    }
  }

  private load(): TablePanelsSettings {
    const settings: TablePanelsSettings = structuredClone(DEFAULTS);
    try {
      const stored = JSON.parse(localStorage.getItem(this.key()) ?? 'null');
      for (const shape of Object.keys(DEFAULTS) as ScreenShape[]) {
        const s = stored?.[shape];
        if (!s || typeof s !== 'object') continue;
        if (typeof s.fullScreen === 'boolean') settings[shape].fullScreen = s.fullScreen;
        if (s.mode === 'top') settings[shape].mode = 'docked';
        else if (s.mode === 'slide') settings[shape].mode = 'button';
        else if (PANEL_MODES.some(m => m.id === s.mode)) settings[shape].mode = s.mode;
        if (TEXT_SIZES.some(t => t.scale === s.textScale)) settings[shape].textScale = s.textScale;
        if (s.panels && typeof s.panels === 'object') settings[shape].panels = s.panels;
        if (s.widgets && typeof s.widgets === 'object') settings[shape].widgets = s.widgets;
        if (typeof s.snap === 'boolean') settings[shape].snap = s.snap;
      }
    } catch {
      // A broken value falls back to the defaults.
    }
    return settings;
  }
}
