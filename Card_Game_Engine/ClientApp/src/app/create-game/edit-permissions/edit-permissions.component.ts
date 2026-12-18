import {EachRowComponent} from '../../_reusable-components/each-row/each-row.component';
import {rowTableMark} from '../../shared/functions/row-table';
import {Component, inject} from '@angular/core';
import {FormsModule} from "@angular/forms";
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {MatFormField, MatHint, MatLabel, MatSuffix} from "@angular/material/form-field";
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
import {FormulaSwitchComponent} from "../../shared/components/formula-switch/formula-switch.component";
import {listParts, Pickable, pickedAsWritten, writtenAsPicked} from "../../shared/functions/pick-or-formula";

/** A line's boxes that may be picked or written as a formula. */
type Box = 'players' | 'teams' | 'cells';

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
  imports: [FormulaInkDirective, FormulaSwitchComponent, EachRowComponent,
    FormsModule, MatButton, MatIconButton, MatIcon, MatFormField, MatHint, MatLabel, MatSuffix, MatInput, MatSelect,
    MatOption, MatTooltip, MatButtonToggleModule, DragDropModule, DialogHeaderComponent,
    GridComponent,
  ],
  templateUrl: './edit-permissions.component.html',
  styleUrl: './edit-permissions.component.scss'
})
export class EditPermissionsComponent {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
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

  /** The entries of a list that are text such as "me.Hand" (kept as written, shown as their own text). */
  textEntries(list: (number | string)[]): string[] {
    return (list ?? []).filter((v): v is string => typeof v === 'string');
  }

  toggleCell(entry: MovePermission, cell: number) {
    if (this.data.unusedCells.includes(cell)) return;
    // Text entries such as "me.Hand" stay where they are, in front of the numbers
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

  // ---- v0.50 (PO finding 23): Players, Teams and Cells picked, or written as a formula (row.Player, row.Hand)

  /** A box switched by hand (true: a formula field); unset, it shows as a formula when it holds one. */
  private readonly boxModes = new WeakMap<MovePermission, Partial<Record<Box, boolean>>>();
  /** The formula field's text as typed, so a comma being typed is kept until the next part. */
  private readonly drafts = new WeakMap<MovePermission, Partial<Record<Box, string>>>();

  private listOf(entry: MovePermission, box: Box): (number | string)[] {
    return (box === 'players' ? entry.playerIds : box === 'teams' ? entry.teamIds : entry.cells) ?? [];
  }

  private setList(entry: MovePermission, box: Box, list: (number | string)[]) {
    if (box === 'players') entry.playerIds = list;
    else if (box === 'teams') entry.teamIds = list;
    else entry.cells = list;
  }

  private optionsOf(box: Box): Pickable[] {
    if (box === 'players') return this.data.players.map(p => ({value: p.id, display: p.role}));
    if (box === 'teams') return this.data.teams.map(t => ({value: t.value, display: t.display}));
    return [];
  }

  /** Whether the box is a formula field: switched so, or holding a part the list or board can't pick. */
  writes(entry: MovePermission, box: Box): boolean {
    return this.boxModes.get(entry)?.[box] ?? this.listOf(entry, box).some(v => typeof v === 'string');
  }

  written(entry: MovePermission, box: Box): string {
    const draft = this.drafts.get(entry)?.[box];
    if (draft !== undefined) return draft;
    const list = this.listOf(entry, box).map(String);
    return box === 'cells' ? list.join(', ') : pickedAsWritten(list, this.optionsOf(box));
  }

  write(entry: MovePermission, box: Box, text: string) {
    this.drafts.set(entry, {...this.drafts.get(entry), [box]: text});
    // A number is a cell or an id; any other part (Player_1, row.Player, me.Hand) is kept as written
    this.setList(entry, box, listParts(text).map(p => /^\d+$/.test(p) ? Number(p) : p));
  }

  switchBox(entry: MovePermission, box: Box) {
    const toFormula = !this.writes(entry, box);
    if (toFormula) {
      if (box === 'cells' && this.pickingCellsFor === entry) this.pickingCellsFor = null;
    } else if (box !== 'cells') {
      // Names the list has become its picks again; a formula part stays, shown as its own text
      this.setList(entry, box, writtenAsPicked(this.listOf(entry, box), this.optionsOf(box)));
    }
    const drafts = {...this.drafts.get(entry)};
    delete drafts[box];
    this.drafts.set(entry, drafts);
    this.boxModes.set(entry, {...this.boxModes.get(entry), [box]: toFormula});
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
