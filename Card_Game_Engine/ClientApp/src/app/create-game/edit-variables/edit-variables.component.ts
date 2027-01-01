import {Component, DestroyRef, inject} from '@angular/core';
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule, ValidationErrors, Validators} from "@angular/forms";
import {MAT_DIALOG_DATA, MatDialog, MatDialogRef} from "@angular/material/dialog";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {MatError, MatFormField, MatHint, MatLabel, MatSuffix} from "@angular/material/form-field";
import {NameFormDirective} from "../../shared/directives/name-form.directive";
import {MatInput} from "@angular/material/input";
import {MatOption, MatSelect} from "@angular/material/select";
import {MatTooltip} from "@angular/material/tooltip";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {
  AudienceEnum,
  audienceOptions,
  isAskableType,
  isPickVariableType,
  startsByFormula,
  VariableDefinition,
  VariableScopeEnum,
  variableScopeOptions,
  VariableTypeEnum,
  variableTypeOptions
} from "../namespace/classes/variable";
import {CsvToIntSet, validateForm} from "../../shared/functions/global";
import {
  PositionsSelectorModalComponent
} from "../../_reusable-components/parameter/positions-selector-modal/positions-selector-modal.component";
import {CdkDragDrop, DragDropModule} from "@angular/cdk/drag-drop";
import {MatCheckbox} from "@angular/material/checkbox";
import {UsedInComponent} from "../../shared/components/used-in/used-in.component";
import {NameUsesService} from "../../shared/services/name-uses.service";
import {copyName} from "../namespace/classes/name-changes";
import {DraftPage, indexOfThing, unchangedSince} from "../namespace/classes/draft-page";
import {blankVariable, emptyStart, NAME_CREATORS} from "../namespace/classes/name-creators";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";
import {FormulaSwitchComponent} from "../../shared/components/formula-switch/formula-switch.component";
import {Takes} from "../../shared/services/missing-name.service";
import {MadeForYouComponent} from "../../shared/components/made-for-you/made-for-you.component";
import {WholeTextDirective} from "../../shared/directives/whole-text.directive";

export interface EditVariablesData {
  /** The game, player and team variables (the ones that belong to each card are edited on the Deck page). */
  variables: VariableDefinition[];
  /** Ids other variables of the game use (its card variables): a new variable gets a free one. */
  takenIds?: number[];
  players: { id: number, role: string }[];
  /** The creator-made teams (players on their own are picked as specific players). */
  teams: { value: number, display: string }[];
  /** Teams feature on: offer team scope and team audiences. */
  teamsEnabled: boolean;
}

/** What the dialog closes with: the definitions. */
export interface EditVariablesResult {
  variables: VariableDefinition[];
}

/** Lets the creator define the game's variables (values per card are on the Deck page). */
@Component({
  selector: 'app-edit-variables',
  imports: [
    WholeTextDirective, ReactiveFormsModule, MatButton, MatIconButton, MatIcon, MatFormField, MatError, MatHint, MatLabel, MatInput, MatSelect,
    MatOption, MatTooltip, MatSuffix, DialogHeaderComponent, DragDropModule, MatCheckbox, UsedInComponent, MadeForYouComponent, NameFormDirective,
    FormulaInkDirective, FormulaSwitchComponent,
  ],
  templateUrl: './edit-variables.component.html',
  styleUrl: './edit-variables.component.scss'
})
export class EditVariablesComponent implements DraftPage {
  data = inject<EditVariablesData>(MAT_DIALOG_DATA);
  private uses = inject(NameUsesService);
  private fb = inject(FormBuilder);
  private destroyRef = inject(DestroyRef);
  private dialogRef = inject<MatDialogRef<EditVariablesComponent, EditVariablesResult>>(MatDialogRef);
  private dialog = inject(MatDialog);

  readonly typeOptions = variableTypeOptions;
  readonly scopeOptions;
  readonly audienceOptions;
  readonly types = VariableTypeEnum;
  readonly scopes = VariableScopeEnum;
  readonly audiences = AudienceEnum;
  readonly form: FormGroup;

  constructor() {
    // Team choices only make sense when the Teams feature is on (or a variable already uses them).
    const usesTeams = this.data.teamsEnabled || this.data.variables.some(v =>
      v.scope === VariableScopeEnum.Team ||
      v.visibility?.audiences?.some(a => a === AudienceEnum.OwnersTeam || a === AudienceEnum.SpecificTeams));
    this.scopeOptions = variableScopeOptions.filter(o =>
      o.value !== VariableScopeEnum.Card && (usesTeams || o.value !== VariableScopeEnum.Team));
    this.audienceOptions = audienceOptions.filter(o =>
      usesTeams || (o.value !== AudienceEnum.OwnersTeam && o.value !== AudienceEnum.SpecificTeams));

    this.form = this.fb.group({variables: this.fb.array([])});
    for (const variable of this.data.variables) this.variablesArray.push(this.variableGroup(variable));
    // A short list opens its first variable; a long one starts as an overview. A jump here opens its variable.
    if (this.variablesArray.length && this.variablesArray.length <= 8) this.opened = this.variablesArray.at(0);
    const focus = this.uses.focus()?.key;
    const focused = this.variablesArray.controls.find(v => focus === 'variable:' + v.value.id);
    if (focused) this.opened = focused;
    for (const variable of this.variablesArray.controls) {
      const audiences = variable.get('visibility.audiences');
      this.lastAudiences.set(audiences, audiences.value ?? []);
    }
    // v0.49: one name, one thing: a name is checked against every other name of the game whenever one changes
    this.checkNames();
    this.variablesArray.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.checkNames());
  }

  // ---- v0.49: one name, one thing

  private namesChecked = '';

  /**
   * Checks every variable's name again when a name or a scope changed (or a variable came or went): whether a name
   * is free depends on the scope (a card, player or side variable may share a column's name).
   */
  private checkNames() {
    const names = this.variablesArray.controls.map(c => `${c.get('name')?.value ?? ''}\u0002${c.get('scope')?.value ?? ''}`).join('\u0001');
    if (names === this.namesChecked) return;
    this.namesChecked = names;
    for (const variable of this.variablesArray.controls) {
      const name = variable.get('name');
      name?.updateValueAndValidity({emitEvent: false});
      // Said at once, not only once the field is left
      if (name?.hasError('taken')) name.markAsTouched();
    }
  }

  /** v0.49: a variable has a name another thing of the game has (the builder greys Apply). */
  nameClash(): boolean {
    return this.variablesArray.controls.some(c => !!c.get('name')?.hasError('taken')
      // v0.53: two choices of one variable with one name
      || this.options(c).controls.some(o => !!o.get('name')?.hasError('taken')));
  }

  /** What already has a variable's name (the name rule, names-rule.ts), as the field's error. */
  private nameTaken(control: AbstractControl): ValidationErrors | null {
    const index = control.parent ? this.variablesArray?.controls.indexOf(control.parent) ?? -1 : -1;
    if (index < 0) return null;
    const problem = this.uses.nameTakenBy(control.value, `/variables/${index}`, game => this.draftGame(game));
    return problem ? {taken: problem} : null;
  }

  /** v0.50: what players see when "Shown as" is empty: the name, with _ as spaces. */
  shownPlaceholder(variable: AbstractControl): string {
    return String(variable.get('name')?.value ?? '').replace(/_/g, ' ');
  }

  /** The variable open in its full editor (the others show one line). */
  opened: AbstractControl | null = null;
  /** Narrows a long list to the names that contain this. */
  filter = '';

  /** The one-line facts of a variable: its type, whom it belongs to, its starting value. */
  summary(variable: AbstractControl): string {
    const v = variable.value;
    const type = this.typeOptions.find(o => o.value === v.type)?.display ?? '';
    const scope = this.isPickType(variable) ? '' : this.scopeOptions.find(o => o.value === v.scope)?.display ?? '';
    let start = '';
    if (this.startsByFormula(variable)) start = '' + v.initialValue;
    else if (v.type === VariableTypeEnum.Boolean) start = v.initialValue === 'true' ? 'Yes' : 'No';
    else if (v.type === VariableTypeEnum.Enum) start = v.options?.find((o: {id: unknown, name: string}) => '' + o.id === '' + v.initialValue)?.name ?? '';
    else if (v.type === VariableTypeEnum.Number || v.type === VariableTypeEnum.Cell) start = '' + (v.initialValue ?? '');
    return [type, scope, start ? 'starts ' + start : ''].filter(x => x).join(' · ');
  }

  matches(variable: AbstractControl): boolean {
    const text = this.filter.trim().toLowerCase();
    return !text || ('' + variable.value.name).toLowerCase().includes(text);
  }

  get variablesArray(): FormArray {
    return this.form.get('variables') as FormArray;
  }

  options(variable: AbstractControl): FormArray {
    return variable.get('options') as FormArray;
  }

  /** The player ids of a player list starting value, for the multi-select. */
  playerList(variable: AbstractControl): string[] {
    const value: string = variable.get('initialValue').value ?? '';
    return value ? value.split(',') : [];
  }

  setPlayerList(variable: AbstractControl, ids: string[]) {
    variable.get('initialValue').setValue(ids.join(','));
  }

  hasAudience(variable: AbstractControl, audience: AudienceEnum): boolean {
    return (variable.get('visibility.audiences').value ?? []).includes(audience);
  }

  /**
   * "Everyone" excludes the other audiences: picking it clears them, picking another clears it.
   * Nothing picked means hidden from everyone.
   */
  onAudiencesChange(variable: AbstractControl, picked: AudienceEnum[]) {
    const control = variable.get('visibility.audiences');
    const before: AudienceEnum[] = this.lastAudiences.get(control) ?? [];
    let next = picked;
    if (picked.includes(AudienceEnum.All) && picked.length > 1) {
      next = before.includes(AudienceEnum.All)
        ? picked.filter(a => a !== AudienceEnum.All)   // another audience was added: drop Everyone
        : [AudienceEnum.All];                           // Everyone was added: drop the others
    }
    this.lastAudiences.set(control, next);
    if (next !== picked) control.setValue(next);
  }

  /** Audiences before the latest change, per variable, to tell which option was just picked. */
  private readonly lastAudiences = new WeakMap<AbstractControl, AudienceEnum[]>();

  /**
   * The audiences that make sense for a variable's scope: a game value has no owner, and for a team
   * value "its owner" already means the team, so "owner's team" would say the same thing.
   */
  audiencesFor(variable: AbstractControl): { value: AudienceEnum, display: string, description?: string }[] {
    const scope: VariableScopeEnum = variable.get('scope').value;
    return this.audienceOptions
      .filter(o => scope !== VariableScopeEnum.Game ||
        (o.value !== AudienceEnum.Owner && o.value !== AudienceEnum.OwnersTeam))
      .filter(o => scope !== VariableScopeEnum.Team || o.value !== AudienceEnum.OwnersTeam)
      .map(o => {
        if (o.value === AudienceEnum.Owner) return {
          ...o,
          display: scope === VariableScopeEnum.Team ? 'The team\u2019s members' : 'The player',
          description: scope === VariableScopeEnum.Team
            ? 'Only the members of the team the value belongs to'
            : 'Only the player the value belongs to',
        };
        if (o.value === AudienceEnum.OwnersTeam) return {
          ...o,
          display: 'The player\u2019s team',
          description: 'Everyone on the team of the player the value belongs to',
        };
        return o;
      });
  }

  /** Drops audiences the new scope doesn't offer (e.g. "its owner" when switching to Game). */
  onScopeChange(variable: AbstractControl) {
    const control = variable.get('visibility.audiences');
    const allowed = new Set(this.audiencesFor(variable).map(o => o.value));
    control.setValue((control.value ?? []).filter((a: AudienceEnum) => allowed.has(a)));
    this.lastAudiences.set(control, control.value);
  }

  isHidden(variable: AbstractControl): boolean {
    return (variable.get('visibility.audiences').value ?? []).length === 0;
  }

  addVariable() {
    const ids = [...this.variablesArray.value.map((v: VariableDefinition) => v.id), ...(this.data.takenIds ?? [])];
    const id = ids.length > 0 ? Math.max(...ids) + 1 : 1;
    // (the same blank a variable made where its name is typed starts from, v0.49)
    const group = this.variableGroup({...blankVariable(copyName('Variable', this.namesTaken())), id});
    this.lastAudiences.set(group.get('visibility.audiences'), [AudienceEnum.All]);
    this.variablesArray.push(group);
    this.opened = group;
    this.filter = '';
  }

  /** The names another variable can't have: those of this page's list and of everything else in the game. */
  private namesTaken(): string[] {
    return [...this.variablesArray.value.map((v: VariableDefinition) => v.name), ...this.uses.namesInUse(game => this.draftGame(game))];
  }

  removeVariable(index: number) {
    const variable = this.variablesArray.at(index).value as VariableDefinition;
    if (!this.uses.confirmRemove({kind: 'variable', id: variable.id}, `${this.cameAs(this.variablesArray.at(index)) || variable.name}`)) return;
    if (this.opened === this.variablesArray.at(index)) this.opened = null;
    this.variablesArray.removeAt(index);
  }

  /** v0.48: a copy right after it, with the next free id and a name of its own ("Bid 2"), used nowhere yet. */
  duplicateVariable(index: number) {
    const value = JSON.parse(JSON.stringify(this.definitionOf(this.variablesArray.at(index)))) as VariableDefinition;
    const ids = [...this.variablesArray.value.map((v: VariableDefinition) => v.id), ...(this.data.takenIds ?? [])];
    value.id = Math.max(0, ...ids) + 1;
    value.name = copyName(value.name, this.namesTaken());
    // A copy is the person's own: never made for you (nor its choices)
    delete value.madeForYou;
    for (const option of value.options ?? []) delete option.madeForYou;
    const group = this.variableGroup(value);
    this.lastAudiences.set(group.get('visibility.audiences'), value.visibility?.audiences ?? []);
    this.variablesArray.insert(index + 1, group);
    this.opened = group;
  }

  /** The name a variable had when the page opened (its uses are listed under it until Apply). */
  cameAs(variable: AbstractControl): string | undefined {
    return this.data.variables.find(v => v.id === variable.value.id)?.name;
  }

  /** Cards and Cell variables always hold one value for the whole game: no "Belongs to" choice. */
  isPickType(variable: AbstractControl): boolean {
    return isPickVariableType(variable.get('type').value);
  }

  // ---- v0.61: a starting value that is a formula, worked out once when the game starts

  /** The variables whose starting value was just switched to a formula, while nothing is written yet. */
  private readonly startWritten = new WeakSet<AbstractControl>();

  private startsByFormula(variable: AbstractControl): boolean {
    return startsByFormula(variable.value.type, variable.value.initialValue, variable.value.options);
  }

  /** The starting value is written as a formula (else picked, or typed as a plain number). */
  isStartWritten(variable: AbstractControl): boolean {
    return this.startWritten.has(variable) || this.startsByFormula(variable);
  }

  /** From the plain value to a formula and back; back, it starts as a new variable of its type does. */
  switchStart(variable: AbstractControl) {
    const written = this.isStartWritten(variable), v = variable.value;
    if (written) this.startWritten.delete(variable); else this.startWritten.add(variable);
    variable.get('initialValue').setValue(written
      ? emptyStart(v.type, (v.options ?? []).map((o: any) => o.id), this.data.players.map(p => p.id)) : '');
  }

  /** What the formula has to give, for the list as you type. */
  startTakes(variable: AbstractControl): Takes | null {
    const takes: Partial<Record<VariableTypeEnum, Takes>> = {
      [VariableTypeEnum.Number]: 'number', [VariableTypeEnum.Boolean]: 'condition', [VariableTypeEnum.Player]: 'player',
      [VariableTypeEnum.PlayerList]: 'players', [VariableTypeEnum.Cell]: 'cells',
    };
    return takes[Number(variable.value.type) as VariableTypeEnum] ?? null;
  }

  startExample(variable: AbstractControl): string {
    const choices = (variable.value.options ?? []).slice(0, 2).map((o: any) => String(o.name ?? '').trim()).join(', ');
    const examples: Partial<Record<VariableTypeEnum, string>> = {
      [VariableTypeEnum.Number]: 'random(1, 6)', [VariableTypeEnum.Boolean]: 'random(1, 2) = 1', [VariableTypeEnum.Enum]: `list(${choices}).random`,
      [VariableTypeEnum.Player]: 'game.players.random', [VariableTypeEnum.PlayerList]: 'game.players.random(2)', [VariableTypeEnum.Cell]: 'random(0, 8)',
    };
    return examples[Number(variable.value.type) as VariableTypeEnum] ?? 'random(1, 6)';
  }

  /** Opens the board to choose a Cell variable's starting cell (the first cell chosen). */
  openStartingCell(variable: AbstractControl, event: Event) {
    event.preventDefault();
    event.stopPropagation();
    const initial = variable.get('initialValue');
    this.dialog.open(PositionsSelectorModalComponent, {
      data: {positions: CsvToIntSet(String(initial.value ?? ''))}
    }).afterClosed().subscribe((cells?: string) => {
      if (cells === undefined || cells === null) return;
      initial.setValue(cells.split(',').map(c => c.trim()).filter(c => c !== '')[0] ?? '');
    });
  }

  /** Gives a new type a sensible starting value (and choices for a Choice variable). */
  onTypeChange(variable: AbstractControl) {
    const type: VariableTypeEnum = variable.get('type').value;
    if (isPickVariableType(type)) {
      // One value for the whole game, no choices
      variable.get('scope').setValue(VariableScopeEnum.Game);
      this.onScopeChange(variable);
      this.options(variable).clear();
    }
    if (type === VariableTypeEnum.Enum && this.options(variable).length === 0) {
      this.addOption(variable);
      this.addOption(variable);
    }
    // Number 0, Yes/No no, the first choice, the first player, every player in seating order (the usual turn
    // order), Cards and Cell empty: the same start a variable made where its name is typed gets (v0.49)
    this.startWritten.delete(variable);
    variable.get('initialValue').setValue(emptyStart(type, this.options(variable).value.map((o: any) => o.id),
      this.data.players.map(p => p.id)));
  }

  addOption(variable: AbstractControl) {
    const options = this.options(variable);
    const ids = options.value.map((o: any) => o.id);
    const id = ids.length > 0 ? Math.max(...ids) + 1 : 1;
    options.push(this.optionGroup({id, name: 'Choice ' + id}));
  }

  private optionGroup(o: { id: number, name: string, number?: number, formula?: string, madeForYou?: boolean }): FormGroup {
    return this.fb.group({
      id: [o.id], name: [o.name, [Validators.required, (control: AbstractControl) => this.choiceTaken(control)]], counts: [o.formula?.trim() || (o.number ?? '')],
      // v0.49: kept until the choice is approved (changing it on this page approves it at Apply)
      madeForYou: [o.madeForYou === true],
    });
  }

  /**
   * v0.53: a choice with the name another choice of the same variable has (trimmed, any capitals). Choices are stored
   * by number, so a formula naming "Place" would reach only one of them: the page refuses it where it is typed.
   */
  private choiceTaken(control: AbstractControl): ValidationErrors | null {
    const group = control.parent, options = group?.parent as FormArray | null;
    const name = String(control.value ?? '').trim().toLowerCase();
    if (!group || !options?.controls || !name) return null;
    const clash = options.controls.some(o => o !== group && String(o.get('name')?.value ?? '').trim().toLowerCase() === name);
    return clash ? {taken: `Another choice of this variable is already called "${String(control.value).trim()}": give each choice its own name.`} : null;
  }

  /** v0.53: the choices of a variable look at each other again when one is typed, added, removed or moved. */
  private watchChoices(options: FormArray) {
    options.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      for (const o of options.controls) {
        const name = o.get('name');
        name?.updateValueAndValidity({emitEvent: false});
        // Said at once, not only once the field is left
        if (name?.hasError('taken')) name.markAsTouched();
      }
    });
  }

  removeOption(variable: AbstractControl, index: number) {
    const options = this.options(variable);
    const option = options.at(index).value;
    if (!this.uses.confirmRemove({kind: 'choice', id: option.id, of: this.cameAs(variable)}, `The choice "${option.name}"`)) return;
    const removedId = String(options.at(index).value.id);
    options.removeAt(index);
    if (variable.get('initialValue').value === removedId) {
      variable.get('initialValue').setValue(options.length ? String(options.at(0).value.id) : '');
    }
  }

  /** Reorders choices by drag and drop: their order is the order phases follow. */
  dropOption(variable: AbstractControl, event: CdkDragDrop<unknown>) {
    if (event.previousIndex === event.currentIndex) return;
    const options = this.options(variable);
    const control = options.at(event.previousIndex);
    options.removeAt(event.previousIndex);
    options.insert(event.currentIndex, control);
  }

  /** v0.41: a game variable of a type players can choose may be asked when the game starts (an option). */
  canAskAtStart(variable: AbstractControl): boolean {
    return variable.get('scope').value === VariableScopeEnum.Game && isAskableType(variable.get('type').value);
  }

  isOption(variable: AbstractControl): boolean {
    return !!variable.get('askAtStart').value && this.canAskAtStart(variable);
  }

  /** Some variable is an option: the page shows the options in a section of their own, first. */
  get hasOptions(): boolean {
    return this.variablesArray.controls.some(v => this.isOption(v));
  }

  /** Number limits for players (a list, a range) are shown for options, when set, or when asked for. */
  showsLimits(variable: AbstractControl): boolean {
    if (variable.get('type').value !== VariableTypeEnum.Number) return false;
    if (variable.get('scope').value === VariableScopeEnum.Team) return false;
    const v = variable.value;
    return this.isOption(variable) || !!String(v.choices ?? '').trim() || v.min !== '' && v.min != null ||
      v.max !== '' && v.max != null || this.limitsOpen.has(variable);
  }

  readonly limitsOpen = new WeakSet<AbstractControl>();

  openLimits(variable: AbstractControl) {
    this.limitsOpen.add(variable);
  }

  /** Limits a Number variable for players: the list must be whole numbers, the range in order. */
  limitsProblem(variable: AbstractControl): string | null {
    const v = variable.value;
    const parts = String(v.choices ?? '').split(',').map((p: string) => p.trim()).filter((p: string) => p !== '');
    if (parts.some((p: string) => !/^-?\d+$/.test(p))) return 'The list takes whole numbers, e.g. 8, 10, 15';
    const min = v.min === '' || v.min == null ? null : Number(v.min);
    const max = v.max === '' || v.max == null ? null : Number(v.max);
    if (min != null && max != null && min > max) return 'Lowest is more than highest';
    return null;
  }

  // ---- v0.49: the page's draft for things made where their name is typed

  draftGame(game: any) {
    const cards = (game.variables ?? []).filter((v: VariableDefinition) => v.scope === VariableScopeEnum.Card);
    game.variables = [...this.variablesArray.controls.map(control => this.definitionOf(control)), ...cards];
  }

  addDraft(kind: string, item: any, of: string | null): string | null {
    if (kind === 'variable') {
      // A value each card has is made on the Deck page: the builder writes it to the game
      if (Number(item.scope) === VariableScopeEnum.Card) return null;
      const group = this.variableGroup(item);
      this.lastAudiences.set(group.get('visibility.audiences'), item.visibility?.audiences ?? [AudienceEnum.All]);
      this.variablesArray.push(group);
      this.opened = group;
      this.filter = '';
      return 'variable:' + item.id;
    }
    if (kind === 'choice') {
      const variable = this.variablesArray.controls.find(v => (v.value.name ?? '').trim().toLowerCase() === (of ?? '').trim().toLowerCase());
      if (!variable) return null;
      this.options(variable).push(this.optionGroup(item));
      if (variable.value.type === VariableTypeEnum.Enum && !String(variable.value.initialValue ?? '').trim())
        variable.get('initialValue').setValue(String(item.id));
      this.opened = variable;
      return 'variable:' + variable.value.id;
    }
    return null;
  }

  removeDraft(kind: string, item: any, of: string | null): boolean {
    const creator = NAME_CREATORS[kind];
    if (kind === 'variable') {
      const index = indexOfThing(this.variablesArray.value, item);
      if (index < 0 || !unchangedSince(this.definitionOf(this.variablesArray.at(index)), item, creator.essence!)) return false;
      if (this.opened === this.variablesArray.at(index)) this.opened = null;
      this.variablesArray.removeAt(index);
      return true;
    }
    if (kind === 'choice') {
      const variable = this.variablesArray.controls.find(v => (v.value.name ?? '').trim().toLowerCase() === (of ?? '').trim().toLowerCase());
      if (!variable) return false;
      const options = this.options(variable);
      const index = indexOfThing(options.value, item);
      if (index < 0 || !unchangedSince(options.at(index).value, item, creator.essence!)) return false;
      options.removeAt(index);
      return true;
    }
    return false;
  }

  save() {
    if (!validateForm(this.form)) {
      // v0.49: the first one that needs a fix opens, so its field says why (a name another thing has...)
      this.opened = this.variablesArray.controls.find(v => v.invalid) ?? this.opened;
      return;
    }
    if (this.variablesArray.controls.some(v => this.showsLimits(v) && this.limitsProblem(v))) return;
    const variables = this.variablesArray.controls.map(control => this.definitionOf(control));
    this.dialogRef.close({variables});
  }


  /** One variable as the game keeps it (what the page edits in other shapes, such as choices' "counts as", put back). */
  private definitionOf(control: AbstractControl): VariableDefinition {
    const v = control.value;
    const result: VariableDefinition = {...v};
    // The game keeps a starting value as text: a number box gives 1, the file wants "1"
    if (v.initialValue != null && typeof v.initialValue !== 'string') result.initialValue = String(v.initialValue);
    // What a choice counts as: a whole number, or a formula worked out when the game is loaded
    result.options = (v.options ?? []).map((o: any) => {
      const counts = String(o.counts ?? '').trim();
      return {
        id: o.id, name: o.name,
        ...(/^-?\d+$/.test(counts) ? {number: Number(counts)} : counts ? {formula: counts} : {}),
        ...(o.madeForYou ? {madeForYou: true} : {}),
      };
    });
    if (!result.madeForYou) delete result.madeForYou;
    const shownAs = String(v.shownAs ?? '').trim();
    if (shownAs) result.shownAs = shownAs; else delete result.shownAs;
    delete result.askAtStart;
    delete result.choices;
    delete result.min;
    delete result.max;
    if (this.isOption(control)) result.askAtStart = true;
    if (v.type === VariableTypeEnum.Number) {
      const list = String(v.choices ?? '').split(',').map((p: string) => p.trim()).filter((p: string) => p !== '')
        .map(Number);
      if (list.length) result.choices = list;
      if (v.min !== '' && v.min != null) result.min = Number(v.min);
      if (v.max !== '' && v.max != null) result.max = Number(v.max);
    }
    return result;
  }

  private variableGroup(v: VariableDefinition): FormGroup {
    const options = this.fb.array((v.options ?? []).map(o => this.optionGroup(o)));
    this.watchChoices(options);
    return this.fb.group({
      id: [v.id],
      name: [v.name, [Validators.required, (control: AbstractControl) => this.nameTaken(control)]],
      type: [v.type],
      scope: [v.scope],
      shownAs: [v.shownAs ?? ''],
      initialValue: [v.initialValue ?? ''],
      askAtStart: [!!v.askAtStart],
      choices: [(v.choices ?? []).join(', ')],
      min: [v.min ?? ''],
      max: [v.max ?? ''],
      // (counts: what the choice counts as, a number or a formula such as 100 / players(); see save())
      options,
      // v0.49: "made for you" (a variable made at once for a missing name) until it is approved
      madeForYou: [v.madeForYou === true],
      visibility: this.fb.group({
        audiences: [v.visibility?.audiences ?? [AudienceEnum.All]],
        playerIds: [v.visibility?.playerIds ?? []],
        teamIds: [v.visibility?.teamIds ?? []],
      }),
    });
  }
}
