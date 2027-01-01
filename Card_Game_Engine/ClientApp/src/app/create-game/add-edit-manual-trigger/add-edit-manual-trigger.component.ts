import {EachRowComponent} from '../../_reusable-components/each-row/each-row.component';
import {SelectSearchDirective} from '../../shared/directives/select-search.directive';
import {rowTableMark} from '../../shared/functions/row-table';
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {Component, ElementRef, OnInit, afterNextRender, inject, DestroyRef, signal, viewChild} from '@angular/core';
import {debounceTime, startWith} from "rxjs";
import {GameCheckService} from "../../shared/services/game-check.service";
import {MissingNameService} from "../../shared/services/missing-name.service";
import {
  ActionStartEnum,
  ButtonBotsPressEnum,
  ButtonWhenUnavailableEnum,
  MAX_MANUAL_TRIGGERS
} from "../namespace/classes/manual-trigger";
import {VariableDefinition, VariableScopeEnum, VariableTypeEnum} from "../namespace/classes/variable";
import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {
  MatCell,
  MatCellDef,
  MatColumnDef,
  MatHeaderCell,
  MatHeaderCellDef,
  MatHeaderRow,
  MatHeaderRowDef,
  MatRow,
  MatRowDef,
  MatTable
} from "@angular/material/table";
import {MatFormField, MatHint, MatLabel, MatSuffix} from "@angular/material/form-field";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatInput} from "@angular/material/input";
import {VisibilityEnum} from "../namespace/enums/visibility.enum";
import {MatOptgroup, MatOption, MatSelect} from "@angular/material/select";
import {visibilityOptions} from '../namespace/constants/visibility-options';
import {MatIcon} from "@angular/material/icon";
import {MAT_DIALOG_DATA, MatDialog, MatDialogRef} from "@angular/material/dialog";
import {MatCheckbox} from "@angular/material/checkbox";
import {CsvToIntSet, validateForm} from "../../shared/functions/global";
import {ManualTrigger} from "../namespace/classes/manual-trigger";
import {Player} from "../namespace/classes/player";
import {SignalRService} from "../../shared/services/signalr.service";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";
import {FormulaSwitchComponent} from "../../shared/components/formula-switch/formula-switch.component";
import {listParts, pickedAsWritten, writtenAsPicked} from "../../shared/functions/pick-or-formula";
import {
  PositionsSelectorModalComponent
} from "../../_reusable-components/parameter/positions-selector-modal/positions-selector-modal.component";
import {compactActionFields} from "../import-rules/game-json";
import {DraftPage, indexOfThing, unchangedSince} from "../namespace/classes/draft-page";
import {blankButton, NAME_CREATORS} from "../namespace/classes/name-creators";
import {MadeForYouComponent} from "../../shared/components/made-for-you/made-for-you.component";
import {ActionKeysComponent, keyGroup} from "./action-keys/action-keys.component";

export interface Data {
  manualTriggers: ManualTrigger[];
  players: Player  [];
  /** All the game's variables (card ones too, so a new variable gets a free id). */
  variables?: VariableDefinition[];
}

/** What the page closes with: the actions, and the Cards and Cell variables made for picks on it. */
export interface ManualTriggersResult {
  manualTriggers: ManualTrigger[];
  newVariables: VariableDefinition[];
}

/** The two "New..." entries of a pick's Name list. */
const NEW_CARDS = 'new-cards';
const NEW_CELL = 'new-cell';
import {UsedInComponent} from "../../shared/components/used-in/used-in.component";
import {NameUsesService} from "../../shared/services/name-uses.service";
import {GoToNameDirective} from "../../shared/directives/go-to-name.directive";
import {MatTooltip} from "@angular/material/tooltip";
import {NamedThing} from "../../shared/services/game-variants.service";

import {VariableNameComponent} from "../../shared/components/variable-name/variable-name.component";
import {BuilderFeaturesService} from "../features/builder-features.service";
import {WholeTextDirective} from "../../shared/directives/whole-text.directive";
@Component({
  selector: 'app-add-edit-button',
  imports: [WholeTextDirective, SelectSearchDirective, UsedInComponent, VariableNameComponent, FormulaInkDirective, FormulaSwitchComponent, GoToNameDirective, MatTooltip, EachRowComponent, MadeForYouComponent, ActionKeysComponent,
    MatTable,
    ReactiveFormsModule,
    MatFormField,
    MatCell,
    MatHeaderCell,
    MatColumnDef,
    MatHeaderCellDef,
    MatCellDef,
    MatHeaderRowDef,
    MatRowDef,
    MatButton,
    MatHeaderRow,
    MatRow,
    MatInput,
    MatLabel,
    MatHint,
    MatSuffix,
    MatSelect,
    MatOption,
    MatOptgroup,
    MatIcon,
    MatIconButton,
    DialogHeaderComponent,
    MatCheckbox,
  ],
  templateUrl: './add-edit-manual-trigger.component.html',
  styleUrl: './add-edit-manual-trigger.component.scss'
})
export class AddEditManualTriggerComponent implements OnInit, DraftPage {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  data = inject<Data>(MAT_DIALOG_DATA);
  private fb = inject(FormBuilder);
  private dialogRef = inject<MatDialogRef<AddEditManualTriggerComponent>>(MatDialogRef);
  private signalrService = inject(SignalRService);
  private dialog = inject(MatDialog);
  private uses = inject(NameUsesService);
  readonly features = inject(BuilderFeaturesService);

  /** The variable a pick fills, as the game knows it (v0.48): where its ↗ and a middle click go. */
  pickedVariable(pick: AbstractControl): NamedThing | undefined {
    const id = Number(pick.get('variable')?.value);
    return Number.isInteger(id) && id > 0 ? this.uses.find({kind: 'variable', id}) : undefined;
  }

  /** The first player (or side) a button is shown to, as the game knows it: where its ↗ goes. */
  visibleThing(row: AbstractControl): NamedThing | undefined {
    const picked = row.get('visibleTo')?.value;
    const first = Array.isArray(picked) ? picked[0] : picked;
    if (first == null || first === '') return undefined;
    if (typeof first === 'number' || /^-?\d+$/.test(String(first))) {
      const player = this.players.find(p => String(p.id) === String(first));
      return player ? this.uses.find({kind: 'player', name: player.role ?? String(player.id)}) : undefined;
    }
    const name = String(first).replace(/^\[|\]$/g, '');
    return this.uses.find({kind: 'player', name}) ?? this.uses.find({kind: 'team', name});
  }

  goToPicked(event: Event, thing: NamedThing) {
    event.preventDefault();
    event.stopPropagation();
    this.uses.goToDefinition(thing);
  }

  /**
   * v0.62: how wide the page is without the table, which can be wider than the window: what stands under an action (picks, keys)
   * keeps to it, so a narrow window shows it whole.
   */
  private readonly room = viewChild.required<ElementRef<HTMLElement>>('room');

  constructor() {
    afterNextRender(() => {
      const page = this.room().nativeElement;
      const watch = new ResizeObserver(() => page.style.setProperty('--room', page.clientWidth + 'px'));
      watch.observe(page);
      this.destroyRef.onDestroy(() => watch.disconnect());
    });
  }

  form: FormGroup;
  readonly maxTriggers = MAX_MANUAL_TRIGGERS;
  readonly whenUnavailable = ButtonWhenUnavailableEnum;
  readonly botsPress = ButtonBotsPressEnum;
  readonly startsWith = ActionStartEnum;
  readonly variableTypes = VariableTypeEnum;
  readonly newCards = NEW_CARDS;
  readonly newCell = NEW_CELL;
  /** The game's variables, with the ones made on this page (they join the game on Apply). */
  variables: VariableDefinition[] = [];
  /** The Cards and Cell variables made on this page. */
  private newVariables: VariableDefinition[] = [];
  /** A pick whose Name is being typed for a new variable, and which type it gets. */
  naming: { pick: AbstractControl, type: VariableTypeEnum, error: string | null } | null = null;
  /** Each pick's variable before its Name list was opened on a "New..." entry, to go back to. */
  private lastVariable = new WeakMap<AbstractControl, number | null>();
  displayedColumns: string[] = ['name', 'description', 'visibleTo', 'availableWhen', 'actions'];
  /** The full-width row under each action, with what it asks for. */
  readonly detailColumns: string[] = ['picks'];
  dataSource = []
  visibilityOptions = visibilityOptions.filter(option => option.value !== VisibilityEnum.None)
  players: Player[] = [];

  get manualTriggersArray() {
    return this.form.get('manualTriggers') as FormArray;
  }

  ngOnInit() {
    this.variables = [...(this.data.variables ?? [])];
    this.listenToPlayers()
    this.createForm();
    this.form.valueChanges.pipe(startWith(null), debounceTime(500), takeUntilDestroyed(this.destroyRef)).subscribe(() => this.checkKeys());
  }

  // ---- v0.62: what the engine's checks say about the keys, in place

  private checker = inject(GameCheckService);
  private names = inject(MissingNameService);
  /** By the action's place on the page, asked again a moment after each change. */
  readonly keyFindings = signal<string[][]>([]);
  private asked = 0;

  private async checkKeys() {
    const now = ++this.asked, found: string[][] = [];
    const game = this.manualTriggersArray.controls.some(action => action.get('keys')!.value.length > 0) && this.names.host?.game();
    for (const {at, message, safe} of game ? await this.checker.check(game) : []) {
      const action = /^\/manualTriggers\/(\d+)\/keys/.exec(at ?? '');
      // (which action it is needn't be said here)
      if (action && !safe) (found[Number(action[1])] ??= []).push(message.replace(/^Player action ".*?", key /, 'Key '));
    }
    if (now === this.asked) this.keyFindings.set(found); // (else changed again meanwhile: a newer answer is on its way)
  }

  listenToPlayers() {
    this.signalrService.Players$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(players => {
      this.players = players;
    });
  }
  createForm() {
    this.form = this.fb.group({
      manualTriggers: this.fb.array([]),
    });
    this.data.manualTriggers.forEach(t => this.manualTriggersArray.push(this.createActionGroup(t), {emitEvent: false}));
    if (this.manualTriggersArray.length === 0) {
      this.addManualTrigger();
    }
    this.dataSource = [...this.manualTriggersArray.controls]
  }

  /**
   * One action's form. Fields this page doesn't edit (from older or hand-written games) are kept as they are, like
   * before; the player-action ones get their defaults, and a pick's cells are edited as text ("8, 9").
   * New and duplicated actions need an id and a name (loaded ones are taken as they come, as before).
   */
  private createActionGroup(t: any, required = false): FormGroup {
    const {startsWith, picks, readyWhen, alwaysConfirm, keys, hideKeys, ...rest} = t ?? {};
    const group: Record<string, any> = {};
    Object.keys(rest).forEach(key => group[key] = [rest[key]]);
    Object.assign(group, {
      id: [rest.id, required ? Validators.required : []],
      name: [rest.name ?? null, required ? Validators.required : []],
      description: [rest.description ?? null],
      visibleTo: [[...(rest.visibleTo || [])]],
      availableWhen: [rest.availableWhen ?? ''],
      shownWhen: [rest.shownWhen ?? ''],
      whenUnavailable: [rest.whenUnavailable ?? ButtonWhenUnavailableEnum.GreyOut],
      botsPress: [rest.botsPress ?? ButtonBotsPressEnum.AnyTime],
      startsWith: [Number(startsWith) || ActionStartEnum.Button],
      picks: this.fb.array((Array.isArray(picks) ? picks : []).map(p => this.createPickGroup(p))),
      readyWhen: [readyWhen ?? ''],
      alwaysConfirm: [alwaysConfirm === true],
      keys: this.fb.array((Array.isArray(keys) ? keys : []).map(key => keyGroup(this.fb, key))),
      showKeys: [hideKeys !== true],
    });
    return this.fb.group(group);
  }

  // ---- v0.50 (PO finding 23): Visible to picked, or written as a formula (row.Player, game.Turn)

  /** Switched by hand (true: a formula field); unset, it shows as a formula when it holds one. */
  private readonly visibleModes = new WeakMap<AbstractControl, boolean>();
  /** The formula field's text as typed, so a comma being typed is kept until the next part. */
  private readonly visibleDrafts = new WeakMap<AbstractControl, string>();

  private get playerPicks() {
    return this.players.map(p => ({value: p.id, display: p.role ?? String(p.id)}));
  }

  writesVisible(row: AbstractControl): boolean {
    return this.visibleModes.get(row) ?? this.textEntries(row.get('visibleTo')?.value).length > 0;
  }

  visibleWritten(row: AbstractControl): string {
    return this.visibleDrafts.get(row)
      ?? pickedAsWritten(listParts(row.get('visibleTo')?.value ?? []), this.playerPicks);
  }

  writeVisible(row: AbstractControl, text: string) {
    this.visibleDrafts.set(row, text);
    // An id stays a number; any other part (Player_1, me, row.Player) is kept as written
    row.get('visibleTo')?.setValue(listParts(text).map(p => /^\d+$/.test(p) ? Number(p) : p));
  }

  switchVisible(row: AbstractControl) {
    const toFormula = !this.writesVisible(row);
    // Back to the list: names it has become its picks again; a formula part stays, shown as its own text
    if (!toFormula) row.get('visibleTo')?.setValue(writtenAsPicked(row.get('visibleTo')?.value ?? [], this.playerPicks));
    this.visibleDrafts.delete(row);
    this.visibleModes.set(row, toFormula);
  }

  /** The entries of a list that are text such as "me.Hand" (kept as written, shown as their own text). */
  textEntries(list: any): string[] {
    return (Array.isArray(list) ? list : []).filter((v: any) => typeof v === 'string');
  }

  /** A pick's "from" text as a list: whole numbers as numbers, anything else (such as "me.Hand") as written. */
  private parseFrom(text: string): (number | string)[] {
    const out: (number | string)[] = [];
    // (a comma inside ( ) belongs to a formula, e.g. "max(me.Hand, 3)")
    const parts: string[] = [];
    let depth = 0, start = 0;
    for (let i = 0; i < text.length; i++) {
      const c = text[i];
      if (c === '(') depth++;
      else if (c === ')') depth--;
      else if (c === ',' && depth <= 0) {
        parts.push(text.slice(start, i));
        start = i + 1;
      }
    }
    parts.push(text.slice(start));
    for (const part of parts.map(t => t.trim()).filter(t => t)) {
      if (!isNaN(Number(part))) {
        if (Number.isInteger(Number(part)) && !out.includes(Number(part))) out.push(Number(part));
      } else if (!out.includes(part)) {
        out.push(part);
      }
    }
    return out;
  }

  private createPickGroup(p: any = {}): FormGroup {
    // A pick from an older game (with "what", no variable) has no variable: the page asks for its name.
    const variable = p.variable === null || p.variable === undefined || p.variable === '' || isNaN(Number(p.variable))
      ? null : Number(p.variable);
    const group = this.fb.group({
      variable: [variable],
      from: [(Array.isArray(p.from) ? p.from : []).join(', ')],
      which: [p.which ?? ''],
      min: [p.min ?? 1],
      max: [p.max ?? 1],
      prompt: [p.prompt ?? ''],
      reason: [p.reason ?? ''],
      glow: [p.glow !== false],
    });
    this.lastVariable.set(group, variable);
    return group;
  }

  /** The Cards variables, then the Cell variables, for a pick's Name list. */
  get cardsVariables(): VariableDefinition[] {
    return this.variables.filter(v => Number(v.type) === VariableTypeEnum.Cards);
  }

  get cellVariables(): VariableDefinition[] {
    return this.variables.filter(v => Number(v.type) === VariableTypeEnum.Cell);
  }

  /** The variable a pick fills (undefined: none, or one that no longer exists). */
  pickVariable(pick: AbstractControl): VariableDefinition | undefined {
    const id = pick.get('variable').value;
    if (id === null || id === undefined) return undefined;
    return this.variables.find(v => String(v.id) === String(id));
  }

  /** A pick is a cards pick unless its variable is a Cell variable (a pick without a variable shows its counts). */
  isCellPick(pick: AbstractControl): boolean {
    return Number(this.pickVariable(pick)?.type) === VariableTypeEnum.Cell;
  }

  /** What is wrong with a pick's variable, said under the pick (null: nothing). */
  pickVariableWarning(action: AbstractControl, pick: AbstractControl): string | null {
    const variable = this.pickVariable(pick);
    if (!variable) return 'Give this pick a name: the rules read it by that name.';
    if (Number(variable.type) !== VariableTypeEnum.Cards && Number(variable.type) !== VariableTypeEnum.Cell)
      return `${variable.name} is not a Cards or Cell variable: choose another name.`;
    const same = this.pickGroups(action).filter(p => String(p.get('variable').value) === String(variable.id));
    if (same.length > 1) return `Two picks of this action fill ${variable.name}: give each pick its own name.`;
    return null;
  }

  /** The name of the first pick of this type in an action, for hints (else a usual name). */
  exampleName(action: AbstractControl, type: VariableTypeEnum): string {
    const found = this.pickGroups(action).map(p => this.pickVariable(p)).find(v => Number(v?.type) === type);
    return found?.name || (type === VariableTypeEnum.Cell ? 'Pile' : 'Played');
  }

  /** The Which hint: a condition comparing the card being clicked with the action's first cards pick. */
  whichTitle(action: AbstractControl): string {
    const played = this.exampleName(action, VariableTypeEnum.Cards);
    return `A condition for each card (or cell). here = the one being clicked, e.g. this.Suit = game.${played}.first.Suit`;
  }

  promptTitle(action: AbstractControl): string {
    const played = this.exampleName(action, VariableTypeEnum.Cards);
    return `What the player reads while this pick is open. {formulas} are filled in, e.g. Pick cards that add up to {game.${played}.first.Rank}`;
  }

  /** A pick's Name list changed: a "New..." entry asks for the name right there; anything else is kept. */
  onPickVariableChange(pick: AbstractControl, value: any) {
    if (value === NEW_CARDS || value === NEW_CELL) {
      pick.get('variable').setValue(this.lastVariable.get(pick) ?? null);
      this.naming = {pick, type: value === NEW_CARDS ? VariableTypeEnum.Cards : VariableTypeEnum.Cell, error: null};
      return;
    }
    this.lastVariable.set(pick, value);
    if (this.naming?.pick === pick) this.naming = null;
  }

  /**
   * Makes the variable a pick fills from the name typed: a Cards or Cell variable for the whole game, hidden from
   * players (it joins the game's variables on Apply). A name the game already has picks that variable when it is a
   * Cards or Cell variable, and is refused otherwise: never two variables with one name.
   */
  createPickVariable(name: string) {
    const naming = this.naming;
    if (!naming) return;
    const trimmed = (name ?? '').trim();
    if (!trimmed) {
      naming.error = 'Type a name first.';
      return;
    }
    const existing = this.variables.find(v => (v.name ?? '').trim().toLowerCase() === trimmed.toLowerCase());
    if (existing) {
      if (Number(existing.type) !== VariableTypeEnum.Cards && Number(existing.type) !== VariableTypeEnum.Cell) {
        naming.error = `The game already has a variable called ${existing.name}: choose another name.`;
        return;
      }
      this.selectPickVariable(naming.pick, existing.id);
      return;
    }
    // v0.49, one name, one thing: nor a name a table, a column, a function or Rank, Suit, Color has
    const taken = this.uses.nameTakenBy(trimmed, '/variables/-', game => game.variables = this.variables);
    if (taken) {
      naming.error = taken;
      return;
    }
    const ids = this.variables.map(v => Number(v.id)).filter(id => Number.isFinite(id));
    const id = Math.max(0, ...ids) + 1;
    const variable: VariableDefinition = {
      id, name: trimmed, type: naming.type, scope: VariableScopeEnum.Game, initialValue: '', options: [],
      // Nobody sees it: only the rules use it
      visibility: {audiences: [], playerIds: [], teamIds: []},
    };
    this.variables = [...this.variables, variable];
    this.newVariables.push(variable);
    this.selectPickVariable(naming.pick, id);
  }

  /** The new-name state of this pick (null: its Name list shows). */
  namingFor(pick: AbstractControl) {
    return this.naming?.pick === pick ? this.naming : null;
  }

  cancelNaming() {
    this.naming = null;
  }

  private selectPickVariable(pick: AbstractControl, id: number) {
    pick.get('variable').setValue(id);
    this.lastVariable.set(pick, id);
    this.naming = null;
  }

  addManualTrigger() {
    const length = this.manualTriggersArray.length;
    const firstId = this.players[0]?.id ?? this.data.players?.[0]?.id;
    // (the same blank an action made where its name is typed starts from, v0.49; a new one is named here)
    const blank = blankButton(null as any, firstId ?? null);
    this.manualTriggersArray.push(this.createActionGroup({...blank, id: -(length + 1)}, true));
    this.dataSource = [...this.manualTriggersArray.controls];
  }

  // ---- v0.49: the page's draft for things made where their name is typed

  draftGame(game: any) {
    const used = new Set(this.manualTriggersArray.controls
      .flatMap(action => this.pickGroups(action).map(p => String(p.get('variable').value))));
    game.manualTriggers = this.manualTriggersArray.value.map((value: any) => this.actionValue(value));
    game.variables = [...(game.variables ?? []), ...this.newVariables.filter(v => used.has(String(v.id)))];
  }

  addDraft(kind: string, item: any): string | null {
    if (kind !== 'button') return null;
    this.manualTriggersArray.push(this.createActionGroup(item, true));
    this.dataSource = [...this.manualTriggersArray.controls];
    return 'button:' + (this.manualTriggersArray.length - 1);
  }

  removeDraft(kind: string, item: any): boolean {
    if (kind !== 'button') return false;
    const index = indexOfThing(this.manualTriggersArray.value, item);
    if (index < 0 || !unchangedSince(this.actionValue(this.manualTriggersArray.at(index).value), item, NAME_CREATORS['button'].essence!)) return false;
    this.manualTriggersArray.removeAt(index);
    this.dataSource = [...this.manualTriggersArray.controls];
    return true;
  }

  removeManualTrigger(index: number) {
    const button = this.manualTriggersArray.at(index).value;
    if (!this.uses.confirmRemove({kind: 'button', id: button.id}, `"${button.name}"`)) return;
    this.manualTriggersArray.removeAt(index);
    this.dataSource = [...this.manualTriggersArray.controls];
  }

  duplicateManualTrigger(index: number) {
    const copy = this.actionValue(this.manualTriggersArray.at(index).value);
    const newTrigger = this.createActionGroup({...copy, id: -(this.manualTriggersArray.length + 1)}, true);
    this.manualTriggersArray.insert(index + 1, newTrigger);
    this.dataSource = [...this.manualTriggersArray.controls];
  }

  picksOf(action: AbstractControl): FormArray<any> {
    return action.get('picks') as FormArray<any>;
  }

  pickGroups(action: AbstractControl): FormGroup[] {
    return this.picksOf(action).controls as FormGroup[];
  }

  /** A click or double click starts by picking a card (a click also a cell, v0.61), so such an action gets its first pick if it has none. */
  onStartsWithChange(action: AbstractControl, start: ActionStartEnum) {
    if (start !== ActionStartEnum.Button && this.picksOf(action).length === 0) this.addPick(action);
  }

  addPick(action: AbstractControl) {
    this.picksOf(action).push(this.createPickGroup());
  }

  removePick(action: AbstractControl, index: number) {
    if (this.naming?.pick === this.picksOf(action).at(index)) this.naming = null;
    this.picksOf(action).removeAt(index);
  }

  /** Moves a pick up or down: the player is asked for the picks in this order (formulas read them by name). */
  movePick(action: AbstractControl, index: number, step: number) {
    const picks = this.picksOf(action);
    const to = index + step;
    if (to < 0 || to >= picks.length) return;
    const pick = picks.at(index);
    picks.removeAt(index);
    picks.insert(to, pick);
  }

  /** A click picks a card or a cell first, a double click a card: pick 1 must fit (the game check says so too). */
  startNeedsCards(action: AbstractControl): string | null {
    const start = action.get('startsWith').value;
    if (start === ActionStartEnum.Button) return null;
    const how = start === ActionStartEnum.DoubleClick ? 'A double click' : 'A click';
    const picks = this.picksOf(action);
    if (picks.length === 0) return `${how} on a card needs pick 1 to be cards.`;
    if (start === ActionStartEnum.DoubleClick && this.isCellPick(picks.at(0))) return `${how} on a card picks that card first: give pick 1 a Cards name.`;
    return null;
  }

  /** Opens the board to choose the cells of a box (where a pick is from, what a key taps); choosing replaces the text. */
  openCells(from: AbstractControl, event: Event) {
    event.preventDefault();
    event.stopPropagation();
    this.dialog.open(PositionsSelectorModalComponent, {
      data: {positions: CsvToIntSet(String(from.value ?? ''))}
    }).afterClosed().subscribe((cells?: string) => {
      if (cells === undefined || cells === null) return;
      // The parts that are worked out ("me.Hand") can't be shown on the board: they stay, in front
      const written = this.parseFrom(String(from.value ?? '')).filter(part => typeof part === 'string');
      from.setValue([...written, ...cells.split(',').filter(c => c !== '')].join(', '));
    });
  }

  /**
   * What the page gives back for one action: everything it had, the player-action fields only when they say
   * something (see compactActionFields), and a pick's cells as numbers.
   */
  private actionValue(value: any): any {
    const {startsWith, picks, readyWhen, alwaysConfirm, keys, showKeys, ...rest} = value;
    const button = Number(startsWith) === ActionStartEnum.Button;
    const action = {
      startsWith, readyWhen, alwaysConfirm, hideKeys: !showKeys && !button,
      // (a button is pressed: its key taps nothing)
      keys: (keys ?? []).map((k: any) => ({key: k.key, taps: button ? [] : listParts(k.taps)})),
      picks: (picks ?? []).map((p: any) => ({...p, from: this.parseFrom(String(p.from ?? ''))})),
    };
    return {...rest, ...compactActionFields(action, this.variables)};
  }

  onSubmit() {
    if (!validateForm(this.form)) {
      return;
    }
    // Only the new variables some pick still uses join the game
    const used = new Set(this.manualTriggersArray.controls
      .flatMap(action => this.pickGroups(action).map(p => String(p.get('variable').value))));
    const result: ManualTriggersResult = {
      manualTriggers: this.manualTriggersArray.value.map((value: any) => this.actionValue(value)),
      newVariables: this.newVariables.filter(v => used.has(String(v.id))),
    };
    this.dialogRef.close(result);
  }

  getPlayer(id: number): Player | undefined {
    return this.data.players.find(player => player.id === id);
  }

}
