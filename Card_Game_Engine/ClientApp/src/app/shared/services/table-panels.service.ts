import {computed, Injectable, signal} from '@angular/core';

/**
 * v0.40: how a player has arranged the play screen: full screen, where the side panels sit, and panels they moved.
 * Each player's own choice, kept in this browser for every game (PO, 2026-12-09), apart for each screen shape so a
 * phone held on its side can be set up differently from the desktop.
 */

/** The panels beside the table, in the order they are shown. */
export type PanelId = 'players' | 'variables' | 'host' | 'bots' | 'debug' | 'log';
export const PANEL_ORDER: PanelId[] = ['players', 'variables', 'host', 'bots', 'debug', 'log'];

/**
 * Where the side panel sits: a column beside the table (docked), a bar along the top of the table (top), or hidden
 * until the pointer reaches the right edge or the corner button is pressed (slide), or
 * the same but only from the corner button, never the edge (button, PO). (A column floating over the
 * table was dropped by the PO; a stored 'floating' loads as the default.)
 */
export type PanelMode = 'docked' | 'top' | 'slide' | 'button';
export const PANEL_MODES: { id: PanelMode, name: string, icon: string }[] = [
  {id: 'docked', name: 'Docked beside the table', icon: 'view_sidebar'},
  {id: 'top', name: 'A bar on top', icon: 'view_day'},
  {id: 'slide', name: 'Slide in from the edge', icon: 'last_page'},
  {id: 'button', name: 'Only with the button', icon: 'view_sidebar'},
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
export type WidgetId = 'players' | 'variables';
export const WIDGETS: { id: WidgetId, title: string }[] = [
  {id: 'players', title: 'Players'},
  {id: 'variables', title: 'Variables'},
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
const WIDGET_START: Record<WidgetId, { x: number, y: number }> = {players: {x: 0, y: 0}, variables: {x: 1, y: 0.1}};

export interface ShapeSettings {
  fullScreen: boolean;
  mode: PanelMode;
  panels: Partial<Record<PanelId, PanelLook>>;
  widgets: Partial<Record<WidgetId, WidgetLook>>;
  /** Copies on the table snap to the table's edges and middle, and to each other, while they are moved. */
  snap: boolean;
}

export type TablePanelsSettings = Record<ScreenShape, ShapeSettings>;

/** Today's play screen on a desktop; phones keep the panels out of the way until asked for (v0.40 plan C). */
const DEFAULTS: TablePanelsSettings = {
  desktop: {fullScreen: false, mode: 'docked', panels: {}, widgets: {}, snap: true},
  upright: {fullScreen: false, mode: 'slide', panels: {}, widgets: {}, snap: true},
  side: {fullScreen: false, mode: 'slide', panels: {}, widgets: {}, snap: true},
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

@Injectable({providedIn: 'root'})
export class TablePanelsService {
  private readonly KEY = 'cge-table-panels';

  private readonly all = signal<TablePanelsSettings>(this.load());
  readonly shape = signal<ScreenShape>(screenShape());

  /** The settings for the screen in use. */
  readonly current = computed(() => this.all()[this.shape()]);

  /**
   * v0.41, Fill the table on this screen: every player starts with the game's own setting (its board.fill) and may
   * switch it for themselves while they play that game. Not saved: the next game, or the next visit, starts from the
   * game's setting again.
   */
  readonly playing = signal('');
  readonly gameFills = signal(false);
  private readonly fillChoice = signal<{game: string, on: boolean} | null>(null);
  readonly fillTable = computed(() => {
    const choice = this.fillChoice();
    return choice && choice.game === this.playing() ? choice.on : this.gameFills();
  });

  setFillTable(on: boolean): void {
    this.fillChoice.set({game: this.playing(), on});
  }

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
    if (typeof document === 'undefined') return;
    document.addEventListener('fullscreenchange', () => {
      if (document.fullscreenElement) return;
      if (this.browserFullScreen && this.current().fullScreen) this.change({fullScreen: false});
      this.browserFullScreen = false;
    });
  }

  /** Re-reads the screen shape (window resized, phone turned). */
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

  private showTipOnce(): void {
    const ios = /iPhone|iPad|iPod/.test(navigator.userAgent) ||
      (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    const standalone = (navigator as any).standalone === true;
    if (!ios || standalone || localStorage.getItem(this.TIP_KEY)) return;
    localStorage.setItem(this.TIP_KEY, 'shown');
    this.tip.set('Tip: Share, then Add to Home Screen, plays without Safari\'s bar.');
    setTimeout(() => this.tip.set(null), 8000);
  }

  setMode(mode: PanelMode): void {
    this.change({mode});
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
    return this.widget(id).at ?? WIDGET_START[id];
  }

  widgetBackground(id: WidgetId): number {
    const value = this.widget(id).background;
    return typeof value === 'number' ? Math.min(1, Math.max(0, value)) : 1;
  }

  setWidget(id: WidgetId, change: Partial<WidgetLook>): void {
    const widgets = {...this.current().widgets, [id]: {...this.widget(id), ...change}};
    this.change({widgets});
  }

  /** The copies back to where, how big and how they first appear (still shown). */
  resetWidgets(): void {
    const widgets: Partial<Record<WidgetId, WidgetLook>> = {};
    for (const {id} of WIDGETS) if (this.widget(id).shown) widgets[id] = {shown: true};
    this.change({widgets});
  }

  setSnap(on: boolean): void {
    this.change({snap: on});
  }

  private change(change: Partial<ShapeSettings>): void {
    const shape = this.shape();
    const next = {...this.all(), [shape]: {...this.all()[shape], ...change}};
    this.all.set(next);
    try {
      localStorage.setItem(this.KEY, JSON.stringify(next));
    } catch {
      // A full or blocked storage: the choice still holds until the page is left.
    }
  }

  private load(): TablePanelsSettings {
    const settings: TablePanelsSettings = structuredClone(DEFAULTS);
    try {
      const stored = JSON.parse(localStorage.getItem(this.KEY) ?? 'null');
      for (const shape of Object.keys(DEFAULTS) as ScreenShape[]) {
        const s = stored?.[shape];
        if (!s || typeof s !== 'object') continue;
        if (typeof s.fullScreen === 'boolean') settings[shape].fullScreen = s.fullScreen;
        if (PANEL_MODES.some(m => m.id === s.mode)) settings[shape].mode = s.mode;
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
