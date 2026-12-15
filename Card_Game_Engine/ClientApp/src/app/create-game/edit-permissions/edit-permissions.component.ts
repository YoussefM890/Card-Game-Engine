import {EachRowComponent} from '../../_reusable-components/each-row/each-row.component';
import {Component, inject} from '@angular/core';
import {FormsModule} from "@angular/forms";
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {MatFormField, MatHint, MatLabel} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatOption, MatSelect} from "@angular/material/select";
import {MatTooltip} from "@angular/material/tooltip";
import {MatButtonToggleModule} from "@angular/material/button-toggle";
import {CdkDragDrop, DragDropModule, moveItemInArray} from "@angular/cdk/drag-drop";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {GridComponent} from "../../_reusable-components/grid/grid.component";
import {CssStyle} from "../../shared/models/classes/css-style";
import {CssStyleEnum} from "../../shared/models/enums/css-style.enum";
import {
  describePermission,
  directionOptions,
  effectOptions,
  MovePermission,
  MovePermissionSettings,
  moveVisibilityOptions,
  normalizePermissions,
  PermissionDirectionEnum,
  PermissionEffectEnum
} from "../namespace/classes/move-permission";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";

export interface EditPermissionsData {
  permissions: MovePermissionSettings;
  players: { id: number, role: string }[];
  /** The creator-made teams. */
  teams: { value: number, display: string }[];
  teamsEnabled: boolean;
  width: number;
  height: number;
  /** Cell labels by cell id. */
  labels: Record<number, string>;
  unusedCells: number[];
  /** Merged cells (cell id → the corner they reach), drawn as one cell. */
  merges?: Record<number, number>;
}

/**
 * Lets the creator decide who may move cards by hand: a default (allow or deny everything), then lines
 * that allow or deny, read from top to bottom, where the lowest matching line wins.
 * Closes with the new settings.
 */
@Component({
  selector: 'app-edit-permissions',
  imports: [FormulaInkDirective, EachRowComponent,
    FormsModule, MatButton, MatIconButton, MatIcon, MatFormField, MatHint, MatLabel, MatInput, MatSelect,
    MatOption, MatTooltip, MatButtonToggleModule, DragDropModule, DialogHeaderComponent,
    GridComponent,
  ],
  templateUrl: './edit-permissions.component.html',
  styleUrl: './edit-permissions.component.scss'
})
export class EditPermissionsComponent {
  data = inject<EditPermissionsData>(MAT_DIALOG_DATA);
  private dialogRef = inject<MatDialogRef<EditPermissionsComponent, MovePermissionSettings>>(MatDialogRef);

  readonly effectOptions = effectOptions;
  readonly directionOptions = directionOptions;
  readonly visibilityOptions = moveVisibilityOptions;
  readonly effects = PermissionEffectEnum;
  readonly settings: MovePermissionSettings;

  /** The line whose cell picker is open (null = none). */
  pickingCellsFor: MovePermission | null = null;

  constructor() {
    // Work on a copy: Cancel (closing the dialog) leaves the game unchanged.
    this.settings = normalizePermissions(JSON.parse(JSON.stringify(this.data.permissions ?? {})));
  }

  addEntry() {
    const entry: MovePermission = {
      effect: PermissionEffectEnum.Deny, playerIds: [], teamIds: [], cells: [],
      direction: PermissionDirectionEnum.TakeFrom, when: '', visibilities: [], description: '',
    };
    this.settings.entries.push(entry);
  }

  removeEntry(index: number) {
    if (this.pickingCellsFor === this.settings.entries[index]) this.pickingCellsFor = null;
    this.settings.entries.splice(index, 1);
  }

  duplicateEntry(index: number) {
    this.settings.entries.splice(index + 1, 0, JSON.parse(JSON.stringify(this.settings.entries[index])));
  }

  drop(event: CdkDragDrop<MovePermission[]>) {
    moveItemInArray(this.settings.entries, event.previousIndex, event.currentIndex);
  }

  /** Visibility choices only matter on Allow lines that cover putting cards down. */
  showsVisibilities(entry: MovePermission): boolean {
    return entry.effect === PermissionEffectEnum.Allow && entry.direction !== PermissionDirectionEnum.TakeFrom;
  }

  togglePicker(entry: MovePermission) {
    this.pickingCellsFor = this.pickingCellsFor === entry ? null : entry;
  }

  /** The entries of a list that are text such as "[Player]" (kept as written, shown as their own text). */
  textEntries(list: (number | string)[]): string[] {
    return (list ?? []).filter((v): v is string => typeof v === 'string');
  }

  toggleCell(entry: MovePermission, cell: number) {
    if (this.data.unusedCells.includes(cell)) return;
    // Text entries such as "[Hand]" stay where they are, in front of the numbers
    const text = this.textEntries(entry.cells);
    const numbers = entry.cells.filter((c): c is number => typeof c === 'number');
    entry.cells = [...text, ...(numbers.includes(cell)
      ? numbers.filter(c => c !== cell)
      : [...numbers, cell].sort((a, b) => a - b))];
  }

  /** Highlights the line's cells in its picker. */
  cellStyles(entry: MovePermission): Record<number, CssStyle[]> {
    const styles: Record<number, CssStyle[]> = {};
    const color = entry.effect === PermissionEffectEnum.Allow ? 'var(--success)' : 'var(--danger)';
    for (const cell of entry.cells.filter((c): c is number => typeof c === 'number')) {
      styles[cell] = [
        new CssStyle(CssStyleEnum.Background, `color-mix(in srgb, ${color} 35%, transparent)`),
        new CssStyle(CssStyleEnum.BoxShadow, `0 0 0 2px ${color}`),
      ];
    }
    return styles;
  }

  sentence(entry: MovePermission): string {
    return describePermission(entry,
      id => typeof id === 'string' ? id : this.data.players.find(p => p.id === id)?.role ?? `player ${id}`,
      id => typeof id === 'string' ? id : this.data.teams.find(t => t.value === id)?.display ?? `team ${id}`,
      id => typeof id === 'string' ? id : this.data.labels[id] ? `${this.data.labels[id]} (${id})` : `${id}`);
  }

  cellsText(entry: MovePermission): string {
    return entry.cells.length ? entry.cells.join(', ') : 'Every cell';
  }

  save() {
    // Leave out settings that do nothing, so the saved game stays tidy.
    for (const entry of this.settings.entries) {
      if (!this.showsVisibilities(entry)) entry.visibilities = [];
      entry.when = entry.when?.trim() ?? '';
      entry.description = entry.description?.trim() ?? '';
    }
    this.dialogRef.close(this.settings);
  }
}
