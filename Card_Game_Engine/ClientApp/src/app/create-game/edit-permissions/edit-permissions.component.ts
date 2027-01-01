import {EachRowComponent} from '../../_reusable-components/each-row/each-row.component';
import {rowTableMark} from '../../shared/functions/row-table';
import {Component, DoCheck, inject, OnDestroy, signal} from '@angular/core';
import {CheckSeverityEnum, GameCheck, GameCheckService} from '../../shared/services/game-check.service';
import {MissingNameService} from '../../shared/services/missing-name.service';
import {HandedOutService} from '../../shared/places/handed-out.service';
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
  MoveVisibilityEnum,
  moveVisibilityOptions,
  normalizePermissions,
  PermissionDirectionEnum,
  PermissionEffectEnum
} from "../namespace/classes/move-permission";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";
import {FormulaSwitchComponent} from "../../shared/components/formula-switch/formula-switch.component";
import {listLights} from "../../shared/functions/formula-cells";
import {BoardHighlightService} from "../../shared/services/board-highlight.service";
import {FormulaFocusService} from "../../shared/services/formula-focus.service";
import {GameTable} from "../namespace/classes/game-table";
import {listParts, Pickable, pickedAsWritten, writtenAsPicked} from "../../shared/functions/pick-or-formula";
import {WholeTextDirective} from "../../shared/directives/whole-text.directive";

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
  /** The game's tables: what a line's row.Hand reads lights up on the board beside. */
  tables?: GameTable[];
}

/**
 * Lets the creator decide who may move cards by hand: a default (allow or deny everything), then lines
 * that allow or deny, read from top to bottom, where the lowest matching line wins.
 * Closes with the new settings.
 */
@Component({
  selector: 'app-edit-permissions',
  imports: [WholeTextDirective, FormulaInkDirective, FormulaSwitchComponent, EachRowComponent,
    FormsModule, MatButton, MatIconButton, MatIcon, MatFormField, MatHint, MatLabel, MatSuffix, MatInput, MatSelect,
    MatOption, MatTooltip, MatButtonToggleModule, DragDropModule, DialogHeaderComponent,
    GridComponent,
  ],
  templateUrl: './edit-permissions.component.html',
  styleUrl: './edit-permissions.component.scss'
})
export class EditPermissionsComponent implements DoCheck, OnDestroy {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
  data = inject<EditPermissionsData>(MAT_DIALOG_DATA);
  private dialogRef = inject<MatDialogRef<EditPermissionsComponent, MovePermissionSettings>>(MatDialogRef);

  readonly effectOptions = effectOptions;
  readonly directionOptions = directionOptions;
  readonly visibilityOptions = moveVisibilityOptions;
  readonly effects = PermissionEffectEnum;
  readonly settings: MovePermissionSettings;

  private checker = inject(GameCheckService);
  private missingNames = inject(MissingNameService);
  private handedOut = inject(HandedOutService);
  readonly severities = CheckSeverityEnum;
  /**
   * v0.51 (layer 3): what the engine's checks say about these lines as they are now (a player who may pick cards
   * up but put them nowhere, a line naming a cell outside the board...), asked again a moment after each change.
   */
  readonly findings = signal<GameCheck[]>([]);
  private asked = '';
  private timer: any;

  private boardLights = inject(BoardHighlightService);
  private followed = inject(FormulaFocusService);
  /** v0.63: the line the mouse is on, and the one written in: the cells of the first, else the second, light up on the board beside. */
  private pointed: MovePermission | null = null;
  private writtenIn: MovePermission | null = null;

  /** The line whose cell picker is open (null = none). */
  pickingCellsFor: MovePermission | null = null;

  constructor() {
    // Work on a copy: Cancel (closing the dialog) leaves the game unchanged.
    this.settings = normalizePermissions(JSON.parse(JSON.stringify(this.data.permissions ?? {})));
  }

  ngDoCheck() {
    const now = JSON.stringify(this.settings);
    if (now === this.asked) return;
    this.asked = now;
    this.light();
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.recheck(now), 500);
  }

  ngOnDestroy() {
    clearTimeout(this.timer);
    this.boardLights.hide(this);
  }

  point(entry: MovePermission | null) {
    this.pointed = entry;
    if (entry) this.followed.letGo();
    this.light();
  }

  writeIn(entry: MovePermission | null) {
    this.writtenIn = entry;
    this.light();
  }

  private light() {
    const line = this.pointed ?? this.writtenIn;
    if (!line || !this.settings.entries.includes(line)) return this.boardLights.hide(this);
    const {cells, columns} = listLights(line.cells, this.data.tables, line.each ?? null);
    // (nothing picked: the line is about every cell)
    if (!line.cells.length) for (let cell = 0; cell < this.data.width * this.data.height; cell++) if (!this.data.unusedCells.includes(cell)) cells.add(cell);
    this.boardLights.show(this, cells, columns, line.each ?? null);
  }

  private async recheck(asked: string) {
    const game = this.missingNames.host?.game();
    if (!game) return;
    const checks = await this.checker.check({...game, permissions: this.settings});
    if (asked !== this.asked) return; // changed again meanwhile: a newer answer is on its way
    this.findings.set(checks.filter(c => c.at === '/permissions' || c.at?.startsWith('/permissions/')));
  }

  /**
   * v0.51: what me, here and this are in the line's Only when, by its direction. Dropping, "this" is the card
   * already on top there, not the one moving (judge that one on a Taking from line: this.Cost <= me.Balance).
   */
  whenHint(entry: MovePermission): string {
    const start = 'A formula, empty = always. me = the player moving; ';
    switch (entry.direction) {
      case PermissionDirectionEnum.TakeFrom:
        return start + 'here = the cell taken from; this = the card being taken (this.Cost <= me.Balance).';
      case PermissionDirectionEnum.DropOnto:
        return start + 'here = the cell dropped on (cards(here) = 0); this = the card already on top there, not the ' +
          'one moving: judge that one on a Taking from line.';
      default:
        return start + 'here = the cell; this = the card taken, or when dropping the card already on top there.';
    }
  }

  /** The line a finding is about (its index), or null for the lines as a whole. */
  lineOf(check: GameCheck): number | null {
    const match = /^\/permissions\/entries\/(\d+)/.exec(check.at ?? '');
    return match ? Number(match[1]) : null;
  }

  /** Scrolls to a line and lights it up a moment. */
  showLine(index: number) {
    const element = document.querySelector<HTMLElement>(`[data-focus="permission:${index}"]`);
    if (!element) return;
    element.scrollIntoView({block: 'center', behavior: 'smooth'});
    element.classList.remove('place-flash');
    void element.offsetWidth;
    element.classList.add('place-flash');
    setTimeout(() => element.classList.remove('place-flash'), 2800);
  }

  /** These lines, as they are now, in the game (DraftPage). */
  draftGame(game: any) {
    game.permissions = JSON.parse(JSON.stringify(this.settings));
  }

  addEntry() {
    const entry: MovePermission = {
      effect: PermissionEffectEnum.Deny, playerIds: [], teamIds: [], cells: [],
      direction: PermissionDirectionEnum.TakeFrom, when: '', description: '',
      // once it allows dropping: a card lies as its cell shows it (any choice would let a player lay it face down)
      visibilities: [MoveVisibilityEnum.Cell],
    };
    this.settings.entries.push(entry);
  }

  removeEntry(index: number) {
    if (this.pickingCellsFor === this.settings.entries[index]) this.pickingCellsFor = null;
    this.settings.entries.splice(index, 1);
  }

  duplicateEntry(index: number) {
    // (a line of its own: the number a variant knows the other one by stays with that one)
    const {id, ...copy} = JSON.parse(JSON.stringify(this.settings.entries[index]));
    this.settings.entries.splice(index + 1, 0, copy);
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
    // (in the tutorial the visibility comes later, on the page and in these words)
    return describePermission(this.handedOut.has('permissions.visibility') ? entry : {...entry, visibilities: []},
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

  /** v0.56: a line that can refuse a card a player taps: one about taking cards, that denies or allows only sometimes. */
  canRefuse(entry: MovePermission): boolean {
    return !!entry.reason || entry.direction !== PermissionDirectionEnum.DropOnto &&
      (entry.effect === PermissionEffectEnum.Deny || !!entry.when?.trim());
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
      if (!entry.reason?.trim()) delete entry.reason;
    }
    this.dialogRef.close(this.settings);
  }
}
