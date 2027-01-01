import {NameFormDirective} from "../../shared/directives/name-form.directive";
import {Component, DestroyRef, ElementRef, NgZone, inject, signal} from '@angular/core';
import {NgTemplateOutlet} from '@angular/common';
import {MAT_DIALOG_DATA, MatDialog, MatDialogRef} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {MatMenu, MatMenuContent, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {MatOption, MatSelect} from '@angular/material/select';
import {MatCheckbox} from '@angular/material/checkbox';
import {DialogHeaderComponent} from '../../_reusable-components/dialog-header/dialog-header.component';
import {
  PositionsSelectorModalComponent
} from '../../_reusable-components/parameter/positions-selector-modal/positions-selector-modal.component';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {FormulaTextComponent} from '../../shared/components/formula-text/formula-text.component';
import {UsedInComponent} from '../../shared/components/used-in/used-in.component';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {NameChange} from '../../shared/services/game-variants.service';
import {MadeForYouComponent} from '../../shared/components/made-for-you/made-for-you.component';
import {DraftPage, indexOfThing, unchangedSince} from '../namespace/classes/draft-page';
import {blankColumn, blankTable, NAME_CREATORS} from '../namespace/classes/name-creators';
import {VariableDefinition, VariableScopeEnum, VariableTypeEnum} from '../namespace/classes/variable';
import {CardColumnSettings, COLUMN_KEYS, resolveColumns} from '../namespace/classes/card-columns';
import {
  cellText, columnKind, ColumnType, columnTypeOptions, GameTable, isSafeWord, listParts, rowKey, TableColumn, TableRow,
  TableUses, usesText, variableColumnKind, variableColumnKinds
} from '../namespace/classes/game-table';

export interface EditTablesData {
  tables: GameTable[];
  players: { id: number, role: string }[];
  teams: { id: number, name: string }[];
  variables: VariableDefinition[];
  cardColumns: CardColumnSettings | null;
  /** The board: its size, the names of its cells and the squares the game doesn't use. */
  cellCount: number;
  labels: Record<number, string>;
  /** How often each table (name in lower case) is used "for each row". */
  uses: Record<string, TableUses>;
}

/** What the page closes with: the tables, and the tables that got another name (their "for each row" follows). */
export interface EditTablesResult {
  tables: GameTable[];
  /** Tables and columns that got another name (v0.48: columns first): every formula that names them follows. */
  renamed: NameChange[];
}

/** How one cell is edited: typed, picked from a list, picked on the board. */
type Editor = 'text' | 'yesNo' | 'one' | 'many' | 'cell' | 'cells' | 'inherits';

interface Choice {
  /** What is written into the game. */
  value: string | number;
  /** What people read. */
  display: string;
  /** Every way the engine reads it (lower case), to recognise a cell written by hand. */
  reads: string[];
}

/** The game's tables: rows that tie things together (a player, their hand, their spot). Rules never change one. */
import {variableWithWhose} from "../../shared/components/variable-name/variable-name.component";
import {WholeTextDirective} from "../../shared/directives/whole-text.directive";
@Component({
  selector: 'app-edit-tables',
  imports: [
    WholeTextDirective, NgTemplateOutlet, MatIcon, MatTooltip, MatMenu, MatMenuContent, MatMenuItem, MatMenuTrigger, MatSelect, MatOption, MatCheckbox,
    DialogHeaderComponent, FormulaInkDirective, FormulaTextComponent, UsedInComponent, MadeForYouComponent, NameFormDirective,
  ],
  templateUrl: './edit-tables.component.html',
  styleUrl: './edit-tables.component.scss',
})
export class EditTablesComponent implements DraftPage {
  data = inject<EditTablesData>(MAT_DIALOG_DATA);
  private dialogRef = inject<MatDialogRef<EditTablesComponent, EditTablesResult>>(MatDialogRef);
  private dialog = inject(MatDialog);

  readonly typeOptions = columnTypeOptions;
  /** What the page edits (the bar under the page watches it for changes that are not applied). */
  readonly settings: { tables: GameTable[] };
  /** The name each table came with (a table made here has none). */
  private readonly cameAs = new Map<GameTable, string>();
  /** The name each column had when the page opened. */
  private readonly columnCameAs = new Map<TableColumn, string>();
  private readonly uses = inject(NameUsesService);

  /** v0.49: the name of the table a row is in (a name typed in its cell may be one of its columns). */
  tableNameOf(row: TableRow): string | null {
    return this.settings.tables.find(t => t.rows?.includes(row))?.name?.trim() || null;
  }

  /** The names a table and a column had when the page opened (their uses are listed under them until Apply). */
  tableAtOpen(table: GameTable): string | undefined {
    return this.cameAs.get(table)?.trim() || undefined;
  }

  columnAtOpen(column: TableColumn): string | undefined {
    return this.columnCameAs.get(column) || undefined;
  }
  /** The page is narrow (a phone upright): a row is shown as a card. */
  readonly narrow = signal(false);
  /** The table that is open (the others show one line). */
  opened: GameTable | null = null;
  /** The column whose settings are open. */
  column: TableColumn | null = null;
  /** The table shown on the whole screen. */
  full: GameTable | null = null;
  /** The written cell being typed in (the others show their names bold and coloured). */
  editing: { row: TableRow, column: TableColumn } | null = null;
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  /** Narrow: the row on screen, per table. */
  private readonly shownRow = new Map<GameTable, number>();
  /** Cells the person chose to write as a variable or formula (they would otherwise show their picker). */
  private readonly written = new Map<TableRow, Set<string>>();

  constructor() {
    this.settings = {tables: JSON.parse(JSON.stringify(this.data.tables ?? []))};
    for (const table of this.settings.tables) {
      table.columns ??= [];
      table.rows ??= [];
      this.cameAs.set(table, table.name ?? '');
      for (const column of table.columns) this.columnCameAs.set(column, (column.name ?? '').trim());
    }
    // A jump here opens its table
    const focus = /^table:(\d+)$/.exec(this.uses.focus()?.key ?? '');
    this.opened = (focus ? this.settings.tables[Number(focus[1])] : null) ?? this.settings.tables[0] ?? null;

    const host: HTMLElement = inject(ElementRef).nativeElement;
    const zone = inject(NgZone);
    const watch = new ResizeObserver(entries => {
      const narrow = entries[0].contentRect.width < 640;
      if (narrow !== this.narrow()) zone.run(() => this.narrow.set(narrow));
    });
    watch.observe(host);
    inject(DestroyRef).onDestroy(() => watch.disconnect());
  }

  // ---- tables ----

  get tables(): GameTable[] {
    return this.settings.tables;
  }

  private freeName(wanted: string, taken: string[]): string {
    // v0.49: nor a name anything else of the game has (compared as the name rule compares: case and spaces aside)
    const flat = (n: string) => (n ?? '').replace(/[\s_]+/g, '').toLowerCase();
    const names = [...taken, ...this.uses.namesInUse(this.layNames)].map(flat);
    if (!names.includes(flat(wanted))) return wanted;
    for (let n = 2; ; n++) if (!names.includes(flat(`${wanted}_${n}`))) return `${wanted}_${n}`;
  }

  // ---- v0.49: one name, one thing

  /** Lays the page's tables over the game, as they stand, for the name rule. */
  private readonly layNames = (game: any) => game.tables = this.tables;

  /**
   * v0.50 (PO finding 30): a table's or column's name as it is being typed, before it is applied, so its problem
   * (taken, a word formulas use) shows as you type, not only once the field is left.
   */
  readonly typing = new Map<GameTable | TableColumn, string>();

  /** What already has this table's name (a variable, a function, another table...), or null. */
  tableNameTaken(table: GameTable, typed?: string): string | null {
    return this.uses.nameTakenBy(typed ?? table.name, `/tables/${this.tables.indexOf(table)}`, this.layNames);
  }

  /** What already has this column's name (a variable, a column of its own table...), or null. */
  columnNameTaken(table: GameTable, column: TableColumn, typed?: string): string | null {
    return this.uses.nameTakenBy(typed ?? column.name, `/tables/${this.tables.indexOf(table)}/columns/${table.columns.indexOf(column)}`, this.layNames);
  }

  private nextId(used: { id?: number | null }[]): number {
    return Math.max(0, ...used.map(u => Number(u?.id) || 0)) + 1;
  }

  /** A table with one row per player: who, and their hand (the cell is picked afterwards). */
  addSeats() {
    const names = this.tables.map(t => t.name);
    const table: GameTable = {
      id: this.nextId(this.tables),
      name: this.freeName('Seats', names),
      key: 'Player',
      columns: [{name: 'Player', type: 'player'}, {name: 'Hand', type: 'cell'}],
      rows: this.data.players.map((p, i) => ({id: i + 1, Player: this.playerWord(p)})),
    };
    this.tables.push(table);
    this.opened = table;
    this.column = null;
  }

  addEmpty() {
    // (the same blank a table made where its name is typed starts from, v0.49)
    const table: GameTable = {...blankTable(this.freeName('Table', this.tables.map(t => t.name))), id: this.nextId(this.tables)};
    this.tables.push(table);
    this.opened = table;
    this.column = table.columns[0];
  }

  removeTable(table: GameTable) {
    const name = this.tableAtOpen(table);
    if (name ? !this.uses.confirmRemove({kind: 'table', name}, `The table "${name}"`) : !confirm(`Remove the table "${table.name}"?`)) return;
    this.tables.splice(this.tables.indexOf(table), 1);
    if (this.opened === table) this.opened = this.tables[0] ?? null;
    this.column = null;
  }

  toggle(table: GameTable) {
    this.full = null;
    this.opened = this.opened === table ? null : table;
    this.column = null;
  }

  usesOf(table: GameTable): TableUses | undefined {
    return this.data.uses?.[(this.cameAs.get(table) ?? '').trim().toLowerCase()];
  }

  usedBy(table: GameTable): string {
    return usesText(this.usesOf(table));
  }

  keyColumn(table: GameTable): TableColumn | null {
    const key = (table.key ?? '').trim().toLowerCase();
    return key ? table.columns.find(c => c.name.trim().toLowerCase() === key) ?? null : null;
  }

  // ---- columns ----

  kind(column: TableColumn): ColumnType | null {
    return columnKind(column.type);
  }

  typeName(column: TableColumn): string {
    return this.typeOptions.find(o => o.value === this.kind(column))?.display.toLowerCase() ?? column.type;
  }

  isWorkedOut(column: TableColumn): boolean {
    return !!column.formula?.trim();
  }

  isList(column: TableColumn): boolean {
    return this.kind(column) === 'cells' || this.kind(column) === 'players';
  }

  addColumn(table: GameTable) {
    const column: TableColumn = blankColumn(this.freeName('Column', table.columns.map(c => c.name)));
    table.columns.push(column);
    this.column = column;
  }

  openColumn(column: TableColumn) {
    this.column = this.column === column ? null : column;
  }

  renameColumn(table: GameTable, column: TableColumn, name: string) {
    const old = column.name;
    if (name === old) return;
    for (const row of table.rows) {
      const key = rowKey(row, old);
      if (!(key in row)) continue;
      const value = row[key];
      delete row[key];
      if (name.trim()) row[name.trim()] = value;
    }
    if ((table.key ?? '').trim().toLowerCase() === old.trim().toLowerCase() && old.trim()) table.key = name.trim();
    column.name = name;
  }

  setType(table: GameTable, column: TableColumn, type: string) {
    column.type = type;
    const kind = this.kind(column);
    if (kind === 'variable') {
      // v0.53: the kind of variable its cells name; each row names its own (no formula for every row)
      if (!variableColumnKind(column.of)) column.of = 'game number';
      delete column.formula;
    } else if (kind !== 'choice') delete column.of;
    else column.of ??= this.choiceSources[0] ?? '';
    if (this.isList(column) && this.keyColumn(table) === column) table.key = null;
  }

  setFormula(column: TableColumn, text: string) {
    if (text.trim()) column.formula = text.trim(); else delete column.formula;
  }

  setKey(table: GameTable, column: TableColumn, on: boolean) {
    if (on) table.key = column.name.trim();
    else if (this.keyColumn(table) === column) table.key = null;
  }

  moveColumn(table: GameTable, column: TableColumn, by: number) {
    const from = table.columns.indexOf(column), to = from + by;
    if (to < 0 || to >= table.columns.length) return;
    table.columns.splice(from, 1);
    table.columns.splice(to, 0, column);
  }

  removeColumn(table: GameTable, column: TableColumn) {
    const name = this.columnAtOpen(column);
    if (name && !this.uses.confirmRemove({kind: 'column', name, of: this.tableAtOpen(table)}, `The column "${name}"`)) return;
    for (const row of table.rows) delete row[rowKey(row, column.name)];
    if (this.keyColumn(table) === column) table.key = null;
    table.columns.splice(table.columns.indexOf(column), 1);
    this.column = null;
  }

  /** The Choice variables of the game, then what every card has (Rank, Suit, Color). */
  get choiceSources(): string[] {
    const own = this.data.variables.filter(v => Number(v.type) === VariableTypeEnum.Enum && v.name?.trim()).map(v => v.name.trim());
    const cards = resolveColumns(this.data.cardColumns);
    return [...own, ...COLUMN_KEYS.filter(k => !cards[k].off).map(k => cards[k].name)];
  }

  readonly variableKinds = variableColumnKinds;

  /** v0.53: whether a Variable column holds this kind ("player number" = a player's number). */
  holdsKind(column: TableColumn, kind: { scope: number, type: number }): boolean {
    const held = variableColumnKind(column.of);
    return !!held && held.scope === kind.scope && held.type === kind.type;
  }

  /** A Choice variable with whose it is ("Rank (game)"); a card's own Rank, Suit or Color: "(card)". */
  choiceLabel(source: string): string {
    const own = this.data.variables.find(v => Number(v.type) === VariableTypeEnum.Enum && v.name?.trim() === source);
    return variableWithWhose(source, own ? own.scope : 3);
  }

  // ---- rows ----

  addRow(table: GameTable, copyOf?: TableRow) {
    const row: TableRow = copyOf ? JSON.parse(JSON.stringify(copyOf)) : {};
    row['id'] = this.nextId(table.rows);
    // (a copy would have the same key as its original: the key is left for the person to fill)
    const key = this.keyColumn(table);
    if (copyOf && key) delete row[rowKey(row, key.name)];
    const at = copyOf ? table.rows.indexOf(copyOf) + 1 : table.rows.length;
    table.rows.splice(at, 0, row);
    this.shownRow.set(table, at);
  }

  removeRow(table: GameTable, row: TableRow) {
    table.rows.splice(table.rows.indexOf(row), 1);
    this.shownRow.set(table, Math.max(0, Math.min(this.rowAt(table), table.rows.length - 1)));
  }

  moveRow(table: GameTable, row: TableRow, by: number) {
    const from = table.rows.indexOf(row), to = from + by;
    if (to < 0 || to >= table.rows.length) return;
    table.rows.splice(from, 1);
    table.rows.splice(to, 0, row);
    this.shownRow.set(table, to);
  }

  rowAt(table: GameTable): number {
    return Math.max(0, Math.min(this.shownRow.get(table) ?? 0, table.rows.length - 1));
  }

  step(table: GameTable, by: number) {
    this.shownRow.set(table, Math.max(0, Math.min(this.rowAt(table) + by, table.rows.length - 1)));
  }

  /** What a row is called: its key as people read it, else nothing. */
  rowLabel(table: GameTable, row: TableRow): string {
    const key = this.keyColumn(table);
    return key ? this.display(key, row) : '';
  }

  // ---- cells ----

  text(row: TableRow, column: TableColumn): string {
    return cellText(row[rowKey(row, column.name)]);
  }

  private isWritten(row: TableRow, column: TableColumn): boolean {
    return !!this.written.get(row)?.has(column.name);
  }

  private setWritten(row: TableRow, column: TableColumn, on: boolean) {
    if (!this.written.has(row)) this.written.set(row, new Set());
    if (on) this.written.get(row)!.add(column.name); else this.written.get(row)!.delete(column.name);
  }

  /** The choices a picker column offers. */
  choices(column: TableColumn): Choice[] {
    switch (this.kind(column)) {
      case 'player':
      case 'players':
        return this.data.players.map(p => ({
          value: this.playerWord(p), display: p.role || `Player ${p.id}`,
          reads: [(p.role ?? '').trim().toLowerCase(), String(p.id)],
        }));
      case 'team':
        return this.data.teams.map(t => ({
          value: isSafeWord((t.name ?? '').trim()) ? t.name.trim() : t.id, display: t.name || `Team ${t.id}`,
          reads: [(t.name ?? '').trim().toLowerCase(), String(t.id)],
        }));
      case 'choice': {
        const of = (column.of ?? '').trim().toLowerCase();
        const variable = this.data.variables.find(v => Number(v.type) === VariableTypeEnum.Enum && (v.name ?? '').trim().toLowerCase() === of);
        const cards = resolveColumns(this.data.cardColumns);
        const options = variable?.options ?? COLUMN_KEYS.map(k => cards[k]).find(c => c.name.trim().toLowerCase() === of)?.options ?? [];
        return options.map(o => ({value: o.name, display: o.name, reads: [(o.name ?? '').trim().toLowerCase()]}));
      }
      case 'variable': {
        // v0.53: the game's variables of the column's kind, by name (bare: the column already says whose, and a
        // phone has no room for it twice)
        const held = variableColumnKind(column.of);
        return this.data.variables
          .filter(v => v.name?.trim() && (!held || (Number(v.scope) === held.scope && Number(v.type) === held.type)))
          .map(v => ({
            value: v.name.trim(),
            display: held ? v.name.trim() : variableWithWhose(v.name.trim(), v.scope),
            reads: [v.name.trim().toLowerCase()],
          }));
      }
      default:
        return [];
    }
  }

  private playerWord(player: { id: number, role: string }): string | number {
    const role = (player.role ?? '').trim();
    return isSafeWord(role) ? role : player.id;
  }

  /** The parts of a cell as choices of its column (null: a part is none of them, so it is a variable or formula). */
  private picked(row: TableRow, column: TableColumn): Choice[] | null {
    const text = this.text(row, column);
    const parts = this.isList(column) ? listParts(text) : text ? [text] : [];
    const choices = this.choices(column);
    const found = parts.map(part => choices.find(c => c.reads.includes(part.replace(/^"|"$/g, '').trim().toLowerCase())));
    return found.some(f => !f) ? null : found as Choice[];
  }

  /** The cells a cell names as written numbers (null: it is a variable or formula). */
  cellNumbers(row: TableRow, column: TableColumn): number[] | null {
    const text = this.text(row, column);
    const parts = this.kind(column) === 'cells' ? listParts(text) : text ? [text] : [];
    return parts.every(p => /^\d+$/.test(p)) ? parts.map(Number) : null;
  }

  /** How this cell is edited now. */
  editor(row: TableRow, column: TableColumn): Editor {
    const own = this.text(row, column) !== '';
    if (this.isWritten(row, column)) return 'text';
    if (!own && this.isWorkedOut(column)) return 'inherits';
    switch (this.kind(column)) {
      case 'yesNo':
        return !own || ['yes', 'no', 'true', 'false'].includes(this.text(row, column).toLowerCase()) ? 'yesNo' : 'text';
      case 'player':
      case 'team':
      case 'choice':
      case 'variable':
        return this.picked(row, column) ? 'one' : 'text';
      case 'players':
        return this.picked(row, column) ? 'many' : 'text';
      case 'cell':
        return this.cellNumbers(row, column) ? 'cell' : 'text';
      case 'cells':
        return this.cellNumbers(row, column) ? 'cells' : 'text';
      default:
        return 'text';
    }
  }

  /** A cell that is worked out while playing: it names a variable, a column or a function. */
  isDynamic(row: TableRow, column: TableColumn): boolean {
    const text = this.text(row, column);
    if (/\(/.test(text)) return true;
    // v0.50: a name after a dot (game.Round, North.Score). In a text column only what a formula starts with counts,
    // so words such as "Dr.Who" stay text
    if (column.type !== 'text') return /[\p{L}_][\p{L}\p{N}_]*\.[\p{L}_]/u.test(text);
    const names = [...(this.data.players ?? []).map(p => p.role), ...(this.data.teams ?? []).map(t => t.name)]
      .map((n: unknown) => String(n ?? '').trim().replace(/\s+/g, '_').toLowerCase()).filter(n => n);
    return [...text.matchAll(/([\p{L}_][\p{L}\p{N}_]*)\.[\p{L}_]/gu)]
      .some(m => ['game', 'me', 'row', 'tables', 'this', 'here', 'owner', 'moved', 'changed'].includes(m[1].toLowerCase()) || names.includes(m[1].toLowerCase()));
  }

  isEditing(row: TableRow, column: TableColumn): boolean {
    return this.editing?.row === row && this.editing.column === column;
  }

  /** Type in a written cell: its field takes the place of the coloured text. */
  edit(row: TableRow, column: TableColumn) {
    this.editing = {row, column};
    setTimeout(() => (this.host.querySelector('.cell-edit input:not([readonly])[data-editing]') as HTMLInputElement | null)?.focus());
  }

  /** A column whose cells are picked (the others are typed): it offers "a variable or formula" as another way. */
  isPicked(column: TableColumn): boolean {
    return !['number', 'text', null].includes(this.kind(column));
  }

  set(row: TableRow, column: TableColumn, value: any) {
    const key = rowKey(row, column.name);
    const empty = value === null || value === undefined || value === '' || (Array.isArray(value) && !value.length);
    if (empty) delete row[key]; else row[key] = value;
  }

  /** A typed cell: a written number stays a number, anything else is kept as text. */
  setText(row: TableRow, column: TableColumn, typed: string) {
    const text = typed.trim();
    this.set(row, column, this.kind(column) !== 'text' && /^-?\d+(\.\d+)?$/.test(text) ? Number(text) : text);
    if (!text) this.setWritten(row, column, false);
  }

  /** A choice from a list ("" = empty, "\u0000" = write a variable or formula instead). */
  pick(row: TableRow, column: TableColumn, value: string) {
    if (value === WRITE) return this.write(row, column);
    const choice = this.choices(column).find(c => String(c.value) === value);
    this.set(row, column, this.kind(column) === 'yesNo' ? value : choice?.value ?? '');
  }

  pickMany(row: TableRow, column: TableColumn, values: (string | number)[]) {
    this.set(row, column, values);
  }

  one(row: TableRow, column: TableColumn): string {
    if (this.kind(column) === 'yesNo') {
      const text = this.text(row, column).toLowerCase();
      return text === 'true' ? 'yes' : text === 'false' ? 'no' : text;
    }
    return String(this.picked(row, column)?.[0]?.value ?? '');
  }

  many(row: TableRow, column: TableColumn): (string | number)[] {
    return (this.picked(row, column) ?? []).map(c => c.value);
  }

  /** Write a variable or formula into this cell instead of picking. */
  write(row: TableRow, column: TableColumn) {
    this.setWritten(row, column, true);
  }

  /** Back to picking: what was written goes (it was no fixed value). */
  backToPicker(row: TableRow, column: TableColumn) {
    this.setWritten(row, column, false);
    if (this.editor(row, column) === 'text') this.set(row, column, '');
  }

  /** A row gives its own value where the column works one out for every row. */
  overrule(row: TableRow, column: TableColumn) {
    this.setWritten(row, column, true);
  }

  /** A row that gave its own value goes back to the column's formula. */
  followColumn(row: TableRow, column: TableColumn) {
    this.setWritten(row, column, false);
    this.set(row, column, '');
  }

  cellName(cell: number): string {
    const label = this.data.labels?.[cell];
    return label ? `${cell} · ${label}` : String(cell);
  }

  pickCells(row: TableRow, column: TableColumn) {
    const single = this.kind(column) === 'cell';
    this.dialog.open(PositionsSelectorModalComponent, {
      data: {positions: new Set<number>(this.cellNumbers(row, column) ?? []), single},
    }).afterClosed().subscribe((cells?: string) => {
      if (cells === undefined || cells === null) return;
      const numbers = cells.split(',').map(c => c.trim()).filter(c => c !== '').map(Number).filter(n => !isNaN(n));
      this.set(row, column, single ? numbers[0] ?? '' : numbers);
    });
  }

  /** A cell as people read it (a row's name, the phone's card title). */
  display(column: TableColumn, row: TableRow): string {
    if (this.isPicked(column) && this.kind(column) !== 'yesNo' && !this.kind(column)?.startsWith('cell')) {
      const picked = this.picked(row, column);
      if (picked) return picked.map(c => c.display).join(', ');
    }
    return this.text(row, column);
  }

  /** What to type into a cell that is written: variables of the column's type, by name. */
  hint(column: TableColumn): string {
    const wanted: Partial<Record<ColumnType, VariableTypeEnum>> = {
      number: VariableTypeEnum.Number, yesNo: VariableTypeEnum.Boolean, player: VariableTypeEnum.Player,
      players: VariableTypeEnum.PlayerList, cell: VariableTypeEnum.Cell, choice: VariableTypeEnum.Enum,
    };
    const kind = this.kind(column);
    const type = kind ? wanted[kind] : undefined;
    const variable = type === undefined ? undefined
      : this.data.variables.find(v => Number(v.type) === type && v.scope === VariableScopeEnum.Game && v.name?.trim());
    if (kind === 'number') return variable ? `12 or game.${variable.name.trim()}` : '12 or a formula';
    if (kind === 'text') return 'text';
    if (kind === 'variable') return 'a variable\'s name, e.g. Damage_Left';
    return variable ? `game.${variable.name.trim()} or a formula` : 'a variable or formula';
  }

  readonly WRITE = WRITE;

  // ---- apply ----

  // ---- v0.49: the page's draft for things made where their name is typed

  draftGame(game: any) {
    game.tables = JSON.parse(JSON.stringify(this.tables));
    if (!game.tables.length) delete game.tables;
  }

  addDraft(kind: string, item: any, of: string | null): string | null {
    const named = (name: string | null) => this.tables.find(t => (t.name ?? '').trim().toLowerCase() === (name ?? '').trim().toLowerCase());
    if (kind === 'table') {
      const table: GameTable = JSON.parse(JSON.stringify(item));
      table.columns ??= [];
      table.rows ??= [];
      this.tables.push(table);
      this.opened = table;
      this.column = null;
      return 'table:' + (this.tables.length - 1);
    }
    if (kind === 'column') {
      const table = named(of);
      if (!table) return null;
      const column: TableColumn = JSON.parse(JSON.stringify(item));
      table.columns.push(column);
      this.opened = table;
      this.column = column;
      return 'table:' + this.tables.indexOf(table);
    }
    return null;
  }

  removeDraft(kind: string, item: any, of: string | null): boolean {
    const creator = NAME_CREATORS[kind];
    if (kind === 'table') {
      const index = indexOfThing(this.tables, item);
      if (index < 0 || !unchangedSince(this.tables[index], item, creator.essence!)) return false;
      if (this.opened === this.tables[index]) this.opened = null;
      this.tables.splice(index, 1);
      return true;
    }
    if (kind === 'column') {
      const table = this.tables.find(t => (t.name ?? '').trim().toLowerCase() === (of ?? '').trim().toLowerCase());
      const index = table ? table.columns.findIndex(c => (c.name ?? '').trim().toLowerCase() === (item.name ?? '').trim().toLowerCase()) : -1;
      if (!table || index < 0 || !unchangedSince(table.columns[index], item, creator.essence!)) return false;
      if (this.column === table.columns[index]) this.column = null;
      table.columns.splice(index, 1);
      return true;
    }
    return false;
  }

  /** v0.49: a table or column has a name another thing of the game has (the builder greys Apply). */
  nameClash(): boolean {
    return this.tables.some(t => (t.name ?? '').trim() && !!this.tableNameTaken(t)
      || t.columns.some(c => (c.name ?? '').trim() && !!this.columnNameTaken(t, c)));
  }

  save() {
    // v0.49: a name another thing of the game has is refused: its table (and column) opens, its field says why
    for (const table of this.tables) {
      const column = table.columns.find(c => (c.name ?? '').trim() && this.columnNameTaken(table, c));
      if ((table.name ?? '').trim() && this.tableNameTaken(table) || column) {
        this.opened = table;
        if (column) this.column = column;
        return;
      }
    }
    const columns: NameChange[] = [];
    const tables: NameChange[] = [];
    for (const table of this.tables) {
      table.name = (table.name ?? '').trim();
      for (const column of table.columns) column.name = (column.name ?? '').trim();
      if (!table.key) delete table.key;
      const from = (this.cameAs.get(table) ?? '').trim();
      // A column is found under its table's name as it was: columns are renamed before tables
      for (const column of table.columns) {
        const was = this.columnCameAs.get(column);
        if (from && was && column.name && was !== column.name) columns.push({kind: 'column', from: was, to: column.name, of: from});
      }
      if (from && table.name && from !== table.name) tables.push({kind: 'table', from, to: table.name});
    }
    this.dialogRef.close({tables: JSON.parse(JSON.stringify(this.tables)), renamed: [...columns, ...tables]});
  }
}

/** The list value that means "write a variable or formula instead". */
const WRITE = '\u0000write';
