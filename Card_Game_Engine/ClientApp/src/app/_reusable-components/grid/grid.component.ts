import {ChangeDetectorRef, Component, Input, OnInit, input, output, inject} from '@angular/core';
import {CardComponent} from "../card/card.component";
import {MatGridListModule} from "@angular/material/grid-list";
import {NgStyle} from "@angular/common";



import {GridDisplayMode} from './namespace/enums/gird-display-mode';
import {GridItem} from "../../play-game/namespace/classes/grid-item";
import {CssStyle} from "../../shared/models/classes/css-style";

@Component({
  selector: 'app-grid',
  imports: [
    CardComponent,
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
  /** Play grids: cells greyed out because the selected card can't go there. */
  readonly blockedCells = input<Set<number> | null>(null);
  /** Play grids: cells you may pick a card up from right now (they glow softly). */
  readonly movableCells = input<Set<number> | null>(null);
  /** Play grids: drawn on the table (felt) instead of as plain boxes. */
  readonly onTable = input(false);
  readonly cellClick = output<any>();
  mode: GridDisplayMode = GridDisplayMode.DEFAULT;
  previousIndex: number = null;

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
