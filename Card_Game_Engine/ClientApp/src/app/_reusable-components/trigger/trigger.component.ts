import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {SelectSearchDirective} from '../../shared/directives/select-search.directive';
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
import {VariableDefinition, VariableScopeEnum} from "../../create-game/namespace/classes/variable";
import {getAvailableParameters} from "../_namespace/functions";
import {clearFormArray, ListToObject} from "../../shared/functions/global";
import {TriggerService} from "./namespace/trigger.service";
import {cellLabelsOf, renderSentence, valueOfVariable} from "../_namespace/sentence";
import {SignalRService} from "../../shared/services/signalr.service";
import {ClampedSentenceComponent} from "../rule/clamped-sentence.component";
import {MissingNameService} from "../../shared/services/missing-name.service";
import {ruleWordsOf} from "../../shared/functions/rule-words";

/** The value of the list's last row "+ New player action…" (never a trigger's id: those are numbers). */
const NEW_BUTTON = 'new-player-action';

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
  private host: HTMLElement = inject(ElementRef).nativeElement;
  readonly newButton = NEW_BUTTON;
  /** The trigger before the list was opened ("+ New player action…" puts it back while its form is open). */
  private triggerBefore: unknown = null;

  rememberTrigger(opened: boolean) {
    if (opened) this.triggerBefore = this.triggerForm().get('id')?.value;
  }

  readonly triggerForm = input<FormGroup>(undefined);
  triggers: Trigger[] = [];
  triggersObject: { [key: string]: Trigger } = {};
  parameters: Parameter[][]

  convertToFormGroup(control: AbstractControl): FormGroup {
    return control as FormGroup;
  }

  /** The trigger read as a sentence, with the values chosen so far. */
  get sentence(): string {
    return renderSentence(this.triggersObject[this.triggerForm().value.id], this.parametersArray.value,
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
    const equalTo = this.triggersObject[Number(form.value.id)]?.parameters.find(d => d.id === TriggerParameterEnum.EqualTo);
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
    if (!gives.length) return [];
    const own = ruleWordsOf([form.value], this.signalr.createGameForm?.value?.variables).map(w => w.split(':')[0]);
    return gives.filter(g => own.includes(g.word));
  }

  get parametersArray(): FormArray {
    return this.triggerForm().get('parameters') as FormArray;
  }

  ngOnInit(): void {
    this.listenToTriggers()
    this.updateParameters()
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
      this.triggers = triggers;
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
    if (id?.value === NEW_BUTTON) {
      // v0.49: the small form (as for a name typed in a formula); the new action is this rule's trigger once made
      id.setValue(this.triggerBefore ?? null);
      const anchor = this.host.querySelector<HTMLElement>('.trigger-select') ?? this.host;
      this.missingNames.openNew('button', anchor, {}, created => {
        id.setValue(created.item.id);
        clearFormArray(this.parametersArray);
        this.updateParameters();
      });
      return;
    }
    clearFormArray(this.parametersArray);
    this.updateParameters();
  }

  updateParameters() {
    this.parameters = []
    let usedParameters = new Set<TriggerParameterEnum>()
    for (let i = 0; i < this.parametersArray.length; i++) {
      const availableParameters = this.triggersObject[this.triggerForm().value.id]?.parameters;
      this.parameters.push(getAvailableParameters(availableParameters, usedParameters));
      const parameterId = this.parametersArray.at(i).value.id;
      if (parameterId != null) usedParameters.add(parameterId);
    }
  }
}
