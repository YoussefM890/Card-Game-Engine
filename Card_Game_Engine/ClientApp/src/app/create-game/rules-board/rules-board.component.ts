import {Component, EventEmitter, HostBinding, inject, Input, Output, signal} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {GridComponent} from "../../_reusable-components/grid/grid.component";
import {GridItem} from "../namespace/classes/grid-item";
import {CssStyle} from "../../shared/models/classes/css-style";
import {CssStyleEnum} from "../../shared/models/enums/css-style.enum";
import {cellAreas} from "../../shared/functions/cell-areas";
import {BoardHighlightService} from "../../shared/services/board-highlight.service";
import {cellText, GameTable, rowKey, TableColumn, TableRow} from "../namespace/classes/game-table";
import {columnKey} from "../../shared/functions/formula-cells";

/**
 * The small board beside the rules: which cell a position is. It shows the board with its numbers and names, and
 * the cells of the value the creator points at light up.
 */
@Component({
  selector: 'app-rules-board',
  imports: [GridComponent, MatIcon, MatTooltip],
  templateUrl: './rules-board.component.html',
  styleUrl: './rules-board.component.scss'
})
export class RulesBoardComponent {
  private boardHighlight = inject(BoardHighlightService);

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
  /** v0.50: the game's tables, shown read-only under the board while rules are written. */
  @Input() tables: GameTable[] = [];
  @Output() closed = new EventEmitter<void>();
  /** "Edit on Tables": the Tables page opens. */
  @Output() openTables = new EventEmitter<void>();

  /** Open (true) or folded into a small tab (false). Only matters while the board floats over the page. */
  readonly open = signal(false);
  /** v0.50: while the panel floats (a phone, a small window), it shows one thing at a time: the board or a table. */
  private readonly chosen = signal<'board' | number>('board');
  /** The board, or a table by its place (the board again once that table is gone). */
  view(): 'board' | number {
    const view = this.chosen();
    return typeof view === 'number' && view >= (this.tables?.length ?? 0) ? 'board' : view;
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

  /** The chip of what the floating panel shows (the board, or a table by its place). */
  show(view: 'board' | number) {
    this.chosen.set(view);
  }
}
