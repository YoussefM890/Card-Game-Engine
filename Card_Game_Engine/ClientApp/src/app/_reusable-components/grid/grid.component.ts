import {ChangeDetectorRef, Component, Input, OnInit, computed, input, output, inject} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {map} from "rxjs";
import {CellNames, ThemeService} from "../../shared/services/theme.service";
import {TableName, tableNames} from "./cell-names";
import {cellAreas} from "../../shared/functions/cell-areas";
import {CardComponent} from "../card/card.component";
import {CellCardsComponent} from "../cell-cards/cell-cards.component";
import {Facing} from "../cell-cards/cell-layouts";
import {MatGridListModule} from "@angular/material/grid-list";
import {NgStyle} from "@angular/common";



import {GridDisplayMode} from './namespace/enums/gird-display-mode';
import {GridItem} from "../../play-game/namespace/classes/grid-item";
import {CssStyle} from "../../shared/models/classes/css-style";

@Component({
  selector: 'app-grid',
  imports: [
    CardComponent,
    CellCardsComponent,
    MatGridListModule,
    NgStyle,
  ],
  templateUrl: './grid.component.html',
  styleUrl: './grid.component.scss'
})
export class GridComponent implements OnInit {
  private cdr = inject(ChangeDetectorRef);

  GridDisplayMode = GridDisplayMode;
  readonly rows = input<number>(7);
  readonly cols = input<number>(12);
  readonly displayCellIndex = input<boolean>(false);
  @Input() list: string[] = null;
  readonly grid = input<GridItem[]>(null);
  readonly overlap = input<boolean>(false);
  readonly itemStyles = input<Record<number, CssStyle[]>>(null);
  /** Cell labels by cell id (builder preview). Play grids take the label from each grid item. */
  @Input() labels: Record<number, string> | null = null;
  /** Builder preview: cells marked "not used" (drawn crossed out). */
  readonly unusedCells = input<number[] | null>(null);
  /** Builder preview: the cell the starting deck is placed in. */
  readonly deckCell = input<number | null>(null);
  /** Builder preview: merged cells (cell id → the bottom-right corner it covers to). */
  readonly merges = input<Record<number, number> | null>(null);
  /** Builder preview: the first corner picked while merging (it glows). */
  readonly mergeStart = input<number | null>(null);
  /** Builder preview: a short note on cells with a layout or take setting ("Fan · any card"). */
  readonly cellBadges = input<Record<number, string> | null>(null);

  /** Builder preview: where merged cells are and which squares they cover. */
  readonly builderAreas = computed(() => {
    const merges = this.merges() ?? {};
    const grid: Record<number, { mergeTo: number }> = {};
    for (const key of Object.keys(merges)) grid[Number(key)] = {mergeTo: merges[Number(key)]};
    return cellAreas(grid, this.cols(), this.rows());
  });
  /** Play grids: cells greyed out because the selected card can't go there. */
  readonly blockedCells = input<Set<number> | null>(null);
  /** Play grids: cells you may pick a card up from right now (they glow softly). */
  readonly movableCells = input<Set<number> | null>(null);
  /** Play grids: drawn on the table (felt) instead of as plain boxes. */
  readonly onTable = input(false);
  /** Play grids: per cell where any card may be taken, the cards the viewer may pick now. */
  readonly pickableCards = input<Map<number, Set<number>> | null>(null);
  /** Play grids: the single card picked up from a cell where any card may be taken. */
  readonly pickedCard = input<{ cell: number, cardId: number } | null>(null);
  /**
   * Play grids, player actions (v0.38): per cell, the places of the cards that glow (0 = the top card, so a pile's
   * card is place 0). They look like cards that can be picked up.
   */
  readonly pickGlow = input<Map<number, Set<number>> | null>(null);
  /** Play grids, player actions: cells that can be picked as a cell (they glow like the cards). */
  readonly pickCells = input<Set<number> | null>(null);
  /**
   * Play grids, player actions: what is picked so far, per cell: place in the cell (-1 = the cell itself) to its
   * order (1, 2, 3...), shown on a badge.
   */
  readonly chosen = input<Map<number, Map<number, number>> | null>(null);
  readonly cellClick = output<any>();
  /**
   * A card clicked inside a spread-out cell (fan, row...): the board decides whether it's a pick or a drop. A
   * face-down card has cardId 0 and is named by its place in the cell (index, 0 = the top card).
   */
  readonly cardClick = output<{ cell: GridItem, cardId: number, index: number }>();
  mode: GridDisplayMode = GridDisplayMode.DEFAULT;
  previousIndex: number = null;

  /** The player's own choice (Look & feel): cell names always, only in empty cells, or not at all. */
  private cellNames = toSignal(
    inject(ThemeService).appearance$.pipe(map(look => look.cellNames)), {initialValue: 'always' as CellNames});
  private lastNames: TableName[] = [];

  /**
   * The table's cell names as they are to be drawn now. The board changes its cells in place, so this is worked
   * out on every look; the same list is handed back while nothing changed, so the names aren't drawn anew.
   */
  names(): TableName[] {
    const choice = this.cellNames();
    const all = choice === 'off' ? [] : tableNames(this.grid(), this.rows(), this.cols());
    const next = choice === 'empty' ? all.filter(name => name.place === 'inside') : all;
    if (JSON.stringify(next) !== JSON.stringify(this.lastNames)) this.lastNames = next;
    return this.lastNames;
  }

  ngOnInit(): void {
    this.initDisplayMode();
  }

  initDisplayMode() {
    if (this.grid() !== null) {
      this.mode = GridDisplayMode.DECK;
      return;
    }
    if (this.list !== null) {
      this.mode = GridDisplayMode.TEXT;
      return;
    }
    this.list = Array(this.rows() * this.cols()).fill('');
    if (this.displayCellIndex()) {
      this.mode = GridDisplayMode.INDEX;
    }
  }

  onCellClick(item: any) {
    this.cellClick.emit(item); // Emit the selected card data
  }

  onCardClick(item: GridItem, cardId: number, index: number, event: MouseEvent) {
    event.stopPropagation();
    this.cardClick.emit({cell: item, cardId, index});
  }

  /** A pile's card glows (it can start an action or be picked for one). */
  topGlows(item: GridItem): boolean {
    return !!item.topCard && !item.cards && !!this.pickGlow()?.get(item.id)?.has(0);
  }

  /** The order badge of a pile's picked card or of a picked cell (null: neither is picked). */
  chosenOrder(item: GridItem): { order: number, cell: boolean } | null {
    const marks = this.chosen()?.get(item.id);
    if (!marks) return null;
    const cell = marks.get(-1);
    if (cell !== undefined) return {order: cell, cell: true};
    const top = !item.cards && item.topCard ? marks.get(0) : undefined;
    return top !== undefined ? {order: top, cell: false} : null;
  }

  isMerged(item: GridItem): boolean {
    return !!item.area && (item.area.rows > 1 || item.area.cols > 1);
  }

  /** Each cell is placed where the board puts it (a merged one spans its rectangle). */
  /** Builder preview: a square's place (a merged cell spans its rectangle). */
  indexRow(value: number): string {
    const area = this.builderAreas().areas.get(value);
    return area ? `${area.row + 1} / span ${area.rows}` : `${Math.floor(value / this.cols()) + 1}`;
  }

  indexCol(value: number): string {
    const area = this.builderAreas().areas.get(value);
    return area ? `${area.col + 1} / span ${area.cols}` : `${(value % this.cols()) + 1}`;
  }

  /**
   * Which way a cell's cards face: towards the middle of the table as seen on this screen (the grid is already
   * turned for the viewer), so the other players' hands are held towards the table like real hands.
   */
  facing(item: GridItem): Facing {
    if (!item.area) return 'up';
    const dRow = (item.area.row - 1 + item.area.rows / 2 - this.rows() / 2) / this.rows();
    const dCol = (item.area.col - 1 + item.area.cols / 2 - this.cols() / 2) / this.cols();
    if (Math.abs(dRow) >= Math.abs(dCol)) return dRow < 0 ? 'down' : 'up';
    return dCol < 0 ? 'right' : 'left';
  }

  areaRow(item: GridItem): string | null {
    return item.area ? `${item.area.row} / span ${item.area.rows}` : null;
  }

  areaCol(item: GridItem): string | null {
    return item.area ? `${item.area.col} / span ${item.area.cols}` : null;
  }

  range(n: number): number[] {
    return [...Array(n).keys()];
  }

  getItemStyle(itemId: number): string {
    const itemStyles = this.itemStyles();
    if (itemStyles && itemStyles[itemId]) {
      return itemStyles[itemId].map(style => `${style.style}: ${style.value}`).join('; ');
    }
    return '';
  }
}
