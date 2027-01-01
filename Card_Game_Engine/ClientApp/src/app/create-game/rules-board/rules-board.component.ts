import {afterNextRender, Component, DestroyRef, ElementRef, EventEmitter, HostBinding, inject, Input, Output, signal} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {GridComponent} from "../../_reusable-components/grid/grid.component";
import {GridItem} from "../namespace/classes/grid-item";
import {CssStyle} from "../../shared/models/classes/css-style";
import {CssStyleEnum} from "../../shared/models/enums/css-style.enum";
import {cellAreas} from "../../shared/functions/cell-areas";
import {BoardHighlightService} from "../../shared/services/board-highlight.service";
import {cellText, GameTable, rowKey, TableColumn, TableRow} from "../namespace/classes/game-table";
import {columnKey, tableLights} from "../../shared/functions/formula-cells";
import {FormulaWalkerComponent} from "../formula-walker/formula-walker.component";
import {FormulaFocusService} from "../../shared/services/formula-focus.service";

/**
 * The small board beside the rules and (v0.63) the lines of Move permissions: which cell a position is. It shows the board
 * with its numbers and names, and the cells of the value or line the creator points at light up.
 */
@Component({
  selector: 'app-rules-board',
  imports: [GridComponent, MatIcon, MatTooltip, FormulaWalkerComponent],
  templateUrl: './rules-board.component.html',
  styleUrl: './rules-board.component.scss'
})
export class RulesBoardComponent {
  private boardHighlight = inject(BoardHighlightService);
  private followed = inject(FormulaFocusService);

  @Input() cols = 0;
  @Input() rows = 0;
  @Input() deckCell = 0;
  @Input() grid: Record<number, GridItem> = {};
  /** The cells' own colours (who sees each cell), as on the Board page. */
  @Input() itemStyles: Record<number, CssStyle[]> = {};
  @Input() labels: Record<number, string> | null = null;
  @Input() merges: Record<number, number> = {};
  @Input() unusedCells: number[] = [];
  /** The AI panel is open beside the rules: the board floats, left of the panel. */
  @HostBinding('class.beside-ai') @Input() besideAi = false;
  /** v0.63: what is pointed at on this page, as the board says it: "a position" of a rule, "a line". */
  @Input() pointAt = 'a position';
  /** v0.50: the game's tables, shown read-only under the board while rules are written. */
  @Input() tables: GameTable[] = [];
  @Output() closed = new EventEmitter<void>();
  /** "Edit on Tables": the Tables page opens. */
  @Output() openTables = new EventEmitter<void>();
  /** v0.53: "Whole map": the Game map page opens. */
  @Output() openMap = new EventEmitter<void>();

  constructor() {
    // v0.63: floating, the panel stays clear of the bars over and under the page (the app's, and Apply), as high as this screen makes them
    const host: HTMLElement = inject(ElementRef).nativeElement;
    const destroyed = inject(DestroyRef);
    afterNextRender(() => {
      const page = host.closest('main'), apply = page?.querySelector<HTMLElement>('.apply-bar');
      if (!page) return;
      const measure = new ResizeObserver(() => {
        host.style.setProperty('--over', `${Math.round(page.getBoundingClientRect().top)}px`);
        host.style.setProperty('--under', `${apply?.offsetHeight ?? 0}px`);
      });
      measure.observe(page);
      if (apply) measure.observe(apply);
      destroyed.onDestroy(() => measure.disconnect());
    });
  }

  /** Open (true) or folded into a small tab (false). Only matters while the board floats over the page. */
  readonly open = signal(false);
  /**
   * v0.53 (PO 2026-12-19): the side panel shows one thing at a time on every screen: the board, a table or the Map.
   * Nothing picked (null): it follows the formula box written in (followedView), else the board. A view picked
   * stays while you write, until "Follow the box again".
   */
  private readonly chosen = signal<View | null>(null);
  /** What is shown: the one picked, or the one the box gives (the board again once a picked table is gone). */
  view(): View {
    const view = this.chosen() ?? this.followedView();
    return typeof view === 'number' && view >= (this.tables?.length ?? 0) ? 'board' : view;
  }

  /**
   * v0.53 (PO 2026-12-20): what the box written in is about. A box of cells holding nothing or cell numbers (11, 12):
   * the Board, its cells lit. The caret just after a dot: the Map (what can come next). A formula reading a table's
   * column (row.Hand, lane.Facing, tables.Lanes...): that table, the column lit. Any other formula: the Map.
   */
  private followedView(): View {
    const field = this.followed.field();
    if (!field) return 'board';
    const text = field.input.value;
    if (field.takes === 'cells' && /^\s*(\d+(\s*,\s*\d+)*\s*,?\s*)?$/.test(text)) return 'board';
    const caret = field.input.selectionStart ?? text.length;
    if (text.slice(0, caret).trimEnd().endsWith('.')) return 'map';
    // (read from the box itself: what lights up may be another value, the one the mouse is on)
    const read = tableLights(text, this.tables, field.table, Object.fromEntries((field.locals ?? []).map(l => l.split(':') as [string, string]))).columns;
    const table = (this.tables ?? []).findIndex(t =>
      (t.columns ?? []).some(c => read.has(columnKey(t.name ?? '', c.name ?? ''))));
    return table >= 0 ? table : 'map';
  }

  /** A view was picked while a box is followed: the panel says so, with the way back to following. */
  pinned(): boolean {
    return this.chosen() !== null && !!this.followed.field();
  }

  viewName(): string {
    const view = this.view();
    return view === 'map' ? 'Map' : view === 'board' ? 'Board' : this.tables[view]?.name ?? 'Board';
  }

  follow() {
    this.chosen.set(null);
  }

  /** A formula went in from the Map: on a phone the sheet folds away, so the rule shows again. */
  putIn() {
    if (matchMedia('(max-width: 600px)').matches) this.open.set(false);
  }
  /** v0.50: the cells a table cell or column under the board is pointed at with (they light on the board). */
  private readonly hovered = signal<ReadonlySet<number>>(new Set());

  @HostBinding('class.folded') get folded(): boolean {
    return !this.open();
  }

  /** A value with cells is being pointed at: the other cells fade. */
  @HostBinding('class.pointing') get pointing(): boolean {
    return this.lit().size > 0;
  }

  /** The cells lit: those of the value pointed at in the rules, or of the table cell or column pointed at here. */
  private lit(): ReadonlySet<number> {
    const hovered = this.hovered();
    return hovered.size ? hovered : this.boardHighlight.cells();
  }

  private memo: { base: unknown, lit: unknown, styles: Record<number, CssStyle[]> } | null = null;

  /** The cells' colours with the cells pointed at lit up (a square inside a merged cell lights the merged cell). */
  get styles(): Record<number, CssStyle[]> {
    const lit = this.lit();
    const memo = this.memo;
    if (memo && memo.base === this.itemStyles && memo.lit === lit) return memo.styles;
    const styles = {...this.itemStyles};
    if (lit.size) {
      const covered = cellAreas(this.grid, this.cols, this.rows).covered;
      for (const cell of lit) {
        const id = covered.get(cell) ?? cell;
        // Its own colour stays (who sees it); a ring in the theme's focus colour, while the other cells fade.
        styles[id] = [
          ...(this.itemStyles[id] ?? []),
          new CssStyle(CssStyleEnum.Opacity, '1'),
          new CssStyle(CssStyleEnum.BoxShadow, 'inset 0 0 0 3px var(--focus-ring), 0 0 12px var(--focus-ring)'),
        ];
      }
    }
    this.memo = {base: this.itemStyles, lit, styles};
    return styles;
  }

  /** What a table cell shows: its own value, or null when the column's formula gives it (shown as "formula"). */
  cellValue(row: TableRow, column: TableColumn): string | null {
    const own = (row as any)[rowKey(row, column.name)];
    if ((own === undefined || own === null || own === '') && column.formula) return null;
    return cellText(own);
  }

  /** The column is read by the value pointed at in the rules (row.Hand, tables.Seats.Hand). */
  isLit(table: GameTable, column: TableColumn): boolean {
    return this.boardHighlight.columns().has(columnKey(table.name, column.name));
  }

  /** The table is the one the part being written runs "for each row of": row. means its rows. */
  isPartTable(table: GameTable): boolean {
    const part = this.boardHighlight.partTable();
    return !!part && part.trim().toLowerCase() === (table.name ?? '').trim().toLowerCase();
  }

  /** A Cell or Cells column holds board cells: pointing at one of its values (or its name) lights them. */
  private cellsOf(table: GameTable, column: TableColumn, rows: TableRow[]): Set<number> {
    const cells = new Set<number>();
    if (column.type !== 'cell' && column.type !== 'cells') return cells;
    for (const row of rows) for (const n of (cellText((row as any)[rowKey(row, column.name)]).match(/\d+/g) ?? [])) cells.add(Number(n));
    return cells;
  }

  pointCell(table: GameTable, column: TableColumn, row: TableRow | null) {
    this.hovered.set(this.cellsOf(table, column, row ? [row] : table.rows));
  }

  unpoint() {
    if (this.hovered().size) this.hovered.set(new Set());
  }

  /** A chip: the board, a table by its place, or the Map. */
  show(view: View) {
    this.chosen.set(view);
  }
}

type View = 'board' | 'map' | number;
