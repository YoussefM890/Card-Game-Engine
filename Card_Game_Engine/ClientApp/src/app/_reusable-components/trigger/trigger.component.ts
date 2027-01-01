import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {SelectSearchDirective} from '../../shared/directives/select-search.directive';
import {HandedOutService} from '../../shared/places/handed-out.service';
import {Component, OnInit, input, inject, DestroyRef, ElementRef} from '@angular/core';

import {ParameterComponent} from "../parameter/parameter.component";
import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {MatIcon} from "@angular/material/icon";
import {MatFormFieldModule} from "@angular/material/form-field";
import {MatSelectModule} from "@angular/material/select";
import {Trigger} from "./namespace/classes/trigger";
import {Parameter} from "../parameter/namespace/classes/parameter";
import {TriggerParameterEnum} from "../parameter/namespace/enums/parameter.enums";
import {TriggerEnum} from "./namespace/enums/trigger.enum";
import {VariableDefinition, VariableScopeEnum, VariableTypeEnum} from "../../create-game/namespace/classes/variable";
import {getAvailableParameters} from "../_namespace/functions";
import {followChoice, meaningsIn, putSettings, Setting, settingsFor} from "../_namespace/needed-options";
import {ListToObject} from "../../shared/functions/global";
import {TriggerService} from "./namespace/trigger.service";
import {BuilderFeaturesService} from "../../create-game/features/builder-features.service";
import {cellLabelsOf, renderSentence, valueOfVariable} from "../_namespace/sentence";
import {SignalRService} from "../../shared/services/signalr.service";
import {ClampedSentenceComponent} from "../rule/clamped-sentence.component";
import {MissingNameService} from "../../shared/services/missing-name.service";
import {ruleWordsOf} from "../../shared/functions/rule-words";
import {CatalogService} from "../../shared/services/catalog.service";
import {OptionSources} from "../../shared/models/classes/engine-catalog";
import {everyStep} from "../rule/namespace/rule-items";
import {keepSameList, notUsedWith, onlyApplying, pickedVariable} from "../_namespace/not-used";
import {ActionEnum} from "../action/namespace/enums/action.enum";
import {SECONDS, timeLeftOf, timerNamed, usualLeft, whyNever} from "../../shared/table-value/time-left";
import {TimerDefinition} from "../../shared/table-value/timers";

/** v0.53: the Variable trigger's comparisons: not used with "Whenever It Changes". */
const COMPARISONS: number[] = [TriggerParameterEnum.EqualTo, TriggerParameterEnum.NotEqualTo,
  TriggerParameterEnum.LessThan, TriggerParameterEnum.GreaterThan];
/** TriggerBehaviourOptionEnum.WheneverItChanges, and Continuous. */
const WHENEVER = '2';
const CONTINUOUS = '1';

/** The value of the list's last row "+ New player action…" (never a trigger's id: those are numbers). */
const NEW_BUTTON = 'new-player-action';
/** v0.60: the end of one of the game's timers, by its name ("timer:3"), so much time left of it ("left:3"), and a new timer. */
const TIMER = 'timer:', LEFT = 'left:', NEW_TIMER = 'new-timer';
/** v0.63: the list's quiet last line while it leaves out triggers whose feature is off. */
export const MORE_FEATURES = 'more-features';

@Component({
  selector: 'app-trigger',
  imports: [SelectSearchDirective, 
    ParameterComponent,
    ClampedSentenceComponent,
    ReactiveFormsModule,
    MatIcon,
    MatFormFieldModule,
    MatSelectModule,
  ],
  templateUrl: './trigger.component.html',
  styleUrl: './trigger.component.scss'
})
export class TriggerComponent implements OnInit {
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  private fb = inject(FormBuilder);
  private triggerService = inject(TriggerService);
  private signalr = inject(SignalRService);
  private missingNames = inject(MissingNameService);
  private catalog = inject(CatalogService);
  private host: HTMLElement = inject(ElementRef).nativeElement;
  readonly newButton = NEW_BUTTON;
  readonly newTimer = NEW_TIMER;
  readonly moreFeatures = MORE_FEATURES;
  readonly features = inject(BuilderFeaturesService);
  readonly handedOut = inject(HandedOutService);
  /** The trigger that is picked, to know the one before when another is ("+ New player action…" puts it back while its form is open). */
  private picked: unknown = null;
  /** Its options as they were before the last change, to know which choice was changed. */
  private settings: readonly Setting[] = [];

  readonly triggerForm = input<FormGroup>(undefined);
  triggers: Trigger[] = [];
  triggersObject: { [key: string]: Trigger } = {};
  parameters: Parameter[][]
  /** v0.53: per box, why it is greyed ("Not used with Whenever It Changes"), or null when it applies. */
  notUsed: (string | null)[] = [];
  /**
   * v0.53: the rule's own list of items (steps, inner rules, blocks), to tell whether any step changes the variable a
   * Continuous trigger watches. Null for an inner rule (only top-level rules are checked after every action).
   */
  readonly ruleActions = input<AbstractControl | null>(null);

  /**
   * v0.60: each timer's end stands in the list by its name, like the player actions; picked, it is Timer Ends with that timer.
   * A moment before it too: picked, it is Timer Has Time Left with that timer and 10 seconds, to change.
   */
  get timers(): { value: string, display: string }[] {
    return this.gameTimers.filter(t => t?.name?.trim()).flatMap(t => [
      {value: TIMER + t.id, display: `${t.name.trim()} ends (Timer)`, piece: 'timerEnds'},
      {value: LEFT + t.id, display: `${t.name.trim()} has so much time left (Timer)`, piece: 'timeLeft'},
    ]).filter(row => this.handedOut.has('piece:' + row.piece));
  }

  private get gameTimers(): TimerDefinition[] {
    return this.signalr.createGameForm?.value?.timers ?? [];
  }

  private runWhenTimerEnds(timer: string | number) {
    this.runWhen(TriggerEnum.TimerEnds, [[TriggerParameterEnum.Timer, timer]]);
  }

  /** (No timer named: the one of the trigger before stays.) */
  private runWithTimeLeft(timer?: string | number) {
    const of = timer ?? this.parametersArray.value.find((p: any) => Number(p?.id) === TriggerParameterEnum.Timer)?.value;
    this.runWhen(TriggerEnum.TimeLeft, [...timer == null ? [] : [[TriggerParameterEnum.Timer, timer] as [TriggerParameterEnum, string | number]],
      [TriggerParameterEnum.TimeLeft, usualLeft(timerNamed(this.gameTimers, String(of)))], [TriggerParameterEnum.TimeUnit, SECONDS]]);
  }

  /**
   * v0.63: starts with this trigger: its needed options come, empty, and what fits from the one before stays (needed-options.ts).
   * `given`: what the row of the list says already (which timer).
   */
  private runWhen(trigger: any, given: [TriggerParameterEnum, string | number][] = []) {
    const id = this.triggerForm().get('id')!;
    const settings = settingsFor(this.triggersObject[trigger], this.triggersObject[String(this.picked)], this.parametersArray.value,
      meaningsIn(this.signalr.createGameForm?.value));
    for (const [option, value] of given) {
      if (!this.triggersObject[trigger]?.parameters.some(p => p.id === option)) continue; // (not handed out in this lesson)
      const at = settings.findIndex(s => Number(s.id) === option);
      settings.splice(at < 0 ? settings.length : at, at < 0 ? 0 : 1, {id: option, value});
    }
    if (id.value !== trigger) id.setValue(trigger);
    this.picked = trigger;
    this.settings = settings;
    putSettings(this.parametersArray, settings, this.fb);
    this.updateParameters();
  }

  isTimeLeft = (id: any) => Number(id) === TriggerParameterEnum.TimeLeft;

  /** v0.60: a moment the picked timer never comes down to (more than it has, 0, 100 percent): said here at once, as the checker does. */
  get neverNote(): string | null {
    const moment = timeLeftOf(this.triggerForm()?.value);
    const timer = moment && timerNamed(this.gameTimers, moment.timer);
    return timer ? whyNever(timer, moment, this.signalr.createGameForm?.value?.rules ?? []) : null;
  }

  convertToFormGroup(control: AbstractControl): FormGroup {
    return control as FormGroup;
  }

  /** v0.63: its part of the guide (GuideService.show). A player action has the maker's own name: the part about them all. */
  get guidePart(): string | null {
    const trigger = this.triggersObject[this.triggerForm().value.id];
    return trigger ? this.guideOf(trigger) : null;
  }

  guideOf(trigger: { id: unknown, display: string }): string {
    return Number(trigger.id) < 0 ? 'buttons' : 'trigger:' + trigger.display;
  }

  /** The trigger read as a sentence, with the values chosen so far. */
  get sentence(): string {
    // v0.53: a comparison with Whenever It Changes is not used, so the sentence doesn't read it ("Phase is P1_Place")
    const shown = this.whenever ? this.parametersArray.value.filter((p: any) => !COMPARISONS.includes(Number(p?.id))) : this.parametersArray.value;
    return renderSentence(this.triggersObject[this.triggerForm().value.id], shown,
      cellLabelsOf(this.signalr.createGameForm?.value?.grid), true, this.signalr.createGameForm?.value);
  }

  /**
   * v0.50: "Turn = Player 1, On change" while Turn starts as Player 1 never fires at the start of the game, because
   * a starting value is not a change. Said on the trigger, so the creator isn't left wondering (the game check says
   * it too). No setting for it: starting as nobody and setting it at Game Start does the same.
   */
  get startHint(): string | null {
    const form = this.triggerForm();
    if (Number(form?.value?.id) !== TriggerEnum.Variable) return null;
    const params: { id: number, value: any }[] = this.parametersArray.value;
    const valueOf = (id: number) => params.find(p => p.id === id)?.value;
    const behaviour = valueOf(TriggerParameterEnum.TriggerBehavior);
    if (behaviour != null && behaviour !== '' && Number(behaviour) !== 0) return null;
    const wanted = String(valueOf(TriggerParameterEnum.EqualTo) ?? '').trim();
    if (!wanted) return null;
    const variables: VariableDefinition[] = this.signalr.createGameForm?.value?.variables ?? [];
    const variable = variables.find(v => String(v.id) === String(valueOf(TriggerParameterEnum.Variable)));
    if (!variable || Number(variable.scope) === VariableScopeEnum.Card) return null;
    const start = String(variable.initialValue ?? '').trim();
    const same = start === wanted || (start !== '' && !isNaN(Number(start)) && Number(start) === Number(wanted));
    if (!same) return null;
    const equalTo = this.triggersObject[Number(form.value.id)]?.known.find(d => d.id === TriggerParameterEnum.EqualTo);
    const shown = (equalTo && valueOfVariable(equalTo, wanted, params, this.signalr.createGameForm?.value)) || wanted;
    return `${variable.name} starts as ${shown}, so this doesn't fire at the start of the game. Start it as nobody and set it at Game Start.`;
  }

  /**
   * v0.51: the words this trigger gives the rule's formulas, as the engine's catalog says them (Card Moved: moved).
   * The Variable trigger gives changed only for a player's or a side's variable, and not when Continuous (the same
   * rule as the engine's RuleWords).
   */
  get givenWords(): { word: string, note: string }[] {
    const form = this.triggerForm();
    const gives = this.triggersObject[Number(form?.value?.id)]?.gives ?? [];
    const own = ruleWordsOf([form.value], this.signalr.createGameForm?.value?.variables).map(w => w.split(':')[0]);
    return [...gives.filter(g => own.includes(g.word)), ...this.actingWords];
  }

  /**
   * v0.53 (PO: "me" can be read, but nothing said so): who acted, and what they picked. Under Card Moved me is the
   * player who moved the cards; under a button or a player action me is the player who pressed it, and the cards or
   * cell the action asked them to pick are read by their variable (game.Played).
   */
  private get actingWords(): { word: string, note: string }[] {
    const id = Number(this.triggerForm()?.value?.id);
    if (id === TriggerEnum.CardMoved) return [{word: 'me', note: 'the player who moved them'}];
    if (id === TriggerEnum.SeatChanges) return [{word: 'me', note: 'the player of that seat'}];
    if (id === TriggerEnum.TimerEnds) return [{word: 'me', note: 'the player the timer ran for'}];
    if (id === TriggerEnum.TimeLeft) return [{word: 'me', note: 'the player the timer runs for'}];
    if (!(id < 0)) return [];
    const game = this.signalr.createGameForm?.value;
    const manual = (game?.manualTriggers ?? []).find((t: any) => Number(t?.id) === id);
    if (!manual) return [];
    const clicked = Number(manual.startsWith ?? 0) !== 0;
    const words = [{word: 'me', note: clicked ? 'the player who clicked' : 'the player who pressed it'}];
    for (const pick of manual.picks ?? []) {
      const variable = (game?.variables ?? []).find((v: VariableDefinition) => String(v.id) === String(pick?.variable));
      if (!variable) continue;
      words.push({
        word: 'game.' + String(variable.name ?? '').trim().replace(/\s+/g, '_'),
        note: Number(variable.type) === VariableTypeEnum.Cell ? 'the cell they picked' : 'the cards they picked',
      });
    }
    return words;
  }

  /** The Variable trigger set to "Whenever It Changes": it watches every change, so a comparison is not used. */
  get whenever(): boolean {
    const form = this.triggerForm();
    if (Number(form?.value?.id) !== TriggerEnum.Variable) return false;
    const behaviour = this.parametersArray.value.find((p: any) => Number(p?.id) === TriggerParameterEnum.TriggerBehavior)?.value;
    return String(behaviour ?? '').trim() === WHENEVER;
  }

  /**
   * v0.53 (Frontline finding 40, builder prevents): a Continuous rule fires again after every action while its trigger
   * holds. When no step of the rule (inner rules and blocks too) changes the variable the trigger watches, it keeps
   * firing until the engine stops it after 1000 runs. Said beside the trigger; nothing when a step changes it.
   */
  get loopNote(): string | null {
    const items = this.ruleActions();
    const form = this.triggerForm();
    const id = Number(form?.value?.id);
    const definition = this.triggersObject[id];
    const behaviour = definition?.known.find(p => p.key === 'triggerBehavior');
    if (!items || !behaviour) return null;
    const params: { id: number, value: any }[] = this.parametersArray.value;
    const valueOf = (pid: number) => params.find(p => Number(p.id) === pid)?.value;
    if (String(valueOf(behaviour.id) ?? behaviour.defaultValue ?? '').trim() !== CONTINUOUS) return null;

    const variables: VariableDefinition[] = this.signalr.createGameForm?.value?.variables ?? [];
    let watched: VariableDefinition[];
    if (id === TriggerEnum.Variable) {
      const picked = variables.find(v => String(v.id) === String(valueOf(TriggerParameterEnum.Variable) ?? '').trim());
      watched = picked ? [picked] : [];
    } else {
      const box = definition.known.find(p => p.key === 'condition');
      const text = String(box ? valueOf(box.id) ?? '' : '');
      watched = variables.filter(v => readsName(text, v.name));
      // a condition on the cards: a card move may change it, so only the variables are told
    }
    if (!watched.length) return null;

    const steps = everyStep({actions: items.value});
    if (watched.some(v => this.someStepChanges(steps, v))) return null;
    const names = watched.map(v => String(v.name ?? '').trim()).join(' or ');
    return `No step changes ${names}: this rule fires again after every action (the engine stops it after 1000 runs). ` +
      `Add a step that sets ${names} (e.g. Set Variable or Advance Variable) at the end, or choose On Change.`;
  }

  /** Whether a step names this variable in a variable box (a formula there, such as lane.Damage, may name it). */
  private someStepChanges(steps: any[], variable: VariableDefinition): boolean {
    const actions = this.catalog.latest?.actions ?? [];
    for (const step of steps) {
      if (Number(step?.id) === ActionEnum.MoveCard || Number(step?.id) === ActionEnum.ShuffleDeck) continue;
      const definition = actions.find(a => a.id === Number(step?.id));
      for (const box of definition?.parameters ?? []) {
        if (box.optionSource !== OptionSources.Variables || box.key === 'order') continue;
        const given = String((step.parameters ?? []).find((p: any) => Number(p?.id) === box.id)?.value ?? '').trim();
        // (no variable named: Reset Card Variables takes them all; a formula: it may name this one)
        if (given === '') { if (Number(variable.scope) === VariableScopeEnum.Card && box.variableScopes?.includes(VariableScopeEnum.Card)) return true; continue; }
        if (given === String(variable.id) || !/^-?\d+$/.test(given)) return true;
      }
    }
    return false;
  }

  /** (In the tutorial the button is only there when it has something to add.) */
  get optionsLeft(): boolean {
    const used = new Set(this.parametersArray.value.map((p: any) => Number(p.id)));
    return !this.handedOut.given() || !!this.triggersObject[this.triggerForm().value.id]?.parameters.some(p => !used.has(p.id));
  }

  get parametersArray(): FormArray {
    return this.triggerForm().get('parameters') as FormArray;
  }

  ngOnInit(): void {
    this.picked = this.triggerForm().value.id;
    this.settings = this.parametersArray.value;
    this.listenToTriggers()
    this.updateParameters()
    // v0.53: what the boxes offer follows the behaviour picked (a comparison is not used with Whenever It Changes)
    this.parametersArray.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      const before = this.settings;
      this.settings = this.parametersArray.value;
      followChoice(this.parametersArray, this.triggersObject[String(this.picked)], before, this.signalr.createGameForm?.value, this.fb);
      this.updateParameters();
    });
  }

  addParameter() {
    const parameterForm = this.fb.group({
      id: [null, Validators.required],
      value: ['', Validators.required]
    });
    this.parametersArray.push(parameterForm);
    this.updateParameters();
  }

  listenToTriggers() {
    this.triggerService.triggers$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(triggers => {
      this.triggers = triggers.filter(trigger => trigger.offered);
      this.triggersObject = ListToObject(triggers, 'id');
      this.updateParameters()
    });
  }

  removeParameter(index: number) {
    this.parametersArray.removeAt(index);
    this.updateParameters();
  }

  onTriggerChange() {
    const id = this.triggerForm().get('id');
    if (id?.value === MORE_FEATURES) {
      id.setValue(this.picked ?? null);
      return this.features.showList(this.host);
    }
    if (id?.value === NEW_BUTTON) {
      // v0.49: the small form (as for a name typed in a formula); the new action is this rule's trigger once made
      id.setValue(this.picked ?? null);
      const anchor = this.host.querySelector<HTMLElement>('.trigger-select') ?? this.host;
      this.missingNames.openNew('button', anchor, {}, created => this.runWhen(created.item.id));
      return;
    }
    if (id?.value === NEW_TIMER) {
      id.setValue(this.picked ?? null);
      const anchor = this.host.querySelector<HTMLElement>('.trigger-select') ?? this.host;
      this.missingNames.openNew('timer', anchor, {}, created => this.runWhenTimerEnds(created.item.id));
      return;
    }
    if (String(id?.value).startsWith(TIMER)) return this.runWhenTimerEnds(Number(id.value.slice(TIMER.length)));
    if (String(id?.value).startsWith(LEFT)) return this.runWithTimeLeft(Number(id.value.slice(LEFT.length)));
    if (Number(id?.value) === TriggerEnum.TimeLeft) return this.runWithTimeLeft();
    this.runWhen(id?.value);
  }

  updateParameters() {
    const before = this.parameters ?? [];
    const next: Parameter[][] = [];
    const notUsed: (string | null)[] = [];
    const whenever = this.whenever;
    // v0.53: the picked variable (null: none picked yet or unknown: all are offered)
    const definitions = this.triggersObject[this.triggerForm().value.id]?.parameters;
    const variableId = definitions?.find(p => p.key === 'variable')?.id;
    const game = this.signalr.createGameForm?.value;
    const picked = variableId == null ? null : pickedVariable(
      this.parametersArray.value.find((p: any) => Number(p?.id) === variableId)?.value, game?.variables ?? [], game?.tables ?? []);
    let usedParameters = new Set<TriggerParameterEnum>()
    for (let i = 0; i < this.parametersArray.length; i++) {
      const availableParameters = this.triggersObject[this.triggerForm().value.id]?.parameters;
      const parameterId = this.parametersArray.at(i).value.id;
      // v0.53: no comparison is offered while Whenever It Changes is picked; one already set shows greyed
      next.push(keepSameList(before[i], onlyApplying(getAvailableParameters(availableParameters, usedParameters), picked, parameterId)
        .filter(p => !(whenever && COMPARISONS.includes(p.id)) || p.id === parameterId)));
      const own = availableParameters?.find(p => p.id === parameterId);
      notUsed.push(whenever && COMPARISONS.includes(Number(parameterId)) ? 'Not used with Whenever It Changes'
        : own && parameterId != null ? notUsedWith(own, picked) : null);
      if (parameterId != null) usedParameters.add(parameterId);
    }
    this.parameters = next;
    this.notUsed = notUsed;
  }
}

/** v0.53: whether a formula reads a variable by its name (game.Phase, me.Score): the whole name, spaces as underscores. */
function readsName(formula: string, name: string | null | undefined): boolean {
  const text = String(name ?? '').trim();
  if (!text || !formula) return false;
  const escaped = text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&').replace(/[\s_]+/g, '[\\s_]+');
  return new RegExp('(^|[^\\p{L}\\p{N}_])' + escaped + '(?![\\p{L}\\p{N}_])', 'iu').test(formula);
}
