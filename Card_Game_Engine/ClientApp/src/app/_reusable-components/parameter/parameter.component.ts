import {HandedOutService} from '../../shared/places/handed-out.service';
import {LookPickComponent} from "../look-pick/look-pick.component";
import {Component, ElementRef, OnChanges, OnDestroy, OnInit, SimpleChanges, input, output, inject} from '@angular/core';
import {SelectSearchDirective} from '../../shared/directives/select-search.directive';
import {FormArray, FormGroup, ReactiveFormsModule} from "@angular/forms";
import {MatFormFieldModule} from "@angular/material/form-field";
import {MatSelectModule} from "@angular/material/select";
import {MatInputModule} from "@angular/material/input";
import {MatButtonModule} from "@angular/material/button";
import {MatIconModule} from "@angular/material/icon";
import {MatTooltipModule} from "@angular/material/tooltip";
import {Parameter} from "./namespace/classes/parameter";
import {ActionParameterEnum} from "./namespace/enums/parameter.enums";
import {ParameterValueTypeEnum} from "./namespace/enums/parameter-value-type.enum";
import {MatOptionModule} from "@angular/material/core";
import {MatDialog} from "@angular/material/dialog";
import {PositionsSelectorModalComponent} from "./positions-selector-modal/positions-selector-modal.component";
import {CsvToIntSet, setToCsv} from "../../shared/functions/global";
import {FilterModalComponent} from "./filter-modal/filter-modal.component";
import {SignalRService} from "../../shared/services/signalr.service";
import {VariableDefinition, VariableScopeEnum, VariableTypeEnum} from "../../create-game/namespace/classes/variable";
import {BoardHighlightService} from "../../shared/services/board-highlight.service";
import {cellsInValue, tableLights} from "../../shared/functions/formula-cells";
import {rowNameTables, rowTableAt} from "../../shared/functions/row-table";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";
import {GoToNameDirective} from "../../shared/directives/go-to-name.directive";
import {NameUsesService} from "../../shared/services/name-uses.service";
import {NamedThing} from "../../shared/services/game-variants.service";
import {MissingNameService, Takes} from "../../shared/services/missing-name.service";
import {FormulaSwitchComponent} from "../../shared/components/formula-switch/formula-switch.component";
import {listParts, needsFormula, Pickable, pickedAsWritten, writtenAsPicked} from "../../shared/functions/pick-or-formula";
import {OptionSources} from "../../shared/models/classes/engine-catalog";
import {VariableNameComponent} from "../../shared/components/variable-name/variable-name.component";
import {variableGivenByFormula} from "../_namespace/not-used";
import {entryOf, removeField} from "../_namespace/one-field";
import {OneFieldComponent} from "./one-field/one-field.component";
import {isPickedName, namesPicked, pickedInFormula} from "../../shared/functions/picked-value";

/** The texts a step shows players (a message, a title, a question): words, with formulas only inside {...}. */
const MESSAGE_KEYS = new Set(['text', 'title', 'question', 'message', 'prompt', 'label']);
/** The value of a list's last row "+ New variable…" (never a variable's id). */
const NEW_VARIABLE = '\u0001new-variable';
/** v0.60: the same for a list of timers. */
const NEW_TIMER = '\u0001new-timer';

@Component({
  selector: 'app-parameter',
  imports: [LookPickComponent, OneFieldComponent, SelectSearchDirective, FormulaSwitchComponent, VariableNameComponent, 
    ReactiveFormsModule,
    MatFormFieldModule,
    MatSelectModule,
    MatOptionModule,
    MatInputModule,
    MatIconModule,
    MatButtonModule,
    MatTooltipModule,
    FormulaInkDirective,
    GoToNameDirective,
  ],
  templateUrl: './parameter.component.html',
  styleUrl: './parameter.component.scss'
})
export class ParameterComponent implements OnInit, OnChanges, OnDestroy {
  private dialog = inject(MatDialog);
  private signalRService = inject(SignalRService);
  private boardHighlight = inject(BoardHighlightService);
  private nameUses = inject(NameUsesService);
  private missingNames = inject(MissingNameService);
  private host = inject(ElementRef<HTMLElement>);
  private handedOut = inject(HandedOutService);
  /** v0.63: in the tutorial the words of formulas come one by one, and no example uses one before. */
  protected readonly knowsWords = () => this.handedOut.has('bar.words');
  readonly newVariable = NEW_VARIABLE;
  readonly newTimer = NEW_TIMER;

  protected readonly Array = Array;
  readonly parameterForm = input<FormGroup>(undefined);
  readonly availableParameters = input<Parameter[]>([]);
  /** The other parameters of the same trigger/action (a VariableValue reads its variable from them). */
  readonly siblings = input<FormArray | null>(null);
  /** v0.60: what "+ New variable…" starts from, where the step knows better than the list's first type. */
  readonly newStart = input<any>(null);
  /**
   * v0.58: the setting is named beside it already (the question "Who won?", a row of the Looks panel): only its value shows,
   * with this as the hint.
   */
  readonly asks = input<string | null>(null);
  readonly parameterChange = output<number>();
  selectedParameter: Parameter;
  types = ParameterValueTypeEnum;
  variableTypes = VariableTypeEnum;

  /** For a VariableValue parameter: the variable chosen in the sibling parameter it depends on. */
  get variable(): VariableDefinition | undefined {
    const dependsOn = this.selectedParameter?.dependsOn;
    const siblings = this.siblings();
    if (dependsOn == null || !siblings) return undefined;
    const variableId = siblings.value.find((p: any) => p.id === dependsOn)?.value;
    const variables: VariableDefinition[] = this.signalRService.createGameForm.value.variables ?? [];
    return variables.find(v => String(v.id) === String(variableId)) ?? variableGivenByFormula(variableId, variables, this.signalRService.createGameForm.value.tables ?? []);
  }

  /** v0.53: a variable list that also takes a formula giving a variable (Set / Add To / Advance Variable: lane.Damage). */
  get takesVariableFormula(): boolean {
    const parameter = this.selectedParameter;
    return parameter?.type === ParameterValueTypeEnum.Select && parameter.optionSource === OptionSources.Variables && !!parameter.takesFormula;
  }

  /**
   * Matches select options loosely: rule values are stored as text ("2") while option values may be
   * numbers (2), e.g. in imported or AI-made games.
   */
  readonly sameValue = (a: any, b: any): boolean => a != null && b != null && String(a) === String(b);

  /** v0.63: the row of a field shows its entry, whichever of its settings is the one that is set. */
  readonly sameEntry = (option: any, id: any): boolean => option === id || entryOf(this.availableParameters(), id)?.id === option;

  /**
   * Like sameValue, but also accepts a name for a variable value ("Bid" for a choice, "Bob" for a player),
   * since the engine accepts names and the AI often writes them.
   */
  readonly sameVariableValue = (option: any, value: any): boolean => {
    if (this.sameValue(option, value)) return true;
    if (value == null) return false;
    const name = String(value).trim().toLowerCase();
    // (the code form writes Yes and No)
    if (option === 'true' || option === 'false') return name === (option === 'true' ? 'yes' : 'no');
    const choice = this.variable?.options?.find(o => String(o.id) === String(option));
    const player = this.players.find(p => String(p.id) === String(option));
    return (choice?.name ?? player?.role ?? '').toLowerCase() === name && name !== '';
  };

  /** Yes/No, Choice and Player values, and lists of players or sides, can be picked or written as a formula. */
  get canBeFormula(): boolean {
    const type = this.variable?.type;
    if (this.writesList || this.takesVariableFormula || this.selectedParameter?.picker) return true;
    return this.selectedParameter?.type === ParameterValueTypeEnum.VariableValue &&
      (type === VariableTypeEnum.Boolean || type === VariableTypeEnum.Enum || type === VariableTypeEnum.Player);
  }

  /**
   * v0.50 (PO finding 10): a list of players or sides the engine works out part by part (For players, Visible to,
   * To players, a Player list value): it may name game.Turn, row.Player or any formula giving players.
   */
  get writesList(): boolean {
    const parameter = this.selectedParameter;
    if (parameter?.type === ParameterValueTypeEnum.MultiSelect)
      return [OptionSources.Players, OptionSources.PlayersOrMe, OptionSources.Teams].includes(parameter.optionSource as any);
    return parameter?.type === ParameterValueTypeEnum.VariableValue && this.variable?.type === VariableTypeEnum.PlayerList;
  }

  /** What such a list offers to pick. */
  private get listOptions(): Pickable[] {
    if (this.selectedParameter?.type === ParameterValueTypeEnum.MultiSelect)
      return (Array.isArray(this.selectedParameter.args) ? this.selectedParameter.args as any[] : [])
        .map(o => ({value: o.value, display: String(o.display ?? o.value)}));
    return this.players.map(p => ({value: p.id, display: p.role}));
  }

  /** The user switched list/formula by hand; null = decide from the value (an imported formula shows as one). */
  private formulaMode: boolean | null = null;

  get isFormula(): boolean {
    if (!this.canBeFormula) return false;
    if (this.formulaMode != null) return this.formulaMode;
    const value = this.valueControl.value;
    return value != null && String(value).trim() !== '' && !this.isListValue(value);
  }

  /** Whether a value is one of the list's choices (by id or name), or "me" for a player. */
  private isListValue(value: any): boolean {
    if (this.writesList) return !needsFormula(listParts(value), this.listOptions);
    // (a variable picked from the list is kept by its id)
    if (this.selectedParameter?.picker) return isPickedName(value);
    if (this.takesVariableFormula) return /^\s*-?\d+\s*$/.test(String(value)) || value === NEW_VARIABLE;
    const text = String(value).trim().toLowerCase();
    switch (this.variable?.type) {
      case VariableTypeEnum.Boolean:
        return ['true', 'false', 'yes', 'no'].includes(text);
      case VariableTypeEnum.Enum:
        return (this.variable.options ?? []).some(o => String(o.id) === text || o.name.toLowerCase() === text);
      case VariableTypeEnum.Player:
        return text === 'me' || this.players.some(p => String(p.id) === text || p.role.toLowerCase() === text);
      default:
        return true;
    }
  }

  toggleFormula() {
    const toFormula = !this.isFormula;
    const value = this.valueControl.value;
    if (this.selectedParameter?.picker) {
      // The name picked starts the formula; back in the list, a formula that is only a name is that one again
      const names = namesPicked(value);
      this.valueControl.setValue(names.length !== 1 ? '' : toFormula ? pickedInFormula(names[0]) : names[0]);
    } else if (this.writesList) {
      // The picks written by name (Player_1, me), or the formula's parts back as picks where the list has them
      this.valueControl.setValue(toFormula
        ? pickedAsWritten(listParts(value), this.listOptions)
        : writtenAsPicked(value, this.listOptions).join(','));
    } else if (this.takesVariableFormula) {
      // A picked variable is no formula of its own (a formula reads a Variable column: lane.Damage): start afresh
      if (value != null && this.isListValue(value) === toFormula) this.valueControl.setValue(null);
    } else if (toFormula && value != null && this.isListValue(value)) {
      // Start the formula from the picked value, written as players read it
      const option = this.variable?.options?.find(o => String(o.id) === String(value));
      const player = this.players.find(p => String(p.id) === String(value));
      this.valueControl.setValue(option?.name ?? player?.role ?? value);
    } else if (!toFormula && value != null && !this.isListValue(value)) {
      this.valueControl.setValue(null);
    }
    this.formulaMode = toFormula;
  }

  /** v0.57: how a formula for one of a list looks. */
  get formulaExample(): string {
    const two = {color: '"#ef5350", none', icon: 'crown, none', sound: 'coin, bell', effect: 'attack, hit', animation: 'pulse, none', ends: 'blocked, hits'}[this.selectedParameter?.picker ?? ''];
    return `if(game.Turn = me, ${two})`;
  }

  get formulaTip(): string {
    return `Write a formula instead, e.g. ${this.formulaExample}`;
  }

  /** v0.57: a name picked from the list while a formula is written: put where the caret is. */
  insertPicked(name: string) {
    const box = (this.host.nativeElement as HTMLElement).querySelector<HTMLInputElement>('.value-field input');
    const text = String(this.valueControl.value ?? '');
    const [start, end] = [box?.selectionStart ?? text.length, box?.selectionEnd ?? text.length];
    const written = pickedInFormula(name);
    this.valueControl.setValue(text.slice(0, start) + written + text.slice(end));
    setTimeout(() => {
      box?.focus();
      box?.setSelectionRange(start + written.length, start + written.length);
    });
  }

  /** v0.59: how much the step changes its value, for the library of effects ("-2"). */
  get amount(): string {
    return String(this.siblings()?.value.find((p: any) => p.id === ActionParameterEnum.Value)?.value ?? '');
  }

  /** The game's players, for player and player list values. */
  get players(): { id: number, role: string }[] {
    return this.signalRService.createGameForm.value.players ?? [];
  }

  /** A player list value as an array of ids, for the multi-select. */
  get playerListValue(): string[] {
    // (split at the commas outside brackets: from(game.Turn, 1) is one entry)
    return listParts(this.valueControl.value ?? '');
  }

  /** The entries of a player list that are no player's id (such as me.Hand): shown as written and kept. */
  get playerListTexts(): string[] {
    return this.playerListValue.filter(v => !this.players.some(p => String(p.id) === v));
  }

  /**
   * The values of a Select or Multi-select that the list has no option for (such as me.Hand or [Spot], which
   * the engine reads): offered as options of their own text, so they show and are kept when the list is shown.
   */
  get unmatchedTexts(): string[] {
    const args = Array.isArray(this.selectedParameter?.args) ? this.selectedParameter.args as any[] : [];
    const value = this.valueControl?.value;
    if (value === null || value === undefined || value === '') return [];
    const parts = this.selectedParameter?.type === ParameterValueTypeEnum.MultiSelect ? listParts(value) : [String(value)];
    // eslint-disable-next-line eqeqeq
    return parts.filter(v => !args.some(o => o?.value == v));
  }

  onPlayerListChange(ids: string[]) {
    this.valueControl.setValue(ids.join(','));
  }


  // Get the display value for multiselect (array) or regular value
  get displayValue() {
    const value = this.valueControl.value;
    if (this.selectedParameter?.type === ParameterValueTypeEnum.MultiSelect && typeof value === 'string') {
      // Convert CSV to array for display only
      if (!value || value.trim() === '') {
        return [];
      }
      return listParts(value).map(v => isNaN(Number(v)) ? v : Number(v));
    }
    return value;
  }

  // TODO: this issue will have to be fixed in another way this is just a workaround

  ngOnInit(): void {
    this.initParameter()
  }

  //this method  handles updates when Drag & Drop swaps inputs
  ngOnChanges(changes: SimpleChanges): void {
    // (another option in the same box: list or formula is told from its own value)
    if (changes['parameterForm'] && !changes['parameterForm'].firstChange) this.formulaMode = null;
    if (changes['parameterForm'] || changes['availableParameters']) {
      this.initParameter();
    }
  }

  private initParameter() {
    const availableParameters = this.availableParameters();
    if (!availableParameters || !this.parameterForm()) {
      return;
    }

    this.selectedParameter = entryOf(availableParameters, this.parameterForm().value.id);

    // Ensure value control exists before accessing
    if (this.selectedParameter?.type === ParameterValueTypeEnum.MultiSelect && this.valueControl) {
      const currentValue = this.valueControl.value;
      if (currentValue === null || currentValue === undefined) {
        this.valueControl.setValue('', {emitEvent: false});
      }
    }
  }

  // TODO: this issue will have to be fixed in another way this is just a workaround (all 3 TODOs are related to the same issue)

  // Convert array back to CSV when multiselect value changes
  onMultiSelectChange(selectedValues: number[]) {
    const csvString = selectedValues && selectedValues.length > 0 ? selectedValues.join(',') : '';
    this.valueControl.setValue(csvString);
  }

  onParameterChange(paramId: number) {
    const before = this.selectedParameter;
    this.selectedParameter = this.availableParameters().find(p => p.id === paramId);
    // v0.63: what a field says means nothing in another option, nor the other way round
    if (before !== this.selectedParameter && (before?.field || this.selectedParameter?.field)) {
      this.valueControl.setValue('');
      if (before?.field && this.siblings()) removeField(this.siblings(), before.field);
    }
    this.parameterChange.emit(paramId);
  }

  get valueControl() {
    return this.parameterForm().get('value');
  }

  /** A variable picked from a list wears the colour of whose it is (v0.49: game, player or card), as in the sentence. */
  get pickKind(): 'game' | 'player' | 'card' | null {
    if (this.selectedParameter?.optionSource !== 'variables' || this.isFormula) return null;
    const picked = this.valueControl?.value;
    if (picked == null || picked === '') return null;
    const variables: VariableDefinition[] = this.signalRService.createGameForm.value.variables ?? [];
    const variable = variables.find(v => String(v.id) === String(picked));
    const scope = Number(variable?.scope);
    return scope === VariableScopeEnum.Card ? 'card'
      : scope === VariableScopeEnum.Player || scope === VariableScopeEnum.Team ? 'player' : 'game';
  }

  /**
   * The game's thing a value picked from a list names (v0.48): the variable of Add To Variable, a choice, a player,
   * a button... Typed values have the formula's own "Go to" link; this is for the lists, which have no caret.
   */
  get pickedThing(): NamedThing | undefined {
    const value = this.valueControl?.value;
    if (value == null || value === '' || Array.isArray(value)) return undefined;
    const things = this.nameUses.things();
    const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
    const named = (kinds: string[], name: string, of?: string) => kinds
      .map(kind => things.find(t => t.kind === kind && same(t.name, name) && (of == null || same(t.of ?? '', of))))
      .find(t => t?.at);
    const type = this.selectedParameter?.type;
    // (v0.53: a formula in a variable list has the formula's own Go to)
    if (type === ParameterValueTypeEnum.Select && this.isFormula) return undefined;
    if (type === ParameterValueTypeEnum.Select) {
      const options = Array.isArray(this.selectedParameter.args) ? this.selectedParameter.args as any[] : [];
      const option = options.find(o => String(o?.value) === String(value));
      const text = String(option?.display ?? value);
      if (this.selectedParameter.optionSource === 'variables') {
        const variables: VariableDefinition[] = this.signalRService.createGameForm.value.variables ?? [];
        const variable = variables.find(v => String(v.id) === String(value));
        return named(['variable'], variable?.name ?? text);
      }
      if (this.selectedParameter.optionSource === 'timers') return named(['timer'], text);
      return named(['variable', 'table', 'function', 'button', 'player', 'team'], text);
    }
    if (type === ParameterValueTypeEnum.VariableValue && !this.isFormula) {
      const variable = this.variable;
      if (variable?.type === VariableTypeEnum.Enum) {
        const choice = variable.options?.find(o => String(o.id) === String(value) || same(o.name, String(value)));
        return choice ? named(['choice'], choice.name, variable.name) : undefined;
      }
      if (variable?.type === VariableTypeEnum.Player) return named(['player', 'team'], String(value).replace(/^\[|\]$/g, ''));
    }
    return undefined;
  }

  /**
   * v0.49: what the value's box takes, the engine's first clue to the type of a name it doesn't know: a Number
   * variable's value a number, a Yes/No value or a condition a condition, a Player value a player... 'text' for
   * the texts players read (the engine reads only their {...} parts as formulas).
   */
  get inkTakes(): Takes | 'none' | null {
    const parameter = this.selectedParameter;
    if (!parameter) return null;
    // v0.53: a box of one cell (From Position) takes a cell too: the side panel shows the Board for its numbers
    if (parameter.oneCell) return 'cells';
    switch (parameter.type) {
      case ParameterValueTypeEnum.Positions:
        return parameter.takesPlayers ? 'spots' : 'cells';
      case ParameterValueTypeEnum.Text:
        // (a name put together from {parts}, as an AI may write it: read as a message is)
        if (parameter.picker) return String(this.valueControl?.value ?? '').includes('{') ? 'text' : parameter.picker as Takes;
        if (parameter.key === 'effectText') return 'effectText'; // v0.59: {amount} is a word of its own there
        return MESSAGE_KEYS.has(parameter.key ?? '') ? 'text' : null;
      case ParameterValueTypeEnum.Formula:
        return parameter.key === 'condition' || parameter.key === 'which' ? 'condition' : null;
      case ParameterValueTypeEnum.MultiSelect:
        return parameter.optionSource === OptionSources.Teams ? null : 'players';
      case ParameterValueTypeEnum.VariableValue:
        switch (this.variable?.type) {
          case VariableTypeEnum.Number:
            return 'number';
          case VariableTypeEnum.Boolean:
            return 'condition';
          case VariableTypeEnum.Player:
            return 'player';
          case VariableTypeEnum.PlayerList:
            return 'players';
          case VariableTypeEnum.Cards:
            return 'cards';
          case VariableTypeEnum.Cell:
            return 'cells';
          default:
            return null;
        }
      default:
        return null;
    }
  }

  /** The value before a list was opened: "+ New variable…" puts it back while its form is open. */
  private pickedBefore: unknown = null;

  rememberPicked(opened: boolean) {
    if (opened) this.pickedBefore = this.valueControl?.value;
  }

  /**
   * v0.49: the last row of a variable list, "+ New variable…": the small form (starting at a type the list takes),
   * and the new variable is picked once it is made.
   */
  onSelectValue(value: unknown) {
    if (value !== NEW_VARIABLE && value !== NEW_TIMER) return;
    this.valueControl.setValue(this.pickedBefore ?? null);
    const at = (this.host.nativeElement as HTMLElement).querySelector<HTMLElement>('.value-field') ?? this.host.nativeElement;
    if (value === NEW_TIMER) return this.missingNames.openNew('timer', at, {}, created => this.valueControl.setValue(created.item.id));
    const types = this.selectedParameter?.variableTypes ?? [];
    const scopes = this.selectedParameter?.variableScopes ?? [];
    const start: any = {};
    if (types.length) start.type = types[0];
    if (scopes.length) start.scope = scopes[0];
    Object.assign(start, this.newStart() ?? {});
    this.missingNames.openNew('variable', at, start, created => this.valueControl.setValue(created.item.id));
  }

  /** Goes to where the picked thing is defined; Back returns to this rule. */
  goToPicked(event: Event, thing: NamedThing) {
    event.stopPropagation();
    event.preventDefault();
    const from = (this.host.nativeElement as HTMLElement).closest('[data-focus]')?.getAttribute('data-focus') ?? undefined;
    this.nameUses.goToDefinition(thing, from?.startsWith('/') ? from : undefined);
  }

  /** A long formula gets a wider field so the whole of it can be read; short values keep the usual width. */
  get valueWidth(): string | null {
    const typed = [ParameterValueTypeEnum.Text, ParameterValueTypeEnum.Formula, ParameterValueTypeEnum.VariableValue];
    if (!typed.includes(this.selectedParameter?.type)) return null;
    const value = this.valueControl?.value;
    const length = typeof value === 'string' ? value.length : 0;
    return length > 24 ? `${Math.min(700, Math.round(length * 8.4) + 64)}px` : null;
  }

  /** Pointing at or typing in a value lights up the cells it names on the Rules page's small board. */
  showCells() {
    const text = String(this.valueControl?.value ?? '');
    // From Position, To Positions, At Positions...: plain numbers there are cells; anywhere else only a formula's cells
    const positions = this.selectedParameter?.type === ParameterValueTypeEnum.Positions
      || /positions?$/i.test(this.selectedParameter?.key ?? '');
    const cells = positions && /^[\d,\s]+$/.test(text) ? CsvToIntSet(text) : cellsInValue(text);
    // v0.50: row.Hand, tables.Seats.Hand: the column lights under the board, and its cells on the board
    const partTable = rowTableAt(this.host.nativeElement);
    const tables = this.signalRService.createGameForm?.value?.tables ?? [];
    const lit = tableLights(text, tables, partTable, rowNameTables(this.host.nativeElement));
    for (const cell of lit.cells) cells.add(cell);
    this.boardHighlight.show(this, cells, lit.columns, partTable);
  }

  hideCells() {
    this.boardHighlight.hide(this);
  }

  ngOnDestroy(): void {
    this.boardHighlight.hide(this);
  }

  /** v0.53: `single` for a box of one cell: a click on a cell picks it and closes the board at once. */
  openPositionsSelectorModal(event: any, single = false) {
    event.preventDefault();
    event.stopPropagation();
    const typed = String(this.valueControl.value ?? '');
    const shown = setToCsv(CsvToIntSet(typed));
    this.dialog.open(PositionsSelectorModalComponent, {
      data: {
        positions: CsvToIntSet(typed),
        single,
        pickOnly: single,
      }
    }).afterClosed().subscribe((positionsString) => {
      // The value may name Cards or Cell variables (game.Taken, from(game.Played)) or be a formula: the board shows only its plain cell
      // numbers, and closing it without changing them keeps the text as typed. Choosing cells replaces it.
      if (positionsString == null) return;
      if (positionsString === shown && !/^[\d,\s]*$/.test(typed)) return;
      this.valueControl.setValue(positionsString);
    });
  }

  openFilterSelectorModal(event: any) {
    event.preventDefault();
    event.stopPropagation();
    this.dialog.open(FilterModalComponent, {
      width: '1000px',
      height: '600px',
      data: {
        filterType: this.selectedParameter.args,
        filter: this.valueControl.value,
        // Card variables can be tested in card filters too.
        variables: this.signalRService.createGameForm.value.variables ?? [],
        cardColumns: this.signalRService.createGameForm.value.cardColumns ?? null,
      }
    }).afterClosed().subscribe((filter) => {
      console.log('filter back from modal:', filter)
      this.valueControl.setValue(filter);
    });
  }
}
