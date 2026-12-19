import {AfterViewInit, ChangeDetectorRef, Component, OnDestroy, OnInit, ViewChild, effect, input, inject} from '@angular/core';
import {rowTableMark} from '../../shared/functions/row-table';
import {ruleWordsMark, ruleWordsOf} from '../../shared/functions/rule-words';

import {AbstractControl, FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";
import {ActionComponent} from "../action/action.component";

import {TriggerComponent} from "../trigger/trigger.component";
import {CdkDragDrop, CdkDropList, DragDropModule, moveItemInArray} from '@angular/cdk/drag-drop';
import {RuleDragDropService} from './rule-drag-drop.service';
import {MatIcon} from "@angular/material/icon";
import {Subscription} from 'rxjs';
import {TextFieldModule} from '@angular/cdk/text-field';
import {MatTooltip} from '@angular/material/tooltip';
import {TriggerService} from '../trigger/namespace/trigger.service';
import {eachField} from '../../create-game/import-rules/game-json';
import {EachRowComponent} from '../each-row/each-row.component';
import {Trigger} from '../trigger/namespace/classes/trigger';
import {cellLabelsOf, renderSentence} from '../_namespace/sentence';
import {SignalRService} from '../../shared/services/signalr.service';
import {FormulaTextComponent} from '../../shared/components/formula-text/formula-text.component';
import {NameUsesService} from '../../shared/services/name-uses.service';

@Component({
  selector: 'app-rule',
  imports: [
    ReactiveFormsModule,
    ActionComponent,
    TriggerComponent,
    DragDropModule,
    MatIcon,
    TextFieldModule,
    MatTooltip,
    FormulaTextComponent,
    EachRowComponent,
  ],
  templateUrl: './rule.component.html',
  styleUrl: './rule.component.scss'
})
export class RuleComponent implements OnInit, OnDestroy, AfterViewInit {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;

  /** v0.51: the words this rule's triggers give its formulas (moved, changed), for every formula field inside (ruleWordsAt). */
  get ruleWords(): string {
    return ruleWordsMark(ruleWordsOf(this.ruleForm()?.get('triggers')?.value, this.signalr.createGameForm?.value?.variables));
  }
  private fb = inject(FormBuilder);
  dragDropService = inject(RuleDragDropService);
  private cdr = inject(ChangeDetectorRef);
  private triggerService = inject(TriggerService);
  private signalr = inject(SignalRService);

  readonly ruleForm = input<FormGroup>(undefined);
  /**
   * v0.48: where the rule is in the game file ("/rules/2", "/rules/2/rules/0"), so a jump to a place inside it
   * opens it, and its steps can be found to scroll to (data-focus).
   */
  readonly place = input<string>('');
  private uses = inject(NameUsesService);
  private readonly opensOnFocus = effect(() => {
    const focus = this.uses.focus();
    const place = this.place();
    if (!focus || !place || !(focus.pointer === place || focus.pointer.startsWith(place + '/'))) return;
    if (this.collapsed) {
      this.collapsed = false;
      this.cdr.markForCheck();
    }
  });
  /** An inner rule (inside another rule): it reads "IF" and can't fold. */
  readonly inner = input(false);
  /** A folded rule shows one summary line. Rules that already have steps start folded. */
  get collapsed(): boolean {
    return this._collapsed;
  }

  set collapsed(value: boolean) {
    this._collapsed = value;
    if (!value) this.bodyBuilt = true;
  }

  private _collapsed = false;
  /**
   * Whether the rule's steps (its triggers, actions and inner rules, with all their inputs) have been built. A
   * folded rule builds them the first time it is opened, then keeps them: a big game's Rules page used to build
   * tens of thousands of hidden elements, which made opening and leaving the page slow.
   */
  bodyBuilt = true;

  private triggerDefinitions: Record<number, Trigger> = {};
  private triggersSub: Subscription;

  triggerDropList?: CdkDropList;
  actionDropList?: CdkDropList;
  ruleDropList?: CdkDropList;

  // The drop lists appear when the rule's steps are built (maybe only when it is first opened): each registers
  // with the drag-and-drop service as it appears, so steps can be dragged between rules.
  @ViewChild('triggerDropList') set triggerDropListQuery(list: CdkDropList | undefined) {
    if (list === this.triggerDropList) return;
    if (this.triggerDropList) this.dragDropService.unregisterTriggerList(this.triggerDropList);
    this.triggerDropList = list;
    if (list) this.dragDropService.registerTriggerList(list);
  }

  @ViewChild('actionDropList') set actionDropListQuery(list: CdkDropList | undefined) {
    if (list === this.actionDropList) return;
    if (this.actionDropList) this.dragDropService.unregisterActionList(this.actionDropList);
    this.actionDropList = list;
    if (list) this.dragDropService.registerActionList(list);
  }

  @ViewChild('ruleDropList') set ruleDropListQuery(list: CdkDropList | undefined) {
    if (list === this.ruleDropList) return;
    if (this.ruleDropList) this.dragDropService.unregisterRuleList(this.ruleDropList);
    this.ruleDropList = list;
    if (list) this.dragDropService.registerRuleList(list);
  }

  // Cached connected lists
  cachedTriggerLists: CdkDropList[] = [];
  cachedActionLists: CdkDropList[] = [];
  cachedRuleLists: CdkDropList[] = [];
  private destroyed = false;

  private listsSub: Subscription;

  /** "When the game starts · 2 actions · 1 inner rule" for a folded rule. */
  get summary(): string {
    const labels = cellLabelsOf(this.signalr.createGameForm?.value?.grid);
    const whens = (this.triggers.value as any[])
      .map(t => renderSentence(this.triggerDefinitions[t.id], t.parameters ?? [], labels, true, this.signalr.createGameForm?.value))
      .filter(Boolean);
    const parts = [whens.length ? 'When ' + lowerFirst(whens.join(' or ')) : 'No trigger yet'];
    const actions = this.actions.length;
    const inner = this.rules.length;
    parts.push(`${actions} ${actions === 1 ? 'action' : 'actions'}`);
    if (inner) parts.push(`${inner} inner ${inner === 1 ? 'rule' : 'rules'}`);
    return parts.join(' · ');
  }

  get actions(): FormArray {
    return this.ruleForm().get('actions') as FormArray;
  }

  get triggers(): FormArray {
    return this.ruleForm().get('triggers') as FormArray;
  }

  get rules(): FormArray {
    return this.ruleForm().get('rules') as FormArray;
  }

  ngOnInit(): void {
    this.collapsed = !this.inner() && (this.triggers.length > 0 || this.actions.length > 0 || this.rules.length > 0);
    this.bodyBuilt = !this.collapsed;
    this.triggersSub = this.triggerService.triggers$.subscribe(triggers => {
      this.triggerDefinitions = Object.fromEntries(triggers.map(t => [t.id, t]));
    });
    // Subscribe to list changes
    this.listsSub = this.dragDropService.listsChanged$.subscribe(() => {
      this.updateCachedLists();
      this.cdr.detectChanges();
    });
  }

  ngAfterViewInit(): void {
    // The drop lists registered themselves as they appeared (the @ViewChild setters). Use setTimeout to avoid ExpressionChangedAfterItHasBeenCheckedError
    setTimeout(() => {
      if (this.destroyed) return;
      this.updateCachedLists();
      this.cdr.detectChanges();
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.triggersSub?.unsubscribe();
    // Stop listening first: a rule being removed must not redraw itself for the lists it removes.
    this.listsSub?.unsubscribe();
    // Unregister drop lists when component is destroyed
    if (this.triggerDropList) {
      this.dragDropService.unregisterTriggerList(this.triggerDropList);
    }
    if (this.actionDropList) {
      this.dragDropService.unregisterActionList(this.actionDropList);
    }
    if (this.ruleDropList) {
      this.dragDropService.unregisterRuleList(this.ruleDropList);
    }
  }

  updateCachedLists(): void {
    this.cachedTriggerLists = this.dragDropService.getTriggerLists().filter(list => list !== this.triggerDropList);
    this.cachedActionLists = this.dragDropService.getActionLists().filter(list => list !== this.actionDropList);
    this.cachedRuleLists = this.dragDropService.getRuleLists().filter(list => list !== this.ruleDropList);
  }

  convertToFormGroup(control: AbstractControl): FormGroup {
    return control as FormGroup;
  }

  addTrigger() {
    const triggerForm = this.fb.group({
      id: [null, Validators.required],
      parameters: this.fb.array([])
    });
    this.triggers.push(triggerForm);
  }

  /** "Finish first" is on for this rule (rules saved before v0.30 have no control yet: off). */
  get finishFirst(): boolean {
    return !!this.ruleForm().get('finishFirst')?.value;
  }

  toggleFinishFirst() {
    const control = this.ruleForm().get('finishFirst');
    if (control) control.setValue(!control.value);
    else this.ruleForm().addControl('finishFirst', new FormControl(true));
    this.ruleForm().markAsDirty();
  }

  addInnerRule() {
    const ruleForm = this.fb.group({
      description: [''],
      finishFirst: [false],
      triggers: this.fb.array([]),
      rules: this.fb.array([]),
      actions: this.fb.array([])
    });
    this.rules.push(ruleForm);
  }

  addAction() {
    const actionForm = this.fb.group({
      id: [null, Validators.required],
      parameters: this.fb.array([])
    });
    this.actions.push(actionForm);
  }

  removeTrigger(index: number) {
    this.triggers.removeAt(index);
  }

  removeInnerRule(index: number) {
    this.rules.removeAt(index);
  }

  removeAction(index: number) {
    this.actions.removeAt(index);
  }

  duplicateTrigger(index: number) {
    const triggerToDuplicate = this.triggers.at(index);
    const duplicatedTrigger = this.fb.group({
      id: [triggerToDuplicate.value.id, Validators.required],
      parameters: this.fb.array(
        triggerToDuplicate.value.parameters.map((param: any) =>
          this.fb.group({
            id: [param.id, Validators.required],
            value: [param.value, Validators.required]
          })
        )
      )
    });
    this.triggers.insert(index + 1, duplicatedTrigger);
  }

  duplicateInnerRule(index: number) {
    const ruleToDuplicate = this.rules.at(index);
    const duplicatedRule = this.duplicateRuleRecursive(ruleToDuplicate.value);
    this.rules.insert(index + 1, duplicatedRule);
  }

  duplicateAction(index: number) {
    const actionToDuplicate = this.actions.at(index);
    const duplicatedAction = this.fb.group({
      id: [actionToDuplicate.value.id, Validators.required],
      ...eachField(actionToDuplicate.value),
      parameters: this.fb.array(
        actionToDuplicate.value.parameters.map((param: any) =>
          this.fb.group({
            id: [param.id, Validators.required],
            value: [param.value, Validators.required]
          })
        )
      )
    });
    this.actions.insert(index + 1, duplicatedAction);
  }

  // Drag and drop handlers
  onTriggerDrop(event: CdkDragDrop<FormArray>) {
    if (event.previousContainer === event.container) {
      // Reorder within the same list
      moveItemInArray(
        event.container.data.controls,
        event.previousIndex,
        event.currentIndex
      );
    } else {
      // Move between different lists
      const item = event.previousContainer.data.at(event.previousIndex);
      event.previousContainer.data.removeAt(event.previousIndex);
      event.container.data.insert(event.currentIndex, item);
    }
    // Update form validity
    event.container.data.updateValueAndValidity();
    if (event.previousContainer !== event.container) {
      event.previousContainer.data.updateValueAndValidity();
    }
  }

  onActionDrop(event: CdkDragDrop<FormArray>) {
    if (event.previousContainer === event.container) {
      moveItemInArray(
        event.container.data.controls,
        event.previousIndex,
        event.currentIndex
      );
    } else {
      const item = event.previousContainer.data.at(event.previousIndex);
      event.previousContainer.data.removeAt(event.previousIndex);
      event.container.data.insert(event.currentIndex, item);
    }
    event.container.data.updateValueAndValidity();
    if (event.previousContainer !== event.container) {
      event.previousContainer.data.updateValueAndValidity();
    }
  }

  onRuleDrop(event: CdkDragDrop<FormArray>) {
    if (event.previousContainer === event.container) {
      moveItemInArray(
        event.container.data.controls,
        event.previousIndex,
        event.currentIndex
      );
    } else {
      const item = event.previousContainer.data.at(event.previousIndex);
      event.previousContainer.data.removeAt(event.previousIndex);
      event.container.data.insert(event.currentIndex, item);
    }
    event.container.data.updateValueAndValidity();
    if (event.previousContainer !== event.container) {
      event.previousContainer.data.updateValueAndValidity();
    }

    // FIX: Force update connected lists after rule moves
    // This ensures nested rules can be moved to other locations
    setTimeout(() => {
      this.dragDropService.notifyChange();
    }, 0);
  }

  getConnectedTriggerLists(): CdkDropList[] {
    return this.cachedTriggerLists;
  }

  getConnectedActionLists(): CdkDropList[] {
    return this.cachedActionLists;
  }

  getConnectedRuleLists(): CdkDropList[] {
    // The cached lists, as for triggers and actions: they follow every change of the lists (listsChanged$, which a
    // rule moved between rules also sends). Read fresh from the service, a rule drawn before others unfolded saw
    // the lists grow while the page was still being drawn (NG0100 when many rules unfolded at once).
    return this.cachedRuleLists;
  }

  private duplicateRuleRecursive(ruleValue: any): FormGroup {
    return this.fb.group({
      description: [ruleValue.description ?? ''],
      finishFirst: [!!ruleValue.finishFirst],
      ...eachField(ruleValue),
      triggers: this.fb.array(
        (ruleValue.triggers || []).map((trigger: any) =>
          this.fb.group({
            id: [trigger.id, Validators.required],
            parameters: this.fb.array(
              (trigger.parameters || []).map((param: any) =>
                this.fb.group({
                  id: [param.id, Validators.required],
                  value: [param.value, Validators.required]
                })
              )
            )
          })
        )
      ),
      rules: this.fb.array(
        (ruleValue.rules || []).map((rule: any) => this.duplicateRuleRecursive(rule))
      ),
      actions: this.fb.array(
        (ruleValue.actions || []).map((action: any) =>
          this.fb.group({
            ...eachField(action),
            id: [action.id, Validators.required],
            parameters: this.fb.array(
              (action.parameters || []).map((param: any) =>
                this.fb.group({
                  id: [param.id, Validators.required],
                  value: [param.value, Validators.required]
                })
              )
            )
          })
        )
      )
    });
  }
}

/** "A card is moved" → "a card is moved"; a short name in capitals or with a number ("P1 Deck", "UI") stays. */
function lowerFirst(text: string): string {
  return text.length > 1 && !/^.[\p{Lu}\p{N}]/u.test(text) ? text[0].toLowerCase() + text.slice(1) : text;
}
