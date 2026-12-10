import {
  Component, computed, contentChildren, Directive, ElementRef, HostListener, inject, input, OnDestroy, signal,
  TemplateRef, viewChild
} from '@angular/core';
import {NgTemplateOutlet} from '@angular/common';
import {MatIcon} from '@angular/material/icon';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {MatTooltip} from '@angular/material/tooltip';
import {TablePanelComponent} from './table-panel.component';
import {PANEL_MODES, PANEL_ORDER, PanelId, TablePanelsService, WidgetId, WIDGETS} from '../../shared/services/table-panels.service';
import {TableWidgetComponent} from './table-widget.component';

/** One panel's content, written where the play screen has its data: `<ng-template tablePanel="log" title="...">`. */
@Directive({selector: 'ng-template[tablePanel]'})
export class TablePanelDirective {
  readonly id = input.required<PanelId>({alias: 'tablePanel'});
  readonly title = input.required<string>();
  readonly template = inject(TemplateRef);
}

/** The smallest a copy can be made (px), and how near an edge must be to snap to it. */
const MIN_W = 130;
const MIN_H = 48;
const SNAP = 10;
/** How long the slide-in panel waits after the mouse leaves it before closing. */
const SLIDE_CLOSE_MS = 150;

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
 * v0.40: lays out the table (projected), the side panel where its mode says (docked beside the table, a bar on top,
 * or sliding in from the right edge) and, apart from it, the copies of Players and Variables
 * the player put on the table (moved, sized, snapped). Also the corner controls: the menu, full screen and, in full
 * screen, the top bar.
 */
@Component({
  selector: 'app-table-panels',
  imports: [NgTemplateOutlet, MatIcon, MatMenu, MatMenuItem, MatMenuTrigger, MatTooltip, TablePanelComponent, TableWidgetComponent],
  templateUrl: './table-panels.component.html',
  styleUrl: './table-panels.component.scss',
})
export class TablePanelsComponent implements OnDestroy {
  readonly panels = inject(TablePanelsService);
  readonly modes = PANEL_MODES;

  private readonly stage = viewChild.required<ElementRef<HTMLElement>>('stage');
  private readonly written = contentChildren(TablePanelDirective);

  /** The side panel: every panel the play screen has now, in their usual order. */
  readonly flow = computed(() => [...this.written()]
    .sort((a, b) => PANEL_ORDER.indexOf(a.id()) - PANEL_ORDER.indexOf(b.id())));

  /** Players and Variables (when the game has variables): what can be put on the table. */
  readonly offered = computed(() => WIDGETS
    .map(w => ({...w, template: this.written().find(d => d.id() === w.id)?.template}))
    .filter(w => !!w.template));

  /** The copies on the table now. */
  readonly widgets = computed(() => {
    this.panels.current();
    return this.offered().filter(w => this.panels.widget(w.id).shown);
  });

  readonly mode = computed(() => this.panels.current().mode);
  /** The side panel is hidden until opened (Slide in, or Only with the button). */
  readonly sliding = computed(() => this.mode() === 'slide' || this.mode() === 'button');
  /** The debugger needs a wider column. */
  readonly wide = computed(() => this.flow().some(p => p.id() === 'debug'));

  /** A copy being moved or sized: where and how big it is now (saved when it is let go). */
  readonly live = signal<{ id: WidgetId, at: { x: number, y: number }, size: { w: number, h: number } | null } | null>(null);

  /** Slide in: open, and how (the pointer reached the edge, or the button was pressed). */
  readonly slideOpen = signal<'hover' | 'tap' | null>(null);
  private slideTimer: any = null;
  private stopDrag: (() => void) | null = null;

  ngOnDestroy(): void {
    clearTimeout(this.slideTimer);
    this.stopDrag?.();
    this.panels.arranging.set(false);
  }

  /** Where a copy is: shares of the room around it, so it keeps its corner when the table changes size. */
  place(id: WidgetId): { x: number, y: number } {
    const live = this.live();
    return live?.id === id ? live.at : this.panels.widgetAt(id);
  }

  sizeOf(id: WidgetId): { w: number, h: number } | null {
    const live = this.live();
    return live?.id === id ? live.size : this.panels.widget(id).size ?? null;
  }

  setMode(mode: typeof PANEL_MODES[number]['id']) {
    this.slideOpen.set(null);
    this.panels.setMode(mode);
  }

  toggleArrange() {
    this.panels.arranging.set(!this.panels.arranging());
  }

  /** A copy on or off the table (the menu stays open: the click doesn't reach it). */
  toggleWidget(event: Event, id: WidgetId) {
    event.stopPropagation();
    this.panels.setWidget(id, {shown: !this.panels.widget(id).shown});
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

  // ---------- slide in ----------
  /** The mouse reached the right edge. */
  openSlide(event: PointerEvent) {
    if (event.pointerType !== 'mouse') return;
    clearTimeout(this.slideTimer);
    if (!this.slideOpen()) this.slideOpen.set('hover');
  }

  toggleSlide() {
    this.slideOpen.set(this.slideOpen() ? null : 'tap');
  }

  /**
   * The mouse left the edge or the panel: it closes soon after, however it was opened (the short wait lets the mouse
   * cross from the edge into the panel). A finger's tap-opened panel closes on a tap outside instead, and so does
   * Only with the button's (or the button again).
   */
  leaveSlide(event: PointerEvent) {
    if (this.mode() !== 'slide' || event.pointerType !== 'mouse' || !this.slideOpen() || this.panels.arranging()) return;
    clearTimeout(this.slideTimer);
    this.slideTimer = setTimeout(() => this.slideOpen.set(null), SLIDE_CLOSE_MS);
  }

  keepSlide() {
    clearTimeout(this.slideTimer);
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
  @HostListener('window:resize')
  onResize() {
    this.panels.refreshShape();
  }

  /** A press outside the slid-in panels closes them; outside the top bar (full screen) hides it. */
  @HostListener('document:pointerdown', ['$event'])
  onPointerDown(event: PointerEvent) {
    const target = event.target as HTMLElement;
    if (target?.closest?.('.cdk-overlay-container')) return; // a menu or dialog of the panels or the top bar
    if (this.slideOpen() === 'tap' && !target?.closest?.('.slide-col, .slide-btn')) this.slideOpen.set(null);
    if (this.panels.topBarShown() && !target?.closest?.('app-nav, .top-bar-btn')) this.panels.topBarShown.set(false);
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
