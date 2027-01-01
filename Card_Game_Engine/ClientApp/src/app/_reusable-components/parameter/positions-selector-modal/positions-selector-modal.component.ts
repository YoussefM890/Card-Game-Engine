import {Component, OnDestroy, OnInit, inject} from '@angular/core';
import {GridComponent} from "../../grid/grid.component";
import {generateGridDimensionsFromHeight} from "../../grid/namespace/functions";
import {NgStyle} from "@angular/common";
import {ColorEnum} from "../../../shared/models/enums/color.enum";
import {CssStyle} from "../../../shared/models/classes/css-style";
import {CssStyleEnum} from "../../../shared/models/enums/css-style.enum";
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {setToCsv} from "../../../shared/functions/global";
import {SignalRService} from "../../../shared/services/signalr.service";

@Component({
  selector: 'app-positions-selector-modal',
  imports: [
    GridComponent,
    NgStyle,
  ],
  templateUrl: './positions-selector-modal.component.html',
  styleUrl: './positions-selector-modal.component.scss'
})
export class PositionsSelectorModalComponent implements OnInit, OnDestroy {
  /** `single`: one cell, and the board closes with it; else it stays until Done (or a click beside it). */
  data = inject(MAT_DIALOG_DATA);
  dialogRef = inject<MatDialogRef<PositionsSelectorModalComponent>>(MatDialogRef);
  private service = inject(SignalRService);

  width: number;
  height: number
  gridStyles: object = {}
  selectedCells: Set<number> = new Set()
  /** The same for the cells themselves: pressed in or not. */
  chosen: ReadonlySet<number> = new Set()
  itemStyles: Record<number, CssStyle[]> = {}
  /** The board as the Board page shows it: labels, merged cells, squares not used, where the deck starts. */
  labels: Record<number, string> = {}
  merges: Record<number, number> = {}
  unusedCells: number[] = []
  deckCell = 0

  constructor() {
    const game = this.service.createGameForm.value;
    this.width = game.width;
    this.height = game.height;
    this.deckCell = game.startingPosition ?? 0;
    const grid = (game.grid ?? {}) as Record<number, { label?: string, unused?: boolean, mergeTo?: number | null }>;
    for (const key of Object.keys(grid)) {
      const id = Number(key), cell = grid[key];
      if (cell?.label) this.labels[id] = cell.label;
      if (cell?.unused) this.unusedCells.push(id);
      if (cell?.mergeTo != null) this.merges[id] = cell.mergeTo;
    }
  }

  ngOnInit() {
    this.gridStyles = generateGridDimensionsFromHeight(this.width, this.height, this.data.single ? 0.8 : 0.72) // (room for Done)
    this.selectedCells = this.data.positions
    this.selectedCells.forEach(index => this.addStyle(index))
  }

  ngOnDestroy() {
    this.dialogRef.close(setToCsv(this.selectedCells))
  }

  onCellClicked(index: number) {
    if (this.unusedCells.includes(index)) return; // cards can never go to a square the game doesn't use
    if (this.selectedCells.has(index) && !this.data.pickOnly) {
      this.selectedCells.delete(index)
      this.removeStyle(index)
    } else if (this.data.single) {
      // One cell only (a table's cell column; v0.53: a step's one-cell box, where the cell already picked picks again
      // instead of clearing: pickOnly): the cell tapped replaces the one before, and the board closes
      this.selectedCells.forEach(cell => this.removeStyle(cell))
      this.selectedCells.clear()
      this.selectedCells.add(index)
      this.addStyle(index)
      this.dialogRef.close(setToCsv(this.selectedCells))
    } else {
      this.selectedCells.add(index)
      this.addStyle(index)
    }
  }

  protected done() {
    this.dialogRef.close(setToCsv(this.selectedCells));
  }

  addStyle(index: number) {
    this.chosen = new Set([...this.chosen, index])
    this.itemStyles = {
      ...this.itemStyles, [index]: [
        new CssStyle(CssStyleEnum.BackgroundColor, ColorEnum.Blue),
        new CssStyle(CssStyleEnum.BoxShadow, `0 0 10px ${ColorEnum.DarkBlue}`)
      ]
    }
  }

  removeStyle(index: number) {
    this.chosen = new Set([...this.chosen].filter(cell => cell !== index))
    const {[index]: _, ...rest} = this.itemStyles
    this.itemStyles = rest
  }
}
