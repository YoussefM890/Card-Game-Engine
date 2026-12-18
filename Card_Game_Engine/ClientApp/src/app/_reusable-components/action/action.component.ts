import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {SelectSearchDirective} from '../../shared/directives/select-search.directive';
import {rowTableMark} from '../../shared/functions/row-table';
import {Component, OnInit, input, inject, DestroyRef} from '@angular/core';

import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {MatFormFieldModule} from "@angular/material/form-field";
import {MatSelectModule} from "@angular/material/select";
import {ParameterComponent} from "../parameter/parameter.component";
import {MatIcon} from "@angular/material/icon";
import {clearFormArray, ListToObject} from "../../shared/functions/global";
import {Action} from "./namespace/classes/action";
import {Parameter} from "../parameter/namespace/classes/parameter";
import {ActionParameterEnum} from "../parameter/namespace/enums/parameter.enums";
import {getAvailableParameters} from "../_namespace/functions";
import {ActionService} from "./namespace/action.service";
import {cellLabelsOf, renderSentence} from "../_namespace/sentence";
import {SignalRService} from "../../shared/services/signalr.service";
import {ClampedSentenceComponent} from "../rule/clamped-sentence.component";
import {EachRowComponent} from '../each-row/each-row.component';

@Component({
  selector: 'app-action',
  imports: [SelectSearchDirective, 
    ReactiveFormsModule,
    MatFormFieldModule,
    MatSelectModule,
    ParameterComponent,
    ClampedSentenceComponent,
    MatIcon,
    EachRowComponent,
  ],
  templateUrl: './action.component.html',
  styleUrl: './action.component.scss'
})
export class ActionComponent implements OnInit {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
  /** Ends the subscriptions below when this goes away (they'd otherwise keep running for the app's lifetime). */
  private destroyRef = inject(DestroyRef);
  private fb = inject(FormBuilder);
  private actionService = inject(ActionService);
  private signalr = inject(SignalRService);

  readonly actionForm = input<FormGroup>(undefined);
  actions: Action[] = [];
  actionsObject: { [key: string]: Action } = {};
  parameters: Parameter[][];

  /** The action read as a sentence, with the values chosen so far. */
  get sentence(): string {
    return renderSentence(this.actionsObject[this.actionForm().value.id], this.parametersArray.value,
      cellLabelsOf(this.signalr.createGameForm?.value?.grid), true,
      this.signalr.createGameForm?.value);
  }

  get parametersArray() {
    return this.actionForm().get('parameters') as FormArray;
  }

  ngOnInit(): void {
    this.listenToActions()
    this.updateParameters()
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
    this.parameters = []
    let usedParameters = new Set<ActionParameterEnum>()
    for (let i = 0; i < this.parametersArray.length; i++) {
      const availableParameters = this.actionsObject[this.actionForm().value.id]?.parameters;
      this.parameters.push(getAvailableParameters(availableParameters, usedParameters));
      const parameterId = this.parametersArray.at(i).value.id;
      if (parameterId != null) usedParameters.add(parameterId);
    }
  }

  removeParameter(index: number) {
    this.parametersArray.removeAt(index);
    this.updateParameters();
  }

  onActionChange() {
    clearFormArray(this.parametersArray);
    this.updateParameters();
  }

  listenToActions() {
    this.actionService.actions$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(actions => {
      this.actions = actions;
      this.actionsObject = ListToObject(actions, 'id');
      this.updateParameters()
    });
  }

}
