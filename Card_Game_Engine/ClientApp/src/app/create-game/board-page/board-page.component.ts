import {ChangeDetectorRef, Component, DestroyRef, ElementRef, HostListener, Input, OnInit, effect, inject, output, untracked, viewChild} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {debounceTime} from 'rxjs';
import {NgStyle} from '@angular/common';
import {FormGroup, FormsModule} from '@angular/forms';
import {MatIconModule} from '@angular/material/icon';
import {MatTooltipModule} from '@angular/material/tooltip';
import {GridComponent} from '../../_reusable-components/grid/grid.component';
import {ScatterSampleComponent} from './scatter-sample.component';
import {LAST_CARD_CHOICES, LAYOUT_CHOICES} from '../../_reusable-components/cell-cards/cell-layouts';
import {CssStyle} from '../../shared/models/classes/css-style';
import {cellAreas, corners} from '../../shared/functions/cell-areas';
import {JsonToForm} from '../../shared/functions/global';
import {BoardSettings, GAP_SIZES, Gaps, MOST_GAP, SizedCell, Together, USUAL_GAP, gapsOf, hasSmallGaps, normalizeBoard, standsClose, staysTogether, usesFreeSpace} from '../../shared/functions/board-size';
import {SignalRService} from '../../shared/services/signalr.service';
import {BoardChange, GameVariantsService} from '../../shared/services/game-variants.service';
import {VisibilityEnum} from '../namespace/enums/visibility.enum';
import {VisibilityOption} from '../namespace/classes/visibility-option';
import {GridItem, isPlainCell, newCell} from '../namespace/classes/grid-item';
import {BoardHistoryService} from './board-history.service';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {UsedInComponent} from '../../shared/components/used-in/used-in.component';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {gameLoaded} from '../import-rules/game-json';

export type BoardTool = 'select' | 'paint' | 'label' | 'layout' | 'unused' | 'merge';

/** A rectangle of squares: its first row and column, and its size. */
interface Area { row: number, col: number, rows: number, cols: number }

/** What a pointer that is held down is doing. */
interface Drag {
  how: 'move' | 'size' | 'pick' | 'merge' | 'brush';
  /** move: the cell; size: the corner that stays; pick, merge: the square it began on. */
  from: number;
  /** move: how far inside the cell it was taken (squares). */
  row: number;
  col: number;
  x: number;
  y: number;
  pointer: number;
  began: boolean;
  at: number;
}

interface Note {
  text: string;
  problems: string[];
  unsure: string[];
  /** After two cells changed places: the first one can take the other's place instead. */
  instead?: { cell: number, to: number, words: string } | null;
}

/**
 * The Board page (v0.54, moved out of the builder's own component). Its first tool picks cells: a click shows
 * everything about a cell in one place, dragging moves it, its corners change its size. The others do one thing to
 * many cells, by clicking them or drawing over them. What changes a cell's number goes through the server, so every
 * rule, button, permission line and test that names it follows (`change`); the rest is written here (`write`).
 */
@Component({
  selector: 'app-board-page',
  imports: [FormsModule, NgStyle, MatIconModule, MatTooltipModule, GridComponent, UsedInComponent, FormulaInkDirective, ScatterSampleComponent],
  templateUrl: './board-page.component.html',
  styleUrl: './board-page.component.scss',
})
export class BoardPageComponent implements OnInit {
  private variants = inject(GameVariantsService);
  private signalr = inject(SignalRService);
  private history = inject(BoardHistoryService);
  private cdr = inject(ChangeDetectorRef);
  private nameUses = inject(NameUsesService);
  private destroyRef = inject(DestroyRef);

  @Input({required: true}) form!: FormGroup;
  @Input() seenByOptions: VisibilityOption[] = [];
  @Input() playerIds: number[] = [];
  @Input() itemStyles: Record<number, CssStyle[]> = {};
  /** The grid was changed: the builder draws its colours again. */
  readonly changed = output<void>();

  private readonly stage = viewChild<ElementRef<HTMLElement>>('stage');

  readonly tools: { id: BoardTool, icon: string, name: string, tip: string }[] = [
    {id: 'select', icon: 'pan_tool_alt', name: 'Pick', tip: 'Click a cell to change it, drag it to move it, drag its corners to make it bigger or smaller'},
    {id: 'paint', icon: 'palette', name: 'Who sees it', tip: 'Choose who, then click cells or draw over them'},
    {id: 'label', icon: 'label', name: 'Name', tip: 'Type a name, then click cells to give it to them'},
    {id: 'layout', icon: 'style', name: 'Card layout', tip: 'Choose how cards lie, then click cells or draw over them'},
    {id: 'unused', icon: 'block', name: 'Not used', tip: 'Click squares the game does not need, or draw over them'},
    {id: 'merge', icon: 'crop_free', name: 'Merge', tip: 'Draw over squares to make them one cell. Click a merged cell to split it'},
  ];
  tool: BoardTool = 'select';
  /** The cells picked (their numbers). */
  picked: number[] = [];
  /** "Move" was pressed: the next click says where the picked cell goes. */
  moving = false;
  mergeStart: number | null = null;
  busy = false;
  note: Note | null = null;
  /** Where each cell is named in the game, by cell number. */
  uses: Record<number, string[]> = {};

  brush: VisibilityOption | null = null;
  labelText = '';
  layout = 'pile';
  take: 'top' | 'any' = 'top';
  reorder = false;
  lastCard = 'middle';
  readonly layoutChoices = LAYOUT_CHOICES;
  readonly lastCardChoices = LAST_CARD_CHOICES;
  readonly outlineHints: Record<string, string> = {
    auto: 'Shown where players take, put or pick cards themselves. A cell only the rules use stays blank until a card lands.',
    always: 'The empty cell shows its outline and name.',
    never: 'The empty cell shows nothing until a card lands.',
  };

  drag: Drag | null = null;
  /** The click that ends a drag is not a click. */
  private dragEnded = 0;
  /** Drawing over cells: which way the first one went, and the cells done. */
  private stroke: { on: boolean | null, done: Set<number>, key: string } | null = null;
  private strokes = 0;
  private typing = 0;

  constructor() {
    // Another way to play is shown: what was picked and said was about the one before
    effect(() => {
      this.variants.editing();
      untracked(() => this.startOver());
    });
    // A jump to a cell, or Back from a place its "used in" went to: the cell is picked, so its card is open again
    effect(() => {
      const cell = /^cell:(\d+)$/.exec(this.nameUses.focus()?.key ?? '');
      if (cell) untracked(() => {
        this.tool = 'select';
        this.picked = [this.cellAt(Number(cell[1]))];
      });
    });
    // Another game, or another board from the AI
    gameLoaded.pipe(takeUntilDestroyed()).subscribe(() => this.startOver());
  }

  private startOver() {
    this.picked = [];
    this.moving = false;
    this.mergeStart = null;
    this.note = null;
  }

  ngOnInit() {
    this.lookUpUses();
    // Whatever changes the game while this page is open (this page, the AI beside it)
    this.form.valueChanges.pipe(debounceTime(150), takeUntilDestroyed(this.destroyRef)).subscribe(() => this.lookUpUses());
  }

  private lookUpUses() {
    this.variants.cellUses(this.form).then(uses => {
      this.uses = uses;
      this.cdr.markForCheck();
    });
  }

  // ---------------------------------------------------------------- the board as it is

  get width(): number { return this.form.get('width')!.value; }
  get height(): number { return this.form.get('height')!.value; }
  get start(): number { return this.form.get('startingPosition')!.value ?? 0; }
  get grid(): Record<number, GridItem> { return this.form.get('grid')!.value ?? {}; }

  private areasOf: { of: string, areas: ReturnType<typeof cellAreas> } | null = null;

  get areas(): ReturnType<typeof cellAreas> {
    const of = `${this.width} ${this.height} ` + Object.entries(this.grid).filter(([, c]) => c?.mergeTo != null).map(([k, c]) => `${k}-${c.mergeTo}`).join();
    if (this.areasOf?.of !== of) this.areasOf = {of, areas: cellAreas(this.grid, this.width, this.height)};
    return this.areasOf.areas;
  }

  /** The cell a square belongs to: itself, or the merged cell that covers it. */
  cellAt(square: number): number {
    return this.areas.covered.get(square) ?? square;
  }

  areaOf(cell: number): Area {
    const area = this.areas.areas.get(cell);
    return area ? {row: area.row, col: area.col, rows: area.rows, cols: area.cols}
      : {row: Math.floor(cell / this.width), col: cell % this.width, rows: 1, cols: 1};
  }

  /** Nothing is there: a square that is not used, or an empty one no rule names. */
  isBlank(cell: number): boolean {
    return this.grid[cell]?.unused || !this.grid[cell] && !this.uses[cell]?.length && this.start !== cell;
  }

  /** "Hand" or "cell 3". */
  nameOf(cell: number): string {
    return this.grid[cell]?.label?.trim() || `cell ${cell}`;
  }

  // What the board is drawn from: the same object while nothing changed, so it isn't drawn anew at every look
  private drawn: { of: string, labels: Record<number, string>, merges: Record<number, number>, badges: Record<number, string>, unused: number[] } | null = null;

  get view() {
    const of = JSON.stringify(this.grid);
    if (this.drawn?.of === of) return this.drawn;
    const view = {of, labels: {} as Record<number, string>, merges: {} as Record<number, number>, badges: {} as Record<number, string>, unused: [] as number[]};
    for (const [key, cell] of Object.entries(this.grid)) {
      if (!cell) continue;
      const id = Number(key);
      if (cell.label) view.labels[id] = cell.label;
      if (cell.mergeTo != null) view.merges[id] = cell.mergeTo;
      if (cell.unused) view.unused.push(id);
      const parts = [
        cell.layout ? (LAYOUT_CHOICES.find(l => l.value === cell.layout)?.display ?? cell.layout) : null,
        cell.lastCard === 'anywhere' ? 'last card anywhere' : null,
        cell.take === 'any' ? 'any card' : null,
        cell.reorder ? 'reorder' : null,
        cell.outline ? (cell.outline === 'always' ? 'always outlined' : 'no outline') : null,
        cell.shownWhen ? 'at times' : null,
      ].filter(p => p);
      if (parts.length) view.badges[id] = parts.join(' · ');
    }
    return this.drawn = view;
  }

  /**
   * The board fits the screen's height: its cells are 3:4 cards. On a phone on its side that would leave squares too
   * small to touch, so there a square is at least 52px wide and the page scrolls.
   */
  get maxWidth(): string {
    const fits = `(var(--vh100, 100vh) - 270px) * ${(0.75 * (this.width || 1) / (this.height || 1)).toFixed(3)}`;
    return `max(calc(${fits}), ${(this.width || 1) * 52}px)`;
  }

  place(area: Area) {
    return {'grid-row': `${area.row + 1} / span ${area.rows}`, 'grid-column': `${area.col + 1} / span ${area.cols}`};
  }

  // ---------------------------------------------------------------- changes

  /** A change to cells that keeps their numbers: `change` gets each cell to write in. One step of Undo. */
  private write(cells: number[], label: string, change: (cell: GridItem) => void, key: string | null = null) {
    const before = this.history.look(this.form);
    const grid = {...this.grid};
    for (const id of cells) {
      const cell: GridItem = {...grid[id] ?? newCell(id)};
      change(cell);
      if (isPlainCell(cell)) delete grid[id]; else grid[id] = cell;
    }
    this.setGrid(grid);
    this.history.record(this.form, label, before, key);
  }

  private setGrid(grid: Record<number, GridItem>) {
    this.form.setControl('grid', JsonToForm(grid));
    this.changed.emit();
  }

  /** A change that gives cells other numbers: the server makes it, in the whole game. */
  private async change(change: BoardChange): Promise<boolean> {
    if (this.busy) return false;
    this.busy = true;
    try {
      const before = this.history.look(this.form, true);
      const other = change.kind === 'move' ? {cell: change.cell!, to: change.to!} : null;
      const name = other && this.nameOf(other.cell);
      const result = await this.variants.editBoard(this.form, change);
      this.moving = false;
      if (!result) {
        this.note = {text: 'The server could not be reached, so nothing was changed.', problems: [], unsure: []};
        return false;
      }
      if (!result.game) {
        // A cell many rules name gives one line per place: the first few say enough. A single line speaks for itself
        const problems = result.problems ?? [];
        this.note = problems.length === 1 ? {text: `Nothing was changed. ${problems[0]}`, problems: [], unsure: []}
          : {text: 'Nothing was changed, because:', unsure: [], problems: problems.length > 5 ? [...problems.slice(0, 4), `...and ${problems.length - 4} more places like these.`] : problems};
        return false;
      }
      this.changed.emit();
      this.signalr.markGameEdited();
      this.history.record(this.form, result.said, before);
      this.picked = result.selected != null ? [result.selected] : [];
      const took = result.took;
      this.note = {
        text: result.said, problems: [], unsure: result.unsure ?? [],
        instead: other && took != null ? {...other, words: `Use ${name} instead of ${this.nameOf(took)}`} : null,
      };
      return true;
    } finally {
      this.busy = false;
      this.cdr.markForCheck();
    }
  }

  /** After a swap: the first cell takes the place and the name of the other, which goes. */
  async useInstead() {
    const instead = this.note?.instead;
    if (!instead || this.busy) return;
    this.step(true);
    await this.change({kind: 'replace', cell: instead.cell, to: instead.to});
  }

  next(back: boolean) {
    return this.history.next(this.form, back);
  }

  stepTip(back: boolean): string {
    const next = this.next(back);
    const what = back ? 'Undo' : 'Redo';
    return !next ? `Nothing to ${what.toLowerCase()} on this board` : next.refused ?? `${what}: ${next.label}`;
  }

  step(back: boolean) {
    const next = this.next(back);
    if (!next || this.busy) return;
    if (next.refused) {
      this.note = {text: next.refused, problems: [], unsure: []};
      return;
    }
    const label = this.history.go(this.form, back);
    this.changed.emit();
    this.signalr.markGameEdited();
    this.picked = [];
    this.moving = false;
    this.mergeStart = null;
    this.note = {text: `${back ? 'Undone' : 'Done again'}: ${label}`, problems: [], unsure: []};
  }

  @HostListener('document:keydown', ['$event'])
  onKey(event: KeyboardEvent) {
    const target = event.target as HTMLElement | null;
    const writing = !!target?.closest?.('input:not([type=checkbox]), textarea, select, [contenteditable=true], .cdk-overlay-container');
    if (event.key === 'Escape' && (this.drag || this.moving || this.mergeStart !== null || this.picked.length)) {
      if (this.drag) this.drag = null;
      else if (this.moving) this.moving = false;
      else if (this.mergeStart !== null) this.mergeStart = null;
      else if (!writing) this.picked = [];
      return;
    }
    if (writing || !(event.ctrlKey || event.metaKey) || event.altKey) return;
    const key = event.key.toLowerCase();
    if (key !== 'z' && key !== 'y') return;
    event.preventDefault();
    this.step(key === 'z' && !event.shiftKey);
  }

  // ---------------------------------------------------------------- tools

  setTool(tool: BoardTool) {
    this.tool = tool;
    this.mergeStart = null;
    this.moving = false;
    if (tool !== 'select') this.picked = [];
    if (tool === 'paint') this.brush ??= this.seenByOptions[0] ?? null;
  }

  get hint(): string {
    if (this.moving) return `Now click where ${this.nameOf(this.picked[0])} goes.`;
    switch (this.tool) {
      case 'merge': return this.mergeStart === null ? 'Draw over the squares, or click two corners. Click a merged cell to split it.' : 'Now click the opposite corner.';
      case 'label': return 'Click a cell to give it this name (no name: it loses the one it has).';
      case 'layout': return 'Click cells, or draw over them.';
      case 'unused': return 'Click squares, or draw over them. Click one again to use it again.';
      case 'paint': return 'Click cells, or draw over them. A cell without a colour is seen by everyone; clicking it again with the same choice takes the colour off.';
      default: return 'Click a cell to change it. Drag it to move it: when a cell is there, the two change places. Draw over empty squares to pick several.';
    }
  }

  /** A click on a square (or a tap on a phone). */
  onCell(square: number) {
    if (Date.now() - this.dragEnded < 60 || this.busy) return;
    const cell = this.cellAt(square);
    if (this.tool === 'select') {
      if (this.moving) {
        if (cell === this.picked[0]) this.moving = false;
        else this.change({kind: 'move', cell: this.picked[0], to: cell});
        return;
      }
      this.picked = [cell];
      return;
    }
    if (this.tool === 'merge') {
      if (this.mergeStart !== null) {
        const {first, last} = corners(this.mergeStart, square, this.width);
        this.mergeStart = null;
        if (first !== last) this.change({kind: 'merge', first, last});
      } else if (this.areas.areas.has(cell)) this.change({kind: 'split', cell});
      else this.mergeStart = cell;
      return;
    }
    this.beginStroke();
    this.brushOver(cell);
    this.stroke = null;
  }

  private beginStroke() {
    this.stroke = {on: null, done: new Set(), key: `stroke ${++this.strokes}`};
  }

  /** The tool's one thing, done to a cell the pointer went over (each cell once per stroke, all the way the first went). */
  private brushOver(cell: number) {
    const stroke = this.stroke!;
    if (stroke.done.has(cell)) return;
    stroke.done.add(cell);
    switch (this.tool) {
      case 'paint': {
        const option = this.brush;
        if (!option) return;
        stroke.on ??= !this.seenBy(cell, option);
        this.write([cell], 'who sees the cells', c => this.show(c, option, stroke.on!), stroke.key);
        return;
      }
      case 'label': {
        const label = this.labelText.trim();
        this.write([cell], label ? `the name ${label}` : 'a name taken off', c => { if (label) this.use(c).label = label; else delete c.label; }, stroke.key);
        return;
      }
      case 'layout':
        this.write([cell], 'the card layout', c => this.lay(this.use(c), this.layout, this.take, this.reorder, this.lastCard), stroke.key);
        return;
      case 'unused':
        stroke.on ??= !this.grid[cell]?.unused;
        this.setUnused([cell], stroke.on, stroke.key);
    }
  }

  // ---------------------------------------------------------------- the picked cells

  get one(): number | null {
    return this.picked.length === 1 && this.picked[0] < this.width * this.height ? this.cellAt(this.picked[0]) : null;
  }

  get oneArea(): Area | null {
    return this.one === null ? null : this.areaOf(this.one);
  }

  get pickedAreas(): Area[] {
    return this.tool === 'select' ? this.picked.filter(c => c < this.width * this.height).map(c => this.areaOf(this.cellAt(c))) : [];
  }

  /** What all the picked cells say (undefined: they differ). */
  said<T>(of: (cell: GridItem | undefined) => T): T | undefined {
    const values = this.picked.map(c => of(this.grid[c]));
    return values.every(v => v === values[0]) ? values[0] : undefined;
  }

  get pickedLabel(): string { return this.said(c => c?.label ?? '') ?? ''; }
  get pickedLayout(): string { return this.said(c => c?.layout ?? 'pile') ?? ''; }
  get pickedLastCard(): string { return this.said(c => c?.lastCard ?? 'middle') ?? ''; }
  get pickedTake(): string { return this.said(c => c?.take ?? 'top') ?? ''; }
  get pickedReorder(): boolean { return this.said(c => !!c?.reorder) ?? false; }
  get pickedOutline(): string { return this.said(c => c?.outline ?? 'auto') ?? ''; }
  /** Shown while: null where the picked cells differ. */
  get pickedShown(): string | null { return this.said(c => c?.shownWhen ?? '') ?? null; }
  /** "While" was chosen and nothing is written yet, for these cells. */
  private shownFor = '';
  get showsWhile(): boolean { return !!this.pickedShown || this.shownFor === this.picked.join(); }
  get pickedUnused(): boolean { return this.said(c => !!c?.unused) ?? false; }
  pickedSeenBy(option: VisibilityOption): boolean { return this.picked.every(c => this.seenBy(c, option)); }

  get pickedTitle(): string {
    if (this.one === null) return `${this.picked.length} cells picked`;
    if (this.grid[this.one]?.unused) return `Square ${this.one}, not used`;
    return this.grid[this.one]?.label?.trim() ? `${this.nameOf(this.one)}, cell ${this.one}` : `Cell ${this.one}`;
  }

  startTyping() { this.typing++; }

  setLabel(text: string) {
    const label = text.trim();
    this.write(this.picked, label ? `the name ${label}` : 'a name taken off', c => { if (label) this.use(c).label = text.trimStart(); else delete c.label; },
      `name ${this.typing} ${this.picked}`);
  }

  setSeenBy(option: VisibilityOption) {
    const on = !this.pickedSeenBy(option);
    this.write(this.picked, `who sees ${this.pickedName()}`, c => this.show(c, option, on));
  }

  setLayout(change: { layout?: string, take?: string, reorder?: boolean, lastCard?: string }) {
    this.write(this.picked, `the card layout of ${this.pickedName()}`, c => {
      const layout = change.layout ?? c.layout ?? 'pile';
      this.lay(this.use(c), layout, change.take ?? c.take ?? 'top', change.reorder ?? !!c.reorder, change.lastCard ?? c.lastCard ?? 'middle');
    });
  }

  setOutline(outline: string) {
    this.write(this.picked, `the outline of ${this.pickedName()}`, c => { if (outline === 'auto') delete c.outline; else this.use(c).outline = outline; });
  }

  setShows(choice: string) {
    this.shownFor = choice === 'while' ? this.picked.join() : '';
    if (choice === 'always' && this.pickedShown !== '') this.setShownWhen('');
  }

  setShownWhen(formula: string) {
    const when = formula.trim();
    this.write(this.picked, `when ${this.pickedName()} is shown`, c => { if (when) this.use(c).shownWhen = when; else delete c.shownWhen; });
  }

  /** A square that is not used, or is one again. A merged cell comes apart: squares that are not used are never merged. */
  setUnused(cells: number[], on: boolean, key: string | null = null) {
    const squares = on ? cells.flatMap(c => this.squaresOf(this.areaOf(c))) : cells;
    this.write(squares, on ? 'squares not used' : 'squares used again', c => {
      if (on) {
        for (const k of ['label', 'layout', 'lastCard', 'take', 'reorder', 'outline', 'shownWhen', 'mergeTo', 'visibility', 'visibleToTeams'] as const) delete c[k];
        c.visibleTo = [];
        c.unused = true;
      } else delete c.unused;
    }, key);
    if (this.picked.length) this.picked = squares.length > cells.length && this.picked.length === 1 ? [squares[0]] : this.picked;
  }

  setDeck(cell: number) {
    const before = this.history.look(this.form);
    this.form.get('startingPosition')!.setValue(cell);
    this.history.record(this.form, `the deck starts on ${this.nameOf(cell)}`, before);
  }

  /** One square wider, higher or smaller: at the right and at the bottom, on the other side at the board's edge. */
  resizeBy(rows: number, cols: number) {
    const area = this.oneArea;
    if (!area) return;
    const next = {...area, rows: area.rows + rows, cols: area.cols + cols};
    if (next.rows < 1 || next.cols < 1 || next.rows > this.height || next.cols > this.width) return;
    if (next.row + next.rows > this.height) next.row--;
    if (next.col + next.cols > this.width) next.col--;
    this.resizeTo(this.one!, next);
  }

  private resizeTo(cell: number, area: Area) {
    const now = this.areaOf(cell);
    if (now.row === area.row && now.col === area.col && now.rows === area.rows && now.cols === area.cols) return;
    const squares = this.squaresOf(area);
    this.change({kind: 'resize', cell, first: squares[0], last: squares[squares.length - 1]});
  }

  /** "Move": the next click says where. On a phone the board is above: it comes back into view. */
  startMoving() {
    this.moving = !this.moving;
    if (this.moving) this.stage()?.nativeElement.scrollIntoView({block: 'nearest', behavior: 'smooth'});
  }

  split() {
    this.change({kind: 'split', cell: this.one!});
  }

  mergePicked() {
    const squares = this.pickedAreas.flatMap(a => this.squaresOf(a));
    const area = this.around(squares);
    const all = this.squaresOf(area);
    this.change({kind: 'merge', first: all[0], last: all[all.length - 1]});
  }

  line(kind: 'insertRow' | 'insertColumn' | 'removeRow' | 'removeColumn', to: number) {
    this.change({kind, to});
  }

  // ---------------------------------------------------------------- the table's settings (v0.39)

  readonly biggerCardsChoices: { value: 'group' | 'none' | null, display: string }[] = [
    {value: null, display: 'Only you'}, {value: 'group', display: 'You and your group'}, {value: 'none', display: 'None'},
  ];
  readonly bestHeldChoices: { value: 'upright' | 'side' | null, display: string }[] = [
    {value: null, display: 'Any way'}, {value: 'upright', display: 'Upright'}, {value: 'side', display: 'On its side'},
  ];

  /** The table's size settings; every field at its default when the game has none. */
  get board(): BoardSettings {
    return this.form.get('board')?.value ?? {fill: true, biggerCards: null, bestHeld: null};
  }

  /** Changes one table size setting; a game with them all at their defaults stores none (as before v0.39). */
  setBoard(change: Partial<BoardSettings>) {
    this.form.get('board')!.setValue(normalizeBoard({...this.board, ...change}));
  }

  readonly gapSizes = GAP_SIZES;
  readonly mostGap = MOST_GAP;
  readonly usualGap = USUAL_GAP;

  /** v0.61: how far apart the cells stand; the usual gaps when the game says nothing. */
  get gaps(): Gaps {
    return gapsOf(this.board);
  }

  private linesOf: { of: string, lines: Together } | null = null;

  /** v0.61: the lines of this board that stay together when its gaps are small, as the table finds them. */
  private get together(): Together {
    const of = `${this.width} ${this.height} ${JSON.stringify(this.grid)}`;
    if (this.linesOf?.of !== of) {
      const cells: SizedCell[] = [];
      for (let square = 0; square < this.width * this.height; square++) {
        if (this.cellAt(square) !== square || this.grid[square]?.unused) continue;
        const {row, col, rows, cols} = this.areaOf(square);
        cells.push({id: square, layout: this.grid[square]?.layout, area: {row: row + 1, col: col + 1, rows, cols}});
      }
      this.linesOf = {of, lines: staysTogether(cells, this.height, this.width)};
    }
    return this.linesOf.lines;
  }

  /** What the checkbox does, or why it does nothing now. With Fill the table it can always be set, also ahead of smaller gaps. */
  get freeSpaceHint(): string {
    if (!this.board.fill) return 'Hands use the free space: only with Fill the table (a phone always fills the table, so it counts there).';
    if (!hasSmallGaps(this.board)) return 'Hands use the free space: with Medium or bigger gaps nothing changes, because the hands already use that space. It counts for smaller gaps.';
    return this.board.freeSpace === false ? 'Hands use the free space is off: the whole board stays tight in the middle of the table.'
      : 'Hands use the free space: with small gaps, squares that touch stay together, hands and empty squares use the rest of the table.';
  }

  /** Which slider has nothing to pull together on this board: no two places that show one card lie side by side (or above each other). */
  private get looseHint(): string {
    if (!this.board.fill || !usesFreeSpace(this.board)) return '';
    const {width, height} = this.gaps, {cols, rows} = this.together;
    const beside = width < USUAL_GAP && !cols.includes(true), above = height < USUAL_GAP && !rows.includes(true);
    if (!beside && !above) return '';
    const where = beside && above ? 'next to each other' : beside ? 'side by side' : 'above each other';
    return `On this board no two piles lie ${where}, so ${beside && above ? 'small gaps change' : beside ? 'a small Width changes' : 'a small Height changes'} ` +
      'almost nothing while Hands use the free space is on.';
  }

  get gapHint(): string {
    const {width, height} = this.gaps, loose = this.looseHint;
    if (loose) return loose;
    if (!width || !height) {
      return (width ? 'Cells above each other touch' : height ? 'Cells side by side touch' : 'The cells touch and make one board, like a chess board') +
        `. ${this.board.fill && usesFreeSpace(this.board) ? 'Piles' : 'Hands, piles'} and buttons beside them do too: leave a line of squares free between them and the board.`;
    }
    return standsClose(height) ? 'This close there is no line for a name: a cell shows its name while it is empty.'
      : 'For the whole board. On a small screen the gaps get smaller with the cells.';
  }

  layoutHint(layout: string): string {
    return LAYOUT_CHOICES.find(l => l.value === layout)?.description ?? '';
  }

  lastCardHint(lastCard: string): string {
    return LAST_CARD_CHOICES.find(c => c.value === lastCard)?.description ?? '';
  }

  /** v0.50: a Pile shows only its top card, so "Any card" makes no sense for it: choosing Pile goes back to the top card. */
  chooseLayout(layout: string) {
    this.layout = layout;
    if (layout === 'pile') this.take = 'top';
  }

  // ---------------------------------------------------------------- dragging

  down(event: PointerEvent) {
    if (event.button !== 0 || this.busy) return;
    const square = this.squareUnder(event);
    const corner = (event.target as HTMLElement).dataset?.['corner'];
    const onPicked = !!(event.target as HTMLElement).closest?.('.frame');
    // A finger scrolls the page: it drags only a cell that is picked already
    if (square === null || event.pointerType === 'touch' && !onPicked) return;
    const cell = this.cellAt(square), area = this.areaOf(cell);
    const drag: Drag = {
      how: 'brush', from: square, row: Math.floor(square / this.width) - area.row, col: square % this.width - area.col,
      x: event.clientX, y: event.clientY, pointer: event.pointerId, began: false, at: square,
    };
    if (this.tool === 'merge') drag.how = 'merge';
    else if (this.tool === 'select') {
      if (this.moving) return;
      if (corner && this.one !== null) {
        const a = this.areaOf(this.one);
        drag.how = 'size';
        // The corner across from it stays where it is
        drag.from = (corner.includes('t') ? a.row + a.rows - 1 : a.row) * this.width + (corner.includes('l') ? a.col + a.cols - 1 : a.col);
      } else if (this.isBlank(cell)) drag.how = 'pick';
      else [drag.how, drag.from] = ['move', cell];
    }
    this.drag = drag;
  }

  move(event: PointerEvent) {
    const drag = this.drag;
    if (!drag || event.pointerId !== drag.pointer) return;
    if (!drag.began) {
      if (Math.hypot(event.clientX - drag.x, event.clientY - drag.y) < 6) return;
      drag.began = true;
      this.note = null;
      this.stage()?.nativeElement.setPointerCapture?.(drag.pointer);
      if (drag.how === 'brush') {
        this.beginStroke();
        this.brushOver(this.cellAt(drag.from));
      } else if (drag.how === 'move') this.picked = [drag.from];
      else if (drag.how === 'pick' || drag.how === 'merge') this.picked = [];
    }
    const square = this.squareUnder(event, true)!;
    drag.at = square;
    if (drag.how === 'brush') this.brushOver(this.cellAt(square));
  }

  up(event: PointerEvent) {
    const drag = this.drag;
    if (!drag || event.pointerId !== drag.pointer) return;
    const area = this.ghost;
    this.drag = null;
    this.stroke = null;
    if (!drag.began) return;
    this.dragEnded = Date.now();
    if (drag.how === 'brush' || !area) return;
    const squares = this.squaresOf(area);
    if (drag.how === 'move') {
      if (squares[0] !== drag.from) this.change({kind: 'move', cell: drag.from, to: squares[0]});
    } else if (drag.how === 'size') this.resizeTo(this.one!, area);
    else if (drag.how === 'merge') {
      if (squares.length > 1) this.change({kind: 'merge', first: squares[0], last: squares[squares.length - 1]});
    } else this.picked = [...new Set(squares.map(s => this.cellAt(s)))];
  }

  cancel() {
    this.drag = null;
    this.stroke = null;
  }

  /** Where the drag would put things if it ended now. */
  get ghost(): Area | null {
    const drag = this.drag;
    if (!drag?.began || drag.how === 'brush') return null;
    if (drag.how !== 'move') return drag.how === 'pick' ? this.around([drag.from, drag.at]) : this.whole(this.around([drag.from, drag.at]), drag.how === 'size' ? this.one : null);
    const area = this.areaOf(drag.from);
    const row = Math.floor(drag.at / this.width) - drag.row, col = drag.at % this.width - drag.col;
    return {...area, row: Math.max(0, Math.min(row, this.height - area.rows)), col: Math.max(0, Math.min(col, this.width - area.cols))};
  }

  /** "Hand and Pile change places", while dragging. */
  get dragWords(): string {
    const drag = this.drag, ghost = this.ghost;
    if (!drag || !ghost) return '';
    const there = [...new Set(this.squaresOf(ghost).map(s => this.cellAt(s)))].filter(c => !this.isBlank(c) && !(drag.how === 'move' && c === drag.from) && !(drag.how === 'size' && c === this.one));
    const names = there.map(c => this.nameOf(c)).join(' and ');
    if (drag.how === 'move') {
      const name = this.nameOf(drag.from);
      return !there.length ? `Move ${name} here` : there.length === 1 ? `${name} and ${names} change places` : `${name} changes places with what is there`;
    }
    const size = `${ghost.cols} wide, ${ghost.rows} high`;
    return drag.how === 'pick' || !names ? size : drag.how === 'size' ? `${size}, with ${names} in it` : `${size}: ${names}`;
  }

  private squareUnder(event: PointerEvent, nearest = false): number | null {
    const box = this.stage()?.nativeElement.querySelector('.grid-container')?.getBoundingClientRect();
    if (!box) return null;
    let col = Math.floor((event.clientX - box.left) / box.width * this.width);
    let row = Math.floor((event.clientY - box.top) / box.height * this.height);
    if (nearest) [row, col] = [Math.max(0, Math.min(row, this.height - 1)), Math.max(0, Math.min(col, this.width - 1))];
    return row < 0 || col < 0 || row >= this.height || col >= this.width ? null : row * this.width + col;
  }

  // ---------------------------------------------------------------- small helpers

  squaresOf(area: Area): number[] {
    const squares: number[] = [];
    for (let r = area.row; r < area.row + area.rows; r++) for (let c = area.col; c < area.col + area.cols; c++) squares.push(r * this.width + c);
    return squares;
  }

  /** A cell that is only half inside comes in whole (BoardEdit does the same). `but`: the cell that changes its size. */
  private whole(area: Area, but: number | null): Area {
    for (;;) {
      const squares = this.squaresOf(area);
      const next = this.around([...squares, ...squares.map(s => this.cellAt(s)).filter(c => c !== but).flatMap(c => this.squaresOf(this.areaOf(c)))]);
      if (next.rows === area.rows && next.cols === area.cols) return area;
      area = next;
    }
  }

  private around(squares: number[]): Area {
    const rows = squares.map(s => Math.floor(s / this.width)), cols = squares.map(s => s % this.width);
    const [row, col] = [Math.min(...rows), Math.min(...cols)];
    return {row, col, rows: Math.max(...rows) - row + 1, cols: Math.max(...cols) - col + 1};
  }

  private pickedName(): string {
    return this.one === null ? 'the cells' : this.nameOf(this.one);
  }

  /** The cell, used by the game from now on. */
  private use(cell: GridItem): GridItem {
    if (cell.unused) {
      delete cell.unused;
      delete cell.visibility;
      cell.visibleTo = [];
      cell.visibleToTeams = [];
    }
    return cell;
  }

  private lay(cell: GridItem, layout: string, take: string, reorder: boolean, lastCard: string) {
    const pile = layout === 'pile';
    if (pile) delete cell.layout; else cell.layout = layout;
    if (lastCard === 'anywhere' && layout === 'scatter') cell.lastCard = lastCard; else delete cell.lastCard;
    if (take === 'top' || pile) delete cell.take; else cell.take = take;
    if (reorder && !pile) cell.reorder = true; else delete cell.reorder;
  }

  private teamOf(option: VisibilityOption): number | null {
    return typeof option.value === 'string' && option.value.startsWith('team:') ? Number(option.value.slice(5)) : null;
  }

  seenBy(id: number, option: VisibilityOption): boolean {
    const cell = this.grid[id];
    if (!cell || cell.unused) return false;
    const team = this.teamOf(option);
    if (team !== null) return cell.visibility === VisibilityEnum.Specific && !!cell.visibleToTeams?.includes(team);
    if ((option.value as number) < 0) return cell.visibility === VisibilityEnum.Specific && !!cell.visibleTo?.includes(option.value as number);
    return cell.visibility === option.value;
  }

  /**
   * Who sees a cell, one choice put on or taken off. A cell without a colour is seen by everyone.
   * - All Players / No Players: that and nothing else;
   * - a player or a team: added to or taken from the ones who see it (a player put on a cell painted All Players is
   *   taken out of everyone, as before); without the last one the colour goes.
   */
  private show(cell: GridItem, option: VisibilityOption, on: boolean) {
    this.use(cell);
    const team = this.teamOf(option);
    const player = team === null && (option.value as number) < 0 ? option.value as number : null;
    const specific = cell.visibility === VisibilityEnum.Specific;
    let players = specific ? [...cell.visibleTo ?? []] : [];
    let teams = specific ? [...cell.visibleToTeams ?? []] : [];
    const put = (list: number[], id: number) => on ? [...list.filter(x => x !== id), id] : list.filter(x => x !== id);
    let now: VisibilityEnum | null = on ? option.value as VisibilityEnum : null;
    if (team !== null) teams = put(teams, team);
    else if (player !== null) players = cell.visibility === VisibilityEnum.All ? this.playerIds.filter(id => id !== player) : put(players, player);
    if (team !== null || player !== null) now = players.length || teams.length ? VisibilityEnum.Specific : null;
    if (now === null) delete cell.visibility; else cell.visibility = now;
    cell.visibleTo = now === VisibilityEnum.Specific ? players : [];
    cell.visibleToTeams = now === VisibilityEnum.Specific ? teams : [];
  }
}
