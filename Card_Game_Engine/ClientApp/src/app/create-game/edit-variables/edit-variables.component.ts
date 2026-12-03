import {Component, DestroyRef, inject} from '@angular/core';
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {debounceTime, Subject} from "rxjs";
import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {MAT_DIALOG_DATA, MatDialogRef} from "@angular/material/dialog";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {MatFormField, MatHint, MatLabel} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatOption, MatSelect} from "@angular/material/select";
import {MatTooltip} from "@angular/material/tooltip";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {
  AudienceEnum,
  audienceOptions,
  VariableDefinition,
  VariableScopeEnum,
  variableScopeOptions,
  VariableTypeEnum,
  variableTypeOptions
} from "../namespace/classes/variable";
import {validateForm} from "../../shared/functions/global";
import {CdkDragDrop, DragDropModule} from "@angular/cdk/drag-drop";
import {GameCheckService} from "../../shared/services/game-check.service";
import {Card as DeckCard} from "../namespace/classes/card";

/** One row of the card values table: one copy of a card in the deck. */
interface CardRow {
  /** Position in the starting deck. */
  index: number;
  name: string;
  /** Values by variable id, as players read them. */
  values: Record<number, string>;
}

export interface EditVariablesData {
  /** The starting deck: the card values table has a row per card, and values typed by hand are kept on it. */
  startingDeck: DeckCard[];
  variables: VariableDefinition[];
  players: { id: number, role: string }[];
  /** The creator-made teams (players on their own are picked as specific players). */
  teams: { value: number, display: string }[];
  /** Teams feature on: offer team scope and team audiences. */
  teamsEnabled: boolean;
}

/** What the dialog closes with: the definitions, and the deck with the card values typed by hand. */
export interface EditVariablesResult {
  variables: VariableDefinition[];
  startingDeck: DeckCard[];
}

/** Lets the creator define the game's variables and see every card's card variable values. */
@Component({
  selector: 'app-edit-variables',
  imports: [
    ReactiveFormsModule, MatButton, MatIconButton, MatIcon, MatFormField, MatHint, MatLabel, MatInput, MatSelect,
    MatOption, MatTooltip, DialogHeaderComponent, DragDropModule,
  ],
  templateUrl: './edit-variables.component.html',
  styleUrl: './edit-variables.component.scss'
})
export class EditVariablesComponent {
  data = inject<EditVariablesData>(MAT_DIALOG_DATA);
  private fb = inject(FormBuilder);
  private checker = inject(GameCheckService);
  private destroyRef = inject(DestroyRef);
  private dialogRef = inject<MatDialogRef<EditVariablesComponent, EditVariablesResult>>(MatDialogRef);

  readonly typeOptions = variableTypeOptions;
  readonly scopeOptions;
  readonly audienceOptions;
  readonly types = VariableTypeEnum;
  readonly scopes = VariableScopeEnum;
  readonly audiences = AudienceEnum;
  readonly form: FormGroup;

  /** A card holds a number, a yes/no or a choice; players and player lists make no sense for a card. */
  readonly cardTypeOptions = variableTypeOptions.filter(o =>
    o.value !== VariableTypeEnum.Player && o.value !== VariableTypeEnum.PlayerList);

  /** The card values table: every deck card's value of every card variable, worked out by the server. */
  cardTable = {
    loading: false,
    columns: [] as { id: number, name: string }[],
    rows: [] as CardRow[],
    problems: [] as string[],
  };

  /** Card values typed by hand ("pinned"): deck position → variable id → value. They win over the formula. */
  private readonly pins: Record<number, Record<number, string>> = {};
  private readonly refreshes = new Subject<void>();
  private requestNo = 0;

  constructor() {
    // Team choices only make sense when the Teams feature is on (or a variable already uses them).
    const usesTeams = this.data.teamsEnabled || this.data.variables.some(v =>
      v.scope === VariableScopeEnum.Team ||
      v.visibility?.audiences?.some(a => a === AudienceEnum.OwnersTeam || a === AudienceEnum.SpecificTeams));
    this.scopeOptions = variableScopeOptions.filter(o => usesTeams || o.value !== VariableScopeEnum.Team);
    this.audienceOptions = audienceOptions.filter(o =>
      usesTeams || (o.value !== AudienceEnum.OwnersTeam && o.value !== AudienceEnum.SpecificTeams));

    this.form = this.fb.group({variables: this.fb.array([])});
    for (const variable of this.data.variables) this.variablesArray.push(this.variableGroup(variable));
    for (const variable of this.variablesArray.controls) {
      const audiences = variable.get('visibility.audiences');
      this.lastAudiences.set(audiences, audiences.value ?? []);
      this.lastScopes.set(variable, variable.get('scope').value);
    }

    // The table follows every change (formulas, exceptions, new card variables, pins), like a spreadsheet.
    this.data.startingDeck.forEach((card, index) => {
      if (card.values && Object.keys(card.values).length) this.pins[index] = {...card.values};
    });
    this.refreshes.pipe(debounceTime(400), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.refreshCardValues());
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.refreshes.next());
    this.refreshCardValues();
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

  /**
   * Drops audiences the new scope doesn't offer (e.g. "its owner" when switching to Game). A card variable
   * gets a card type and isn't shown to players; leaving the card scope drops its exceptions.
   */
  onScopeChange(variable: AbstractControl) {
    const control = variable.get('visibility.audiences');
    const wasCard = this.lastScopes.get(variable) === VariableScopeEnum.Card;
    this.lastScopes.set(variable, variable.get('scope').value);
    if (this.isCard(variable)) {
      const type: VariableTypeEnum = variable.get('type').value;
      if (type === VariableTypeEnum.Player || type === VariableTypeEnum.PlayerList) {
        variable.get('type').setValue(VariableTypeEnum.Number);
        this.onTypeChange(variable);
      }
      control.setValue([]);
      this.lastAudiences.set(control, []);
      return;
    }

    this.exceptions(variable).clear();
    const allowed = new Set(this.audiencesFor(variable).map(o => o.value));
    const kept = (control.value ?? []).filter((a: AudienceEnum) => allowed.has(a));
    // A card variable had no audiences: show it to everyone again when it stops being one.
    control.setValue(wasCard ? [AudienceEnum.All] : kept);
    this.lastAudiences.set(control, control.value);
  }

  /** Each variable's scope before the latest change, to tell when it stops being a card variable. */
  private readonly lastScopes = new WeakMap<AbstractControl, VariableScopeEnum>();

  isCard(variable: AbstractControl): boolean {
    return variable.get('scope').value === VariableScopeEnum.Card;
  }

  exceptions(variable: AbstractControl): FormArray {
    return variable.get('exceptions') as FormArray;
  }

  addException(variable: AbstractControl, when = '', value = '') {
    this.exceptions(variable).push(this.fb.group({when: [when, Validators.required], value: [value]}));
  }

  removeException(variable: AbstractControl, index: number) {
    this.exceptions(variable).removeAt(index);
  }

  hasCardVariables(): boolean {
    return this.variablesArray.controls.some(v => this.isCard(v));
  }

  /** Asks the server for every card variable's value on every deck card (the same engine as the game). */
  async refreshCardValues() {
    if (!this.hasCardVariables() || this.data.startingDeck.length === 0) {
      this.cardTable = {loading: false, columns: [], rows: [], problems: []};
      return;
    }
    const requestNo = ++this.requestNo;
    this.cardTable.loading = true;
    const result = await this.checker.cardValues({
      players: this.data.players,
      startingDeck: this.deckWithPins(),
      variables: this.variablesArray.value,
    });
    if (requestNo !== this.requestNo) return; // a newer edit asked again
    const copies = new Map<string, number>();
    const total = new Map<string, number>();
    for (const card of result.cards) total.set(card.name, (total.get(card.name) ?? 0) + 1);
    this.cardTable = {
      loading: false,
      columns: result.variables,
      rows: result.cards.map(card => {
        const copy = (copies.get(card.name) ?? 0) + 1;
        copies.set(card.name, copy);
        // Copies of the same card are told apart by number: they can have different pinned values.
        return {index: card.index, name: (total.get(card.name) ?? 0) > 1 ? `${card.name} #${copy}` : card.name, values: card.values};
      }),
      problems: result.problems,
    };
  }

  isPinned(row: CardRow, variableId: number): boolean {
    return this.pins[row.index]?.[variableId] !== undefined;
  }

  /** Types a value for one card (pins it); an empty value lets the formula decide again. */
  setPin(row: CardRow, variableId: number, value: string) {
    const trimmed = value.trim();
    if (trimmed === '') {
      if (this.pins[row.index]) delete this.pins[row.index][variableId];
    } else {
      (this.pins[row.index] ??= {})[variableId] = trimmed;
    }
    this.refreshes.next();
  }

  /** How many cards have a value typed by hand for this variable. */
  pinCount(variable: AbstractControl): number {
    const id = variable.value.id;
    return Object.values(this.pins).filter(p => p[id] !== undefined).length;
  }

  /** The deck with each card's pinned values (only for variables that are still card variables). */
  private deckWithPins(): DeckCard[] {
    const cardIds = new Set(this.variablesArray.value
      .filter((v: VariableDefinition) => v.scope === VariableScopeEnum.Card).map((v: VariableDefinition) => v.id));
    return this.data.startingDeck.map((card, index) => {
      const kept = Object.entries(this.pins[index] ?? {}).filter(([id]) => cardIds.has(Number(id)));
      const plain: DeckCard = {...card};
      delete plain.values;
      return kept.length ? {...plain, values: Object.fromEntries(kept)} : plain;
    });
  }

  isHidden(variable: AbstractControl): boolean {
    return (variable.get('visibility.audiences').value ?? []).length === 0;
  }

  addVariable() {
    const ids = this.variablesArray.value.map((v: VariableDefinition) => v.id);
    const id = ids.length > 0 ? Math.max(...ids) + 1 : 1;
    const group = this.variableGroup({
      id, name: 'Variable ' + id, type: VariableTypeEnum.Number, scope: 0, initialValue: '0', options: [],
      visibility: {audiences: [AudienceEnum.All], playerIds: [], teamIds: []},
    });
    this.lastAudiences.set(group.get('visibility.audiences'), [AudienceEnum.All]);
    this.lastScopes.set(group, VariableScopeEnum.Game);
    this.variablesArray.push(group);
  }

  removeVariable(index: number) {
    this.variablesArray.removeAt(index);
  }

  /** Gives a new type a sensible starting value (and choices for a Choice variable). */
  onTypeChange(variable: AbstractControl) {
    const type: VariableTypeEnum = variable.get('type').value;
    const initial = variable.get('initialValue');
    switch (type) {
      case VariableTypeEnum.Number:
        initial.setValue('0');
        break;
      case VariableTypeEnum.Boolean:
        initial.setValue('false');
        break;
      case VariableTypeEnum.Enum:
        if (this.options(variable).length === 0) {
          this.addOption(variable);
          this.addOption(variable);
        }
        initial.setValue(String(this.options(variable).at(0).value.id));
        break;
      case VariableTypeEnum.Player:
        initial.setValue(this.data.players.length ? String(this.data.players[0].id) : '');
        break;
      case VariableTypeEnum.PlayerList:
        // Seating order is the usual starting turn order.
        initial.setValue(this.data.players.map(p => p.id).join(','));
        break;
    }
  }

  addOption(variable: AbstractControl) {
    const options = this.options(variable);
    const ids = options.value.map((o: any) => o.id);
    const id = ids.length > 0 ? Math.max(...ids) + 1 : 1;
    options.push(this.fb.group({id: [id], name: ['Choice ' + id, Validators.required]}));
  }

  removeOption(variable: AbstractControl, index: number) {
    const options = this.options(variable);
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

  save() {
    if (!validateForm(this.form)) return;
    this.dialogRef.close({variables: this.variablesArray.value, startingDeck: this.deckWithPins()});
  }

  private variableGroup(v: VariableDefinition): FormGroup {
    return this.fb.group({
      id: [v.id],
      name: [v.name, Validators.required],
      type: [v.type],
      scope: [v.scope],
      initialValue: [v.initialValue ?? ''],
      options: this.fb.array((v.options ?? []).map(o =>
        this.fb.group({id: [o.id], name: [o.name, Validators.required]}))),
      visibility: this.fb.group({
        audiences: [v.visibility?.audiences ?? [AudienceEnum.All]],
        playerIds: [v.visibility?.playerIds ?? []],
        teamIds: [v.visibility?.teamIds ?? []],
      }),
      exceptions: this.fb.array((v.exceptions ?? []).map(e =>
        this.fb.group({when: [e.when, Validators.required], value: [e.value]}))),
    });
  }
}
