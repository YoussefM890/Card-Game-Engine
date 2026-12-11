import {Component, EventEmitter, HostBinding, inject, Input, Output, signal} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {GridComponent} from "../../_reusable-components/grid/grid.component";
import {GridItem} from "../namespace/classes/grid-item";
import {CssStyle} from "../../shared/models/classes/css-style";
import {CssStyleEnum} from "../../shared/models/enums/css-style.enum";
import {cellAreas} from "../../shared/functions/cell-areas";
import {BoardHighlightService} from "../../shared/services/board-highlight.service";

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
  @Output() closed = new EventEmitter<void>();

  /** Open (true) or folded into a small tab (false). Only matters while the board floats over the page. */
  readonly open = signal(false);

  @HostBinding('class.folded') get folded(): boolean {
    return !this.open();
  }

  /** A value with cells is being pointed at: the other cells fade. */
  @HostBinding('class.pointing') get pointing(): boolean {
    return this.boardHighlight.cells().size > 0;
  }

  private memo: { base: unknown, lit: unknown, styles: Record<number, CssStyle[]> } | null = null;

  /** The cells' colours with the cells pointed at lit up (a square inside a merged cell lights the merged cell). */
  get styles(): Record<number, CssStyle[]> {
    const lit = this.boardHighlight.cells();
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
}
