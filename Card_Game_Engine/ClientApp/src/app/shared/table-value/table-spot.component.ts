import {Component, DestroyRef, ElementRef, afterNextRender, computed, effect, inject, input, signal} from '@angular/core';
import {betweenCells} from './between-cells';

/** The smallest a thing on the table is worth drawing in, and the room in the middle of a table (px). */
const LEAST = 30, MIDDLE = {w: 0.34, h: 0.3, most: 150};
/** How much of the board all that stands there may take, and the space between two (px). */
const ALL = 0.94, GAP = 10;
/** The space under what stands at a cell's foot (a part of the cell's height). */
const FOOT = 0.07;

const near = (a: number, b: number) => Math.abs(a - b) <= 0.5;

/**
 * v0.60: a spot on the table for something that is no card: the middle of the board, or on one of its cells. It lies over
 * the board, measures the room there is and gives it to what is inside; it never takes a click, and what is bigger than its
 * cell moves in from the board's edge. What stands there is not its business (a clock today). Its parent is the board's wrap (positioned), as the seat plates' is.
 */
@Component({
  selector: 'app-table-spot',
  template: `<ng-content></ng-content>`,
  host: {'[style.left.px]': 'at()?.x', '[style.top.px]': 'at()?.y', '[style.visibility]': "at() ? null : 'hidden'"},
  styles: `
    :host {
      position: absolute;
      z-index: 4;
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 10px;
      transform: translate(-50%, -50%);
      pointer-events: none;
      filter: drop-shadow(0 4px 10px rgba(0, 0, 0, 0.45));
    }
  `,
})
export class TableSpotComponent {
  /** The cell it stands on; null: the middle of the board. */
  readonly cell = input<number | null>(null);
  /** Where in the cell: its middle, or at its foot (a key, which leaves the card readable). */
  readonly stands = input<'middle' | 'foot'>('middle');
  /** Changes when the board's size may have changed. */
  readonly layoutKey = input<unknown>(null);

  /** How many stand there, side by side. */
  readonly things = input(1);

  /** How much room there is for each at its usual size (px). */
  readonly room = signal({w: 100, h: 100});
  private readonly board = signal({w: 300, h: 300});
  /** What each may take at most: together they stay on the board. */
  readonly limit = computed(() => ({w: (this.board().w * ALL + GAP) / this.things() - GAP, h: this.board().h * ALL}), {equal: (a, b) => near(a.w, b.w) && near(a.h, b.h)});
  readonly at = signal<{ x: number, y: number } | null>(null);

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  constructor() {
    const destroyed = inject(DestroyRef);
    effect(() => {
      this.cell();
      this.layoutKey();
      requestAnimationFrame(() => this.measure());
    });
    afterNextRender(() => {
      const wrap = this.host.nativeElement.parentElement;
      if (!wrap || typeof ResizeObserver === 'undefined') return;
      const watch = new ResizeObserver(() => this.measure());
      watch.observe(wrap);
      watch.observe(this.host.nativeElement); // (it grew or shrank: is it still on the board?)
      const board = wrap.querySelector('.grid-container');
      if (board) watch.observe(board);
      destroyed.onDestroy(() => watch.disconnect());
    });
  }

  private measure() {
    const wrap = this.host.nativeElement.parentElement;
    const cell = this.cell();
    const all = wrap?.querySelector('.grid-container');
    const under = cell === null ? all : wrap?.querySelector(`.grid-item[data-cell-id="${cell}"]`);
    if (!wrap || !all || !under) return this.at.set(null);
    const from = wrap.getBoundingClientRect(), box = under.getBoundingClientRect(), board = all.getBoundingClientRect();
    if (!box.width) return this.at.set(null);
    const {offsetWidth, offsetHeight} = this.host.nativeElement;
    // (in the middle of its cell, but never over the board's edge)
    const inside = (middle: number, start: number, room: number, size: number) =>
      size >= room ? start + room / 2 : Math.min(Math.max(middle, start + size / 2), start + room - size / 2);
    const x = inside(box.left + box.width / 2, board.left, board.width, offsetWidth), middle = box.top + box.height / 2;
    const beside = cell !== null ? [] : [...all.querySelectorAll('.grid-item[data-cell-id]')].map(it => it.getBoundingClientRect())
      .filter(it => it.width && it.height && it.right > x - offsetWidth / 2 && it.left < x + offsetWidth / 2);
    const at = {
      x: x - from.left,
      y: inside(this.stands() === 'foot' ? box.bottom - offsetHeight / 2 - box.height * FOOT : betweenCells(middle, offsetHeight, beside), board.top, board.height, offsetHeight) - from.top,
    };
    const room = cell === null ? {w: Math.min(box.width * MIDDLE.w, MIDDLE.most), h: Math.min(box.height * MIDDLE.h, MIDDLE.most)} : {w: box.width * 0.9, h: box.height * 0.9};
    const was = this.at(), had = this.room(), whole = this.board();
    if (!was || !near(was.x, at.x) || !near(was.y, at.y)) this.at.set(at);
    if (!near(whole.w, board.width) || !near(whole.h, board.height)) this.board.set({w: board.width, h: board.height});
    if (!near(had.w, room.w) || !near(had.h, room.h)) this.room.set({w: Math.max(LEAST, room.w), h: Math.max(LEAST, room.h)});
  }
}
