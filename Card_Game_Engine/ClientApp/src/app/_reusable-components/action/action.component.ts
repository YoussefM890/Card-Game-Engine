import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {SelectSearchDirective} from '../../shared/directives/select-search.directive';
import {rowTableMark} from '../../shared/functions/row-table';
import {Component, OnInit, input, inject, DestroyRef, ElementRef} from '@angular/core';

import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {MatFormFieldModule} from "@angular/material/form-field";
import {MatSelectModule} from "@angular/material/select";
import {ParameterComponent} from "../parameter/parameter.component";
import {MatIcon} from "@angular/material/icon";
import {ListToObject} from "../../shared/functions/global";
import {Action} from "./namespace/classes/action";
import {Parameter} from "../parameter/namespace/classes/parameter";
import {ActionParameterEnum} from "../parameter/namespace/enums/parameter.enums";
import {VariableTypeEnum} from "../../create-game/namespace/classes/variable";
import {getAvailableParameters} from "../_namespace/functions";
import {followChoice, meaningsIn, putSettings, Setting, settingsFor} from "../_namespace/needed-options";
import {entryOf, removeField} from "../_namespace/one-field";
import {ActionService} from "./namespace/action.service";
import {BuilderFeaturesService} from "../../create-game/features/builder-features.service";
import {cellLabelsOf, renderSentence} from "../_namespace/sentence";
import {SignalRService} from "../../shared/services/signalr.service";
import {HandedOutService} from "../../shared/places/handed-out.service";
import {ClampedSentenceComponent} from "../rule/clamped-sentence.component";
import {LooksComponent} from "../looks/looks.component";
import {LINE_OF_STEP} from "../../create-game/look-page/card-lines/own-steps";
import {askedByWhoWon, WhoWonComponent} from "./who-won/who-won.component";
import {VoteSettingsComponent} from "./vote-settings/vote-settings.component";
import {askedByVote, ONLY_YES_NO, VOTE_RESULTS, voteOnOf} from "./vote-settings/vote-step";
import {SettingCheckComponent} from "./setting-check.component";
import {keepSameList, notUsedWith, onlyApplying, pickedVariable} from "../_namespace/not-used";

const NO_PARAMETERS: Parameter[] = [];
/** v0.63: the list's quiet last line while it leaves out steps whose feature is off. */
const MORE_FEATURES = 'more-features';

@Component({
  selector: 'app-action',
  imports: [SelectSearchDirective, 
    ReactiveFormsModule,
    MatFormFieldModule,
    MatSelectModule,
    ParameterComponent,
    ClampedSentenceComponent,
    LooksComponent,
    WhoWonComponent,
    VoteSettingsComponent,
    SettingCheckComponent,
    MatIcon,
  ],
  templateUrl: './action.component.html',
  styleUrl: './action.component.scss'
})
export class ActionComponent implements OnInit {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  private host: HTMLElement = inject(ElementRef).nativeElement;
  private fb = inject(FormBuilder);
  private actionService = inject(ActionService);
  private signalr = inject(SignalRService);
  readonly features = inject(BuilderFeaturesService);
  private readonly handedOut = inject(HandedOutService);
  readonly moreFeatures = MORE_FEATURES;
  /** The step that is picked, to know the one before when another is ("+ More in Features…" is no step: it puts this one back). */
  private picked: unknown = null;
  /** Its options as they were before the last change, to know which choice was changed. */
  private settings: readonly Setting[] = [];

  readonly actionForm = input<FormGroup>(undefined);
  actions: Action[] = [];
  actionsObject: { [key: string]: Action } = {};
  parameters: Parameter[][];
  /** v0.53: per box, why it is greyed ("not used with a player variable"), or null when it applies. */
  notUsed: (string | null)[] = [];
  /** v0.56: the action's settings that are only looks: behind the Looks chip, not in the list. */
  looks: Parameter[] = [];

  /** The action read as a sentence, with the values chosen so far. */
  get sentence(): string {
    return renderSentence(this.actionsObject[this.actionForm().value.id], this.parametersArray.value,
      cellLabelsOf(this.signalr.createGameForm?.value?.grid), true,
      this.signalr.createGameForm?.value);
  }

  /** v0.63: its part of the guide (GuideService.show): what stands in the step is looked for there first. */
  get guidePart(): string | null {
    const step = this.actionsObject[this.actionForm().value.id];
    return step ? 'step:' + step.display : null;
  }

  /** What its looks are about: how cards move, the effect of a change; a message explains its own. */
  get looksPart(): string | null {
    return this.looks.some(look => look.key === 'speed') ? 'effects' : this.line ? 'how-cards-move' : null;
  }

  /** What the chosen action takes. */
  get definitions(): Parameter[] {
    return this.actionsObject[this.actionForm().value.id]?.parameters ?? NO_PARAMETERS;
  }

  /** v0.58: a step that can say who won asks it with one choice, instead of three settings in the list of options. */
  get asksWhoWon(): boolean {
    return this.definitions.some(p => p.id === ActionParameterEnum.Winners);
  }

  /** v0.60: a step that calls a vote asks how it is counted, and who sees the votes, in the open. */
  get asksVote(): boolean {
    return this.definitions.some(p => p.id === ActionParameterEnum.ShowVotes);
  }

  /** What "+ New variable…" starts with for the vote's result. */
  get voteResult(): any {
    return VOTE_RESULTS[voteOnOf(this.parametersArray.value, this.signalr.createGameForm?.value?.variables)];
  }

  readonly BACK = ActionParameterEnum.Back;

  /** Whether the step asks a setting at a place of its own (Who won?, the vote's questions): it is no option in the list then. */
  hasItsOwnPlace(parameterId: unknown): boolean {
    return this.asksWhoWon && askedByWhoWon(parameterId) || this.asksVote && askedByVote(parameterId);
  }

  /** End Game's title and text are all "+ Option" has there: with both filled in it would only add an empty row. */
  get optionsLeft(): boolean {
    if (!this.asksWhoWon && !this.handedOut.given()) return true;
    const used = new Set<number>(this.parametersArray.value.map((p: any) => Number(p.id)));
    return this.definitions.some(p => !this.hasItsOwnPlace(p.id) && !used.has(Number(p.id)));
  }

  get parametersArray() {
    return this.actionForm().get('parameters') as FormArray;
  }

  /** v0.59: no number to show changing on a variable of cards or cells, so it isn't offered an effect (one that is set shows). */
  get noEffect(): boolean {
    if (!this.looks.some(p => p.key === 'effect')) return false;
    const settings: any[] = this.parametersArray.value, variable = settings.find(p => p.id === ActionParameterEnum.Variable)?.value;
    const type = (this.signalr.createGameForm?.value.variables ?? []).find((v: any) => String(v.id) === String(variable))?.type;
    return (type === VariableTypeEnum.Cards || type === VariableTypeEnum.Cell) && !settings.some(p => p.id === ActionParameterEnum.Effect);
  }

  /** v0.61: what the cards of this step do, as Look & sound names it. */
  get line(): string | null {
    return LINE_OF_STEP[Number(this.actionForm().value.id)] ?? null;
  }

  isLook(param: AbstractControl): boolean {
    return this.looks.some(look => look.id === param.value?.id);
  }

  /** v0.63: the settings that are one field are one row, the first one's; that row stays whichever of them is written. */
  rowOf(param: AbstractControl): unknown {
    const field = this.fieldOf(param);
    return field ? `${field.key}${this.isShownAbove(param) ? param.value.id : ''}` : param.value.id;
  }

  isShownAbove(param: AbstractControl): boolean {
    const field = this.fieldOf(param);
    return !!field && this.parametersArray.controls.find(other => this.fieldOf(other) === field) !== param;
  }

  private fieldOf(param: AbstractControl) {
    return this.actionsObject[this.actionForm().value.id]?.fields?.find(f => f.settings.includes(Number(param.value?.id ?? NaN)));
  }

  ngOnInit(): void {
    this.picked = this.actionForm().value.id;
    this.settings = this.parametersArray.value;
    this.listenToActions()
    this.updateParameters()
    // v0.53: what the boxes offer follows the variable picked (and a changed variable greys what no longer applies)
    this.parametersArray.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      const before = this.settings;
      this.settings = this.parametersArray.value;
      followChoice(this.parametersArray, this.actionsObject[String(this.picked)], before, this.signalr.createGameForm?.value, this.fb);
      this.updateParameters();
    });
  }

  convertToFormGroup(control: AbstractControl): FormGroup {
    return control as FormGroup;
  }

  addParameter() {
    const parameterForm = this.fb.group({
      id: [null, Validators.required],
      value: ['', Validators.required]
    });
    this.parametersArray.push(parameterForm);
    this.updateParameters();
  }

  updateParameters() {
    const before = this.parameters ?? [];
    const next: Parameter[][] = [];
    const notUsed: (string | null)[] = [];
    let usedParameters = new Set<ActionParameterEnum>()
    const all = this.actionsObject[this.actionForm().value.id]?.parameters;
    const definitions = all?.some(p => p.look) ? all.filter(p => !p.look) : all;
    if (this.looks.length || all !== definitions) this.looks = keepSameList(this.looks, all?.filter(p => p.look) ?? []);
    // v0.53: the picked variable (null: none picked yet, or a formula of an unknown kind: all are offered)
    const variableId = definitions?.find(p => p.key === 'variable')?.id;
    const form = this.signalr.createGameForm?.value;
    const picked = variableId == null ? null : pickedVariable(
      this.parametersArray.value.find((p: any) => p.id === variableId)?.value, form?.variables ?? [], form?.tables ?? []);
    // v0.60: a vote on own choices or a player has no yes or no to say more about
    const idle: unknown[] = this.asksVote && voteOnOf(this.parametersArray.value, form?.variables) !== 'yesno' ? ONLY_YES_NO : [];
    for (let i = 0; i < this.parametersArray.length; i++) {
      const parameterId = this.parametersArray.at(i).value.id;
      const offered = onlyApplying(getAvailableParameters(definitions, usedParameters), picked, parameterId);
      next.push(keepSameList(before[i], this.asksWhoWon || this.asksVote ? offered.filter(p => !this.hasItsOwnPlace(p.id) && (!idle.includes(p.id) || p.id === parameterId)) : offered));
      const own = entryOf(definitions, parameterId);
      notUsed.push(own && parameterId != null ? notUsedWith(own, picked) : null);
      if (parameterId != null) usedParameters.add(own?.id as ActionParameterEnum ?? parameterId);
    }
    this.parameters = next;
    this.notUsed = notUsed;
  }

  removeParameter(index: number) {
    const field = this.fieldOf(this.parametersArray.at(index));
    if (field) removeField(this.parametersArray, field);
    else this.parametersArray.removeAt(index);
    this.updateParameters();
  }

  /** v0.63: with its needed options, empty; what fits from the step before stays (needed-options.ts). */
  onActionChange() {
    const id = this.actionForm().get('id');
    if (id?.value === MORE_FEATURES) {
      id.setValue(this.picked ?? null);
      return this.features.showList(this.host);
    }
    this.settings = settingsFor(this.actionsObject[id?.value], this.actionsObject[String(this.picked)], this.parametersArray.value,
      meaningsIn(this.signalr.createGameForm?.value));
    this.picked = id?.value;
    putSettings(this.parametersArray, this.settings, this.fb);
    this.updateParameters();
  }

  listenToActions() {
    this.actionService.actions$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(actions => {
      this.actions = actions.filter(action => action.offered);
      this.actionsObject = ListToObject(actions, 'id');
      this.updateParameters()
    });
  }

}
