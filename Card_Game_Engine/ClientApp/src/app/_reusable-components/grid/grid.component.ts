import {ChangeDetectionStrategy, ChangeDetectorRef, Component, Input, OnInit, computed, input, output, inject, viewChildren} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {map} from "rxjs";
import {CellNames, ThemeService} from "../../shared/services/theme.service";
import {TableName, plateNames, tableNames} from "./cell-names";
import {cellAreas} from "../../shared/functions/cell-areas";
import {CardComponent} from "../card/card.component";
import {looksEmpty} from "../card/card-visuals";
import {CellCardsComponent} from "../cell-cards/cell-cards.component";
import {Facing} from "../cell-cards/cell-layouts";
import {BoardTracks, cardOutline, closeCells, liesAcross, offMiddle, standsClose} from "../../shared/functions/board-size";
import {MatGridListModule} from "@angular/material/grid-list";
import {NgStyle} from "@angular/common";



import {GridDisplayMode} from './namespace/enums/gird-display-mode';
import {GridItem} from "../../play-game/namespace/classes/grid-item";
import {CssStyle} from "../../shared/models/classes/css-style";
import {edgeOf} from "../../shared/card-moves/pile";

const NONE_CLOSE = new Map<number, string>();

@Component({
  selector: 'app-grid',
  imports: [
    CardComponent,
    CellCardsComponent,
    MatGridListModule,
    NgStyle,
  ],
  templateUrl: './grid.component.html',
  styleUrls: ['./grid.component.scss', './grid-table.component.scss'],
  // v0.61: looked through only when it is given something new (never change a thing it was given in place): a game that goes on
  // by itself had a big board looked through eight times a step
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class GridComponent implements OnInit {
  private cdr = inject(ChangeDetectorRef);

  GridDisplayMode = GridDisplayMode;
  readonly edgeOf = edgeOf;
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
  /** v0.63: a board to choose cells on: these are chosen. */
  readonly chosenCells = input<ReadonlySet<number> | null>(null);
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
  /** The cell the picked-up card comes from: it is never drawn as a place to put the card (v0.42). */
  readonly sourceCell = input<number | null>(null);
  /** Play grids: cells you may pick a card up from right now (they glow softly). */
  readonly movableCells = input<Set<number> | null>(null);
  /** Play grids: drawn on the table (felt) instead of as plain boxes. */
  readonly onTable = input(false);
  /** v0.42: the table draws a plate for each player beside their hand, in place of the hand's name. */
  readonly plates = input(false);
  /** Play grids: per cell where any card may be taken, the cards the viewer may pick now. */
  readonly pickableCards = input<Map<number, Set<number>> | null>(null);
  /** The same for cards the viewer can't see: their places in the cell. */
  readonly pickablePositions = input<Map<number, Set<number>> | null>(null);
  /** Play grids: the single card picked up from a cell where any card may be taken. */
  readonly pickedCard = input<{ cell: number, cardId: number, index?: number } | null>(null);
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
  /**
   * Play grids (v0.39): each row's and column's size in px (board-size.ts), with a gap under each row of its own
   * (a row that may show cell names under it gets a bigger one). Null: every square the same, as before.
   */
  readonly tracks = input<BoardTracks | null>(null);

  /** The grid's columns and rows. With tracks, both alternate with their gaps (row r is grid line 2r - 1, and so is column r). */
  readonly template = computed(() => {
    const t = this.tracks();
    if (!t) return {'grid-template-columns': `repeat(${this.cols()}, 1fr)`, 'grid-template-rows': `repeat(${this.rows()}, 1fr)`};
    const px = (n: number) => `${n.toFixed(2)}px`;
    const lines = (sizes: number[], gaps: number[]) => sizes.flatMap((size, i) => i < gaps.length ? [px(size), px(gaps[i])] : [px(size)]).join(' ');
    return {
      'grid-template-columns': lines(t.columns, t.colGaps),
      'grid-template-rows': lines(t.rows, t.rowGaps),
      '--unit-w': px(t.unitWidth),
      '--unit-h': px(t.unitHeight),
      ...(t.cardHeight ? {'--card-h': px(t.pileHeight || t.cardHeight)} : {}),
    };
  });
  private readonly spread = viewChildren(CellCardsComponent);
  /** v0.56: the cards that may be dragged to another cell, by cell and place (0 = the top). */
  readonly dragCards = input<Map<number, Set<number>> | null>(null);

  /** The place a card held at this point of the screen would take in a spread-out cell (`ownCard`: one of its own); its cards make room there. */
  makeRoom(cell: number, x: number, y: number, ownCard: number | null): number {
    const cards = this.spread().find(one => one.cell() === cell);
    if (!cards) return 0;
    const place = cards.placeAt(x, y, !!ownCard);
    if (ownCard) cards.orderAs(ownCard, place, false);
    else cards.gap.set(place);
    return place;
  }

  closeUp() {
    this.spread().forEach(cards => cards.closeUp());
  }

  /** A card of this cell was dropped at another place in it: it lies there while the server answers. */
  orderAs(cell: number, cardId: number, place: number) {
    this.spread().find(one => one.cell() === cell)?.orderAs(cardId, place, true);
  }

  /** The board has just taken another size: its spread-out cells lay their cards out for it now, not a frame later. */
  measureCells() {
    this.spread().forEach(cell => cell.measure());
  }

  readonly cellClick = output<any>();
  /**
   * A card clicked inside a spread-out cell (fan, row...): the board decides whether it's a pick or a drop. A
   * face-down card has cardId 0 and is named by its place in the cell (index, 0 = the top card).
   */
  readonly cardClick = output<{ cell: GridItem, cardId: number, index: number }>();
  /** v0.39: a card dragged to another place in a cell that lets players reorder (toIndex: 0 = the top). */
  readonly cardMove = output<{ cell: GridItem, cardId: number, toIndex: number }>();
  mode: GridDisplayMode = GridDisplayMode.DEFAULT;
  previousIndex: number = null;

  /** The player's own choice (Look & feel): cell names always, only in empty cells, or not at all. */
  private cellNames = toSignal(
    inject(ThemeService).appearance$.pipe(map(look => look.cellNames)), {initialValue: 'always' as CellNames});
  private lastNames: TableName[] = [];

  /**
   * The table's cell names as they are to be drawn now. The same list is handed back while nothing changed, so the names
   * aren't drawn anew.
   */
  names(): TableName[] {
    const choice = this.cellNames();
    const t = this.tracks();
    const room = {slot: (cell: GridItem) => t && cardOutline(t, cell), insideOnly: choice === 'empty',
      noneUnder: t && standsClose(t.gaps.height) ? (row: number) => !t.openUnder?.[row - 1] : undefined};
    const all = choice === 'off' ? [] : tableNames(this.grid(), this.rows(), this.cols(), false, room);
    // With plates, the hands' names are the plates' (the pass and card slots keep theirs)
    const plated = this.plates() ? new Set(plateNames(this.grid(), this.rows(), this.cols()).map(n => n.key)) : null;
    const named = plated ? all.filter(name => !plated.has(name.key)) : all;
    const quiet = new Set((this.grid() ?? []).filter(cell => this.isQuiet(cell) || this.isAway(cell)).map(cell => cell.id));
    const told = quiet.size ? named.filter(name => !name.cellIds?.every(id => quiet.has(id))) : named;
    const next = choice === 'empty' ? told.filter(name => name.place === 'inside') : told;
    if (JSON.stringify(next) !== JSON.stringify(this.lastNames)) this.lastNames = next;
    return this.lastNames;
  }

  /**
   * v0.61: the cells that stand close to others, and on which sides; at the usual gaps there are none.
   */
  closeOnes(): Map<number, string> {
    const t = this.tracks();
    if (!t || !(standsClose(t.gaps.width) || standsClose(t.gaps.height))) return NONE_CLOSE;
    return new Map([...closeCells(t, this.grid() ?? [], this.rows(), this.cols())].map(([id, sides]) =>
      [id, ['close', ...[...sides.close].map(side => 'by-' + side), ...[...sides.touches].map(side => 'at-' + side)].join(' ')]));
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
   * Builder preview: the shape of a merged cell. The single squares give the rows their height; on a board without any (v0.61)
   * the merged cells do, or it would be a flat strip.
   */
  indexShape(value: number): string | null {
    const {areas, covered} = this.builderAreas(), area = areas.get(value);
    return area && areas.size + covered.size === this.cols() * this.rows() ? `${3 * area.cols} / ${4 * area.rows}` : null;
  }

  /**
   * Which way a cell's cards face: towards the middle of the table as seen on this screen (the grid is already
   * turned for the viewer), so the other players' hands are held towards the table like real hands.
   */
  facing(item: GridItem): Facing {
    if (!item.area) return 'up';
    const {row, col} = offMiddle(item.area, this.rows(), this.cols());
    if (Math.abs(row) >= Math.abs(col)) return row < 0 ? 'down' : 'up';
    return col < 0 ? 'right' : 'left';
  }

  areaRow(item: GridItem): string | null {
    return item.area ? this.gridLines(item.area.row, item.area.rows) : null;
  }

  /** The grid lines of the rows or columns `first` (1-based) to `first + span - 1`: with tracks, each has its gap track after it. */
  private gridLines(first: number, span: number): string {
    return this.tracks() ? `${2 * first - 1} / span ${2 * span - 1}` : `${first} / span ${span}`;
  }

  /** A cell name's rows or columns ("2 / span 1", cell-names.ts) as grid lines. */
  nameLines(area: string): string {
    const [start, span] = area.split('/ span').map(n => parseInt(n, 10));
    return this.gridLines(start, span);
  }

  /** Whether a cell's cards lie in a row across it or sideways, from the board (the same on every screen). */
  across(item: GridItem): boolean | null {
    if (!item.area) return null;
    return liesAcross(item.area, this.rows(), this.cols());
  }

  /** The table's one card size for a cell (your own hand has none: it fits its own space). */
  maxCard(item: GridItem): number | null {
    return item.mine ? null : this.tracks()?.cardHeight ?? null;
  }

  /** One middle square in px, the size a single card keeps (null: the cell's own squares). */
  unit(): { width: number, height: number } | null {
    const t = this.tracks();
    return t ? {width: t.unitWidth, height: t.unitHeight} : null;
  }

  areaCol(item: GridItem): string | null {
    return item.area ? this.gridLines(item.area.col, item.area.cols) : null;
  }

  range(n: number): number[] {
    return [...Array(n).keys()];
  }

  /** Play: a card is picked up and this cell is a place it may go (the cell it came from is not marked). */
  isTarget(item: GridItem): boolean {
    const blocked = this.blockedCells();
    return !!blocked && !blocked.has(item.id) && this.sourceCell() !== item.id && this.pickedCard()?.cell !== item.id;
  }

  /** The cell looks like an empty place: no card, or only face-down ones nobody sees in this game (v0.57), unless one can be clicked. */
  showsEmpty(item: GridItem): boolean {
    return !item.topCard || (looksEmpty(item) && !this.movableCells()?.has(item.id) && !this.topGlows(item));
  }

  /**
   * v0.55: an empty cell only the rules use draws nothing (its Outline when empty), unless a card may go there now. The same
   * while only cards nobody sees lie there: the outline would tell that they came.
   */
  isQuiet(item: GridItem): boolean {
    return !!item.quiet && this.showsEmpty(item) && looksEmpty(item) && !this.isTarget(item) && !this.pickCells()?.has(item.id);
  }

  /** v0.59: a cell that isn't in use now. Where this player may put a card or has to pick one it is there all the same. */
  isAway(item: GridItem): boolean {
    return !!item.hidden && !this.isTarget(item) && !this.pickCells()?.has(item.id) && !this.pickableCards()?.has(item.id) && !this.pickablePositions()?.has(item.id);
  }

  /**
   * The browser's own tooltip of a cell: its name, but not where the table draws the name already (it would lie over the
   * cards for nothing). A player who took the names off the table still finds one by pointing at its cell.
   */
  tooltip(item: GridItem): string | null {
    const choice = this.cellNames();
    const drawn = this.onTable() && (choice === 'always' || (choice === 'empty' && looksEmpty(item)));
    return drawn ? null : item.label || null;
  }

  getItemStyle(itemId: number): string {
    const itemStyles = this.itemStyles();
    if (itemStyles && itemStyles[itemId]) {
      return itemStyles[itemId].map(style => `${style.style}: ${style.value}`).join('; ');
    }
    return '';
  }
}
