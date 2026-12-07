import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {Component, OnInit, input, inject, DestroyRef} from '@angular/core';

import {ParameterComponent} from "../parameter/parameter.component";
import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {MatIcon} from "@angular/material/icon";
import {MatFormFieldModule} from "@angular/material/form-field";
import {MatSelectModule} from "@angular/material/select";
import {Trigger} from "./namespace/classes/trigger";
import {Parameter} from "../parameter/namespace/classes/parameter";
import {TriggerParameterEnum} from "../parameter/namespace/enums/parameter.enums";
import {getAvailableParameters} from "../_namespace/functions";
import {clearFormArray, ListToObject} from "../../shared/functions/global";
import {TriggerService} from "./namespace/trigger.service";
import {cellLabelsOf, renderSentence} from "../_namespace/sentence";
import {SignalRService} from "../../shared/services/signalr.service";
import {FormulaTextComponent} from "../../shared/components/formula-text/formula-text.component";

@Component({
  selector: 'app-trigger',
  imports: [
    ParameterComponent,
    FormulaTextComponent,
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
      cellLabelsOf(this.signalr.createGameForm?.value?.grid), true);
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
