import {
  Component, computed, contentChildren, Directive, effect, ElementRef, HostListener, inject, input, OnDestroy, output, signal,
  TemplateRef, viewChild
} from '@angular/core';
import {NgTemplateOutlet} from '@angular/common';
import {MatIcon} from '@angular/material/icon';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {MatTooltip} from '@angular/material/tooltip';
import {TablePanelComponent} from './table-panel.component';
import {PANEL_MODES, PANEL_ORDER, PanelId, TablePanelsService, TEXT_SIZES, WidgetId, WIDGETS} from '../../shared/services/table-panels.service';
import {TableWidgetComponent} from './table-widget.component';
import {Box, freeSpot} from './free-spot';
import {SignalRService} from '../../shared/services/signalr.service';

/** One panel's content, written where the play screen has its data: `<ng-template tablePanel="log" title="...">`. */
@Directive({selector: 'ng-template[tablePanel]'})
export class TablePanelDirective {
  /** (An id only WIDGETS has, like the turn bar: it is no panel, it can only be put on the table.) */
  readonly id = input.required<PanelId | WidgetId>({alias: 'tablePanel'});
  readonly title = input.required<string>();
  readonly template = inject(TemplateRef);
}

/** The smallest a copy can be made (px), and how near an edge must be to snap to it. */
const MIN_W = 130;
const MIN_H = 48;
const SNAP = 10;
/** A finger dragged this far (px) on a grip opens it; on the open panel or bar, closes it. */
const DRAG = 24;

/** What a copy doesn't cover where it first lies. */
const TAKEN = '[data-cell-id], .corner, .dock, .turn-banner, app-seat-plates > *';

const share = (value: number, room: number) => room <= 0 ? 0 : Math.min(1, Math.max(0, value / room));

/** One edge (px) snapped to the nearest target within SNAP, else as it is. */
function snapEdge(value: number, targets: number[]): number {
  let best = value;
  let distance = SNAP + 1;
  for (const target of targets) {
    const d = Math.abs(target - value);
    if (d < distance) {
      best = target;
      distance = d;
    }
  }
  return best;
}

/**
 * A box's start (left or top, px) snapped: either of its edges or its middle to the table's edges or middle, or its
 * edges to another copy's edges (side by side or lined up).
 */
function snapTo(start: number, length: number, room: number, others: [number, number][]): number {
  const targets = [0, room, room / 2, ...others.flat()];
  const candidates = [
    snapEdge(start, targets) - start,
    snapEdge(start + length, targets) - (start + length),
    snapEdge(start + length / 2, [room / 2]) - (start + length / 2),
  ].filter(shift => shift !== 0);
  if (!candidates.length) return start;
  return start + candidates.reduce((a, b) => Math.abs(b) < Math.abs(a) ? b : a);
}

/**
 * v0.40: lays out the table (projected), the side panel where its mode says (docked beside the table, or opened from
 * the corner button; on a phone also from a grip on the right edge) and, apart from it, the copies of Players and Variables
 * the player put on the table (moved, sized, snapped). Also the corner controls: the menu, full screen and, in full
 * screen, the top bar. On a phone in a game the app's top bar is pulled down from a grip at the top centre.
 */
@Component({
  selector: 'app-table-panels',
  imports: [NgTemplateOutlet, MatIcon, MatMenu, MatMenuItem, MatMenuTrigger, MatTooltip, TablePanelComponent, TableWidgetComponent],
  templateUrl: './table-panels.component.html',
  styleUrls: ['./table-panels.component.scss', './table-panels-notes.scss'],
})
export class TablePanelsComponent implements OnDestroy {
  readonly panels = inject(TablePanelsService);
  /** What the game told its host (empty for everyone else): the corner's notes button shows while there are any. */
  readonly notes = inject(SignalRService).gameNotes;
  /** Some step broke and was skipped (the button turns red); otherwise the notes are only things to check. */
  readonly broken = computed(() => this.notes().some(n => !n.check));
  readonly modes = PANEL_MODES;
  readonly sizes = TEXT_SIZES;

  private readonly stage = viewChild.required<ElementRef<HTMLElement>>('stage');
  private readonly written = contentChildren(TablePanelDirective);

  /** The side panel: every panel the play screen has now, in their usual order. */
  readonly flow = computed(() => PANEL_ORDER.map(id => this.written().find(p => p.id() === id)).filter(p => !!p));

  /** Players, Variables (when the game has variables) and the turn bar: what can be put on the table. */
  readonly offered = computed(() => WIDGETS
    .map(w => ({...w, template: this.written().find(d => d.id() === w.id)?.template}))
    .filter(w => !!w.template));

  /** The game is being played (not the lobby before it): only then are the copies on the table drawn. */
  readonly started = input(true);

  /** v0.54: the game says how it is played: the corner has a button for it. */
  readonly hasRules = input(false);
  readonly showRules = output<void>();

  /** The copies on the table now. None in the lobby: there is nothing to read yet and they lie over the seats. */
  readonly widgets = computed(() => {
    this.panels.current();
    if (!this.started()) return [];
    return this.offered().filter(w => this.panels.widget(w.id).shown);
  });

  readonly mode = this.panels.mode;
  /** The side panel is hidden until opened (Only with the button, and always on a phone). */
  readonly sliding = computed(() => this.mode() === 'button');
  /** The debugger needs a wider column. */
  readonly wide = computed(() => this.flow().some(p => p.id() === 'debug'));

  /** A copy being moved or sized: where and how big it is now (saved when it is let go). */
  readonly live = signal<{ id: WidgetId, at: { x: number, y: number }, size: { w: number, h: number } | null } | null>(null);

  /** v0.63: where the copies lie that the player hasn't moved himself, on a desktop: inside the table, where nothing else is. */
  private readonly found = signal<Partial<Record<WidgetId, { x: number, y: number }>>>({});
  /** The table, or the board on it, has another size: they look for their place again. */
  private readonly resized = new ResizeObserver(() => this.seek());

  /** The side panel (when it is hidden until asked for) is open. */
  readonly open = signal(false);
  private stopDrag: (() => void) | null = null;
  /** A drag that started on a grip, the open panel or the shown top bar (see onPointerDown). */
  private swipe: { kind: 'panel-grip' | 'panel' | 'bar-grip' | 'bar', x: number, y: number } | null = null;

  constructor() {
    // The text size reaches the panels, the copies and the game's messages through one variable on the page.
    effect(() => document.documentElement.style.setProperty('--text-scale', String(this.panels.textScale())));
    effect(onCleanup => {
      this.widgets();
      const drawn = setTimeout(() => {
        const stage = this.stage().nativeElement;
        this.resized.disconnect();
        for (const it of [stage, stage.querySelector('app-grid')]) if (it) this.resized.observe(it);
      });
      onCleanup(() => clearTimeout(drawn));
    });
  }

  ngOnDestroy(): void {
    document.documentElement.style.removeProperty('--text-scale');
    this.stopDrag?.();
    this.resized.disconnect();
    this.panels.arranging.set(false);
  }

  /** Where a copy is: shares of the room around it, so it keeps its corner when the table changes size. */
  place(id: WidgetId): { x: number, y: number } {
    const live = this.live();
    return live?.id === id ? live.at : this.panels.widget(id).at ?? this.found()[id] ?? this.panels.widgetAt(id);
  }

  private seek() {
    const stage = this.stage().nativeElement, room = stage.getBoundingClientRect(), table = stage.querySelector('.play-table');
    if (this.panels.phone() || !table || !room.width) return this.found.set({});
    const boxOf = (it: Element): Box => {
      const {left, top, right, bottom} = it.getBoundingClientRect();
      return {left: left - room.left, top: top - room.top, right: right - room.left, bottom: bottom - room.top};
    };
    const taken = [...stage.querySelectorAll(TAKEN)].map(boxOf).filter(it => it.right > it.left), found: Partial<Record<WidgetId, { x: number, y: number }>> = {};
    const size = {w: room.width, h: room.height, round: parseFloat(getComputedStyle(table).borderTopLeftRadius) || 0};
    for (const {id, bare} of this.widgets()) {
      const it = this.boxOf(id);
      if (!it || bare) continue;
      const at = this.panels.widgetAt(id), free = [room.width - it.width, room.height - it.height];
      const spot = this.panels.widget(id).at ? null : freeSpot(size, {w: it.width, h: it.height}, {left: at.x * free[0], top: at.y * free[1]}, taken);
      if (spot) found[id] = {x: share(spot.left, free[0]), y: share(spot.top, free[1])};
      const {left, top} = spot ?? {left: at.x * free[0], top: at.y * free[1]};
      taken.push({left, top, right: left + it.width, bottom: top + it.height});
    }
    if (JSON.stringify(found) !== JSON.stringify(this.found())) this.found.set(found);
  }

  sizeOf(id: WidgetId): { w: number, h: number } | null {
    const live = this.live();
    return live?.id === id ? live.size : this.panels.widget(id).size ?? null;
  }

  setMode(mode: typeof PANEL_MODES[number]['id']) {
    this.open.set(false);
    this.panels.setMode(mode);
  }

  /** A text size from the menu (the menu stays open to see it work). */
  setSize(event: Event, scale: number) {
    event.stopPropagation();
    this.panels.setTextScale(scale);
  }

  toggleArrange() {
    // On a phone the side panel would hide the copies being arranged: it closes (the desktop keeps it open to see).
    if (!this.panels.arranging() && this.panels.phone()) this.open.set(false);
    this.panels.arranging.set(!this.panels.arranging());
  }

  /** A copy on or off the table (the menu stays open: the click doesn't reach it). */
  toggleWidget(event: Event, id: WidgetId) {
    event.stopPropagation();
    this.panels.setWidget(id, {shown: !this.panels.widget(id).shown});
  }

  /** v0.60: the turn bar is ticked to be moved: arranging starts at once. Taken off, it is back at its usual place. */
  moveTurnBar() {
    const shown = !this.panels.widget('turn').shown;
    this.panels.setWidget('turn', {shown});
    if (shown && !this.panels.arranging()) this.toggleArrange();
  }

  toggleSnap(event: Event) {
    event.stopPropagation();
    this.panels.setSnap(!this.panels.current().snap);
  }

  toggleFullScreen() {
    this.panels.setFullScreen(!this.panels.current().fullScreen);
  }

  toggleFill(event: Event) {
    event.stopPropagation();
    this.panels.setFillTable(!this.panels.fillTable());
  }

  toggleFreeSpace(event: Event) {
    event.stopPropagation();
    this.panels.setFreeSpace(!this.panels.freeSpace());
  }

  // ---------- the side panel and the top bar, opened from the corner or by a finger ----------
  toggleOpen() {
    this.open.set(!this.open());
  }

  /** The backdrop under an open panel or the shown top bar: closes it and takes the tap, so nothing under it is hit. */
  closeOverlays() {
    this.open.set(false);
    this.panels.topBarShown.set(false);
  }

  /** A grip: a tap opens it (a drag is told apart in onPointerUp). */
  gripDown(event: PointerEvent, kind: 'panel-grip' | 'bar-grip') {
    event.stopPropagation();
    this.swipe = {kind, x: event.clientX, y: event.clientY};
  }

  gripClick(kind: 'panel-grip' | 'bar-grip') {
    if (kind === 'panel-grip') this.open.set(true);
    else this.panels.topBarShown.set(true);
  }

  // ---------- moving and sizing a copy (arrange mode) ----------
  /** Moves a copy with the pointer, kept inside the table, snapped to its edges and middle and to the other copy. */
  grab(id: WidgetId, event: PointerEvent) {
    event.preventDefault();
    const box = this.boxOf(id);
    if (!box) return;
    const offsetX = event.clientX - box.left;
    const offsetY = event.clientY - box.top;
    const size = this.sizeOf(id);
    this.track(id, (x, y) => {
      const stage = this.stage().nativeElement.getBoundingClientRect();
      let left = x - offsetX - stage.left;
      let top = y - offsetY - stage.top;
      if (this.panels.current().snap) {
        const others = this.otherBoxes(id, stage);
        left = snapTo(left, box.width, stage.width, others.map(o => [o.left, o.right]));
        top = snapTo(top, box.height, stage.height, others.map(o => [o.top, o.bottom]));
      }
      return {at: {x: share(left, stage.width - box.width), y: share(top, stage.height - box.height)}, size};
    });
  }

  /** Sizes a copy from its bottom right corner; its top left corner stays. */
  resize(id: WidgetId, event: PointerEvent) {
    event.preventDefault();
    const box = this.boxOf(id);
    if (!box) return;
    const startX = event.clientX;
    const startY = event.clientY;
    this.track(id, (x, y) => {
      const stage = this.stage().nativeElement.getBoundingClientRect();
      const left = box.left - stage.left;
      const top = box.top - stage.top;
      let right = left + Math.max(MIN_W, box.width + x - startX);
      let bottom = top + Math.max(MIN_H, box.height + y - startY);
      if (this.panels.current().snap) {
        const others = this.otherBoxes(id, stage);
        right = snapEdge(right, [stage.width, stage.width / 2, ...others.flatMap(o => [o.left, o.right])]);
        bottom = snapEdge(bottom, [stage.height, stage.height / 2, ...others.flatMap(o => [o.top, o.bottom])]);
      }
      const w = Math.round(Math.min(stage.width - left, Math.max(MIN_W, right - left)));
      const h = Math.round(Math.min(stage.height - top, Math.max(MIN_H, bottom - top)));
      return {at: {x: share(left, stage.width - w), y: share(top, stage.height - h)}, size: {w, h}};
    });
  }

  private boxOf(id: WidgetId): DOMRect | null {
    return this.stage().nativeElement.querySelector(`app-table-widget[data-widget="${id}"]`)?.getBoundingClientRect() ?? null;
  }

  /** The other copies' edges, measured from the table's top left. */
  private otherBoxes(id: WidgetId, stage: DOMRect) {
    return [...this.stage().nativeElement.querySelectorAll('app-table-widget')]
      .filter(el => el.getAttribute('data-widget') !== id)
      .map(el => el.getBoundingClientRect())
      .map(r => ({left: r.left - stage.left, right: r.right - stage.left, top: r.top - stage.top, bottom: r.bottom - stage.top}));
  }

  /** Follows the pointer until it is let go, then saves where (and how big) the copy ended. */
  private track(id: WidgetId, at: (x: number, y: number) => { at: { x: number, y: number }, size: { w: number, h: number } | null }) {
    const onMove = (e: PointerEvent) => this.live.set({id, ...at(e.clientX, e.clientY)});
    const onUp = () => {
      const live = this.live();
      this.stopDrag?.();
      if (live) this.panels.setWidget(id, {at: live.at, size: live.size});
      this.live.set(null);
    };
    this.stopDrag?.();
    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', onUp);
    window.addEventListener('pointercancel', onUp);
    this.stopDrag = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', onUp);
      window.removeEventListener('pointercancel', onUp);
      this.stopDrag = null;
    };
  }

  // ---------- page events ----------
  /**
   * A press outside the table closes the open panel, and outside the top bar (full screen) hides it. It also notes
   * where a drag starts: on a grip (pulls it out), on the open panel (to the right closes it) or on the shown top bar
   * (upward closes it).
   */
  @HostListener('document:pointerdown', ['$event'])
  onPointerDown(event: PointerEvent) {
    const target = event.target as HTMLElement;
    if (target?.closest?.('.cdk-overlay-container')) return; // a menu or dialog of the panels or the top bar
    this.swipe = null;
    if (this.open() && target?.closest?.('.slide-col')) this.swipe = {kind: 'panel', x: event.clientX, y: event.clientY};
    else if (this.panels.topBarShown() && target?.closest?.('app-nav')) this.swipe = {kind: 'bar', x: event.clientX, y: event.clientY};
    // Inside the table a backdrop takes the tap (closeOverlays); only a press elsewhere (e.g. the action buttons) closes here.
    if (target?.closest?.('.stage')) return;
    if (this.open()) this.open.set(false);
    if (this.panels.topBarShown() && !target?.closest?.('app-nav, .top-bar-btn')) this.panels.topBarShown.set(false);
  }

  @HostListener('document:pointerup', ['$event'])
  onPointerUp(event: PointerEvent) {
    const swipe = this.swipe;
    this.swipe = null;
    if (!swipe) return;
    const dx = event.clientX - swipe.x;
    const dy = event.clientY - swipe.y;
    if (swipe.kind === 'panel-grip' && dx < -DRAG) this.open.set(true);
    else if (swipe.kind === 'panel' && dx > DRAG) this.open.set(false);
    else if (swipe.kind === 'bar-grip' && dy > DRAG) this.panels.topBarShown.set(true);
    else if (swipe.kind === 'bar' && dy < -DRAG) this.panels.topBarShown.set(false);
  }

  /** A button of the pulled-down top bar was used (one that opens a menu keeps it): the bar goes back up. */
  @HostListener('document:click', ['$event'])
  onClick(event: MouseEvent) {
    if (!this.panels.topBarShown() || !this.panels.barHidden()) return;
    const target = event.target as HTMLElement;
    const used = target?.closest?.('app-nav a, app-nav button:not([aria-haspopup]), .mat-mdc-menu-panel:not(.layout-menu) .mat-mdc-menu-item');
    if (used) setTimeout(() => this.panels.topBarShown.set(false));
  }

  /** F: full screen on or off. Esc: stop arranging, or leave full screen (not while picking cards: Esc cancels that). */
  @HostListener('document:keydown', ['$event'])
  onKey(event: KeyboardEvent) {
    const target = event.target as HTMLElement;
    if (event.ctrlKey || event.metaKey || event.altKey) return;
    if (target?.closest?.('input, textarea, select, [contenteditable="true"], .cdk-overlay-container')) return;
    if (event.key === 'f' || event.key === 'F') {
      this.toggleFullScreen();
    } else if (event.key === 'Escape') {
      if (this.panels.arranging()) this.panels.arranging.set(false);
      else if (this.panels.current().fullScreen && !document.querySelector('.pick-bar, .pick-menu')) {
        this.panels.setFullScreen(false);
      }
    }
  }
}
