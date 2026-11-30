import {ChangeDetectorRef, Component, EventEmitter, Input, OnInit, Output,} from '@angular/core';
import {CardComponent} from "../card/card.component";
import {MatGridListModule} from "@angular/material/grid-list";
import {NgClass, NgStyle} from "@angular/common";
import {CardLineComponent} from "../card-line/card-line.component";
import {CardDeckComponent} from "../card-deck/card-deck.component";
import {CdkDrag, CdkDropList,} from "@angular/cdk/drag-drop";
import {GridDisplayMode} from './namespace/enums/gird-display-mode';
import {GridItem} from "../../play-game/namespace/classes/grid-item";
import {CssStyle} from "../../shared/models/classes/css-style";

@Component({
  selector: 'app-grid',
  standalone: true,
  imports: [
    CardComponent,
    MatGridListModule,
    NgStyle,
    CardLineComponent,
    CardDeckComponent,
    CdkDropList,
    CdkDrag,
    NgClass,
  ],
  templateUrl: './grid.component.html',
  styleUrl: './grid.component.scss',
})
export class GridComponent implements OnInit {
  GridDisplayMode = GridDisplayMode;
  @Input() rows: number = 7;
  @Input() cols: number = 12;
  @Input() displayCellIndex: boolean = false;
  @Input() list: string[] = null;
  @Input() grid: GridItem[] = null;
  @Input() overlap: boolean = false;
  @Input() itemStyles: Record<number, CssStyle[]> = null;
  /** Cell labels by cell id (builder preview). Play grids take the label from each grid item. */
  @Input() labels: Record<number, string> | null = null;
  /** Builder preview: cells marked "not used" (drawn crossed out). */
  @Input() unusedCells: number[] | null = null;
  /** Builder preview: the cell the starting deck is placed in. */
  @Input() deckCell: number | null = null;
  /** Play grids: cells greyed out because the selected card can't go there. */
  @Input() blockedCells: Set<number> | null = null;
  /** Play grids: cells you may pick a card up from right now (they glow softly). */
  @Input() movableCells: Set<number> | null = null;
  /** Play grids: drawn on the table (felt) instead of as plain boxes. */
  @Input() onTable = false;
  @Output() cellClick: EventEmitter<any> = new EventEmitter<any>();
  mode: GridDisplayMode = GridDisplayMode.DEFAULT;
  previousIndex: number = null;

  constructor(private cdr: ChangeDetectorRef) {
  }

  ngOnInit(): void {
    this.initDisplayMode();
  }

  initDisplayMode() {
    if (this.grid !== null) {
      this.mode = GridDisplayMode.DECK;
      return;
    }
    if (this.list !== null) {
      this.mode = GridDisplayMode.TEXT;
      return;
    }
    this.list = Array(this.rows * this.cols).fill('');
    if (this.displayCellIndex) {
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
    if (this.itemStyles && this.itemStyles[itemId]) {
      return this.itemStyles[itemId].map(style => `${style.style}: ${style.value}`).join('; ');
    }
    return '';
  }
}
