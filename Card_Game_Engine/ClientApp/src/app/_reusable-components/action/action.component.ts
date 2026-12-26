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
import {LooksComponent} from "../looks/looks.component";
import {keepSameList, notUsedWithScope, onlyApplying, pickedVariableScope} from "../_namespace/not-used";

@Component({
  selector: 'app-action',
  imports: [SelectSearchDirective, 
    ReactiveFormsModule,
    MatFormFieldModule,
    MatSelectModule,
    ParameterComponent,
    ClampedSentenceComponent,
    LooksComponent,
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
  private fb = inject(FormBuilder);
  private actionService = inject(ActionService);
  private signalr = inject(SignalRService);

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

  get parametersArray() {
    return this.actionForm().get('parameters') as FormArray;
  }

  isLook(param: AbstractControl): boolean {
    return this.looks.some(look => look.id === param.value?.id);
  }

  ngOnInit(): void {
    this.listenToActions()
    this.updateParameters()
    // v0.53: what the boxes offer follows the variable picked (and a changed variable greys what no longer applies)
    this.parametersArray.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.updateParameters());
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
    // v0.53: the scope of the picked variable (null: none picked yet, or a formula of an unknown kind: all are offered)
    const variableId = definitions?.find(p => p.key === 'variable')?.id;
    const form = this.signalr.createGameForm?.value;
    const scope = variableId == null ? null : pickedVariableScope(
      this.parametersArray.value.find((p: any) => p.id === variableId)?.value, form?.variables ?? [], form?.tables ?? []);
    for (let i = 0; i < this.parametersArray.length; i++) {
      const parameterId = this.parametersArray.at(i).value.id;
      next.push(keepSameList(before[i], onlyApplying(getAvailableParameters(definitions, usedParameters), scope, parameterId)));
      const own = definitions?.find(p => p.id === parameterId);
      notUsed.push(own && parameterId != null ? notUsedWithScope(own, scope) : null);
      if (parameterId != null) usedParameters.add(parameterId);
    }
    this.parameters = next;
    this.notUsed = notUsed;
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
