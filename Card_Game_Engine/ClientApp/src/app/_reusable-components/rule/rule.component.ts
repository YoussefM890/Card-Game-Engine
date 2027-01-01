import {AfterViewInit, ChangeDetectorRef, Component, ElementRef, OnDestroy, OnInit, ViewChild, effect, input, inject} from '@angular/core';
import {rowNameMark, rowTableMark} from '../../shared/functions/row-table';
import {RowNameComponent} from '../each-row/row-name.component';
import {ruleWordsMark, ruleWordsOf} from '../../shared/functions/rule-words';

import {AbstractControl, FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators} from "@angular/forms";

import {TriggerComponent} from "../trigger/trigger.component";
import {CdkDragDrop, CdkDropList, DragDropModule, moveItemInArray} from '@angular/cdk/drag-drop';
import {RuleDragDropService} from './rule-drag-drop.service';
import {MatIcon} from "@angular/material/icon";
import {Subscription} from 'rxjs';
import {CdkTextareaAutosize, TextFieldModule} from '@angular/cdk/text-field';
import {MatTooltip} from '@angular/material/tooltip';
import {TriggerService} from '../trigger/namespace/trigger.service';
import {RuleItemsComponent} from './rule-items.component';
import {innerRulesOf, renameRowUses, stepsOf, turnOtherwiseOff} from './namespace/rule-items';
import {EachRowComponent} from '../each-row/each-row.component';
import {BuilderFeaturesService} from '../../create-game/features/builder-features.service';
import {Trigger} from '../trigger/namespace/classes/trigger';
import {cellLabelsOf, renderSentence} from '../_namespace/sentence';
import {SignalRService} from '../../shared/services/signalr.service';
import {FormulaTextComponent} from '../../shared/components/formula-text/formula-text.component';
import {NameUsesService} from '../../shared/services/name-uses.service';

@Component({
  selector: 'app-rule',
  imports: [RowNameComponent, 
    ReactiveFormsModule,
    TriggerComponent,
    DragDropModule,
    MatIcon,
    TextFieldModule,
    MatTooltip,
    FormulaTextComponent,
    EachRowComponent,
    RuleItemsComponent,
  ],
  templateUrl: './rule.component.html',
  styleUrl: './rule.component.scss'
})
export class RuleComponent implements OnInit, OnDestroy, AfterViewInit {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
  readonly rowNameMark = rowNameMark;

  /** v0.51: the words this rule's triggers give its formulas (moved, changed), for every formula field inside (ruleWordsAt). */
  get ruleWords(): string {
    return ruleWordsMark(ruleWordsOf(this.ruleForm()?.get('triggers')?.value, this.signalr.createGameForm?.value?.variables));
  }
  private fb = inject(FormBuilder);
  dragDropService = inject(RuleDragDropService);
  readonly features = inject(BuilderFeaturesService);
  private cdr = inject(ChangeDetectorRef);
  private triggerService = inject(TriggerService);
  private signalr = inject(SignalRService);

  readonly ruleForm = input<FormGroup>(undefined);
  /**
   * v0.48: where the rule is in the game file ("/rules/2", v0.52 "/rules/2/actions/3/rule"), so a jump to a place inside it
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
  /** v0.52, an inner rule: the item above it is an inner rule too, so it can be "Otherwise". */
  readonly canOtherwise = input(false);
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
   * Whether the rule's steps (its triggers and its list, with all their inputs) have been built. A
   * folded rule builds them the first time it is opened, then keeps them: a big game's Rules page used to build
   * tens of thousands of hidden elements, which made opening and leaving the page slow.
   */
  bodyBuilt = true;

  private triggerDefinitions: Record<number, Trigger> = {};
  private triggersSub: Subscription;

  triggerDropList?: CdkDropList;

  // The drop lists appear when the rule's steps are built (maybe only when it is first opened): each registers
  // with the drag-and-drop service as it appears, so steps can be dragged between rules.
  @ViewChild('triggerDropList') set triggerDropListQuery(list: CdkDropList | undefined) {
    if (list === this.triggerDropList) return;
    if (this.triggerDropList) this.dragDropService.unregisterTriggerList(this.triggerDropList);
    this.triggerDropList = list;
    if (list) this.dragDropService.registerTriggerList(list);
  }

  /**
   * The title box grows with its text, but measures itself once, often before the head has its final width (the
   * table choice beside it, the font still loading): a short title kept two lines, a long one was cut. It measures
   * again whenever its width changes (v0.52).
   */
  @ViewChild('title', {static: true, read: CdkTextareaAutosize}) private titleAutosize?: CdkTextareaAutosize;
  @ViewChild('title', {static: true}) private titleBox?: ElementRef<HTMLTextAreaElement>;
  private titleObserver?: ResizeObserver;
  private titleWidth = 0;

  private watchTitleWidth() {
    const autosize = this.titleAutosize, box = this.titleBox?.nativeElement;
    if (!autosize || !box || typeof ResizeObserver === 'undefined') return;
    this.titleObserver = new ResizeObserver(entries => {
      const width = Math.round(entries[0]?.contentRect.width ?? 0);
      if (!width || width === this.titleWidth) return;
      this.titleWidth = width;
      autosize.resizeToFitContent(true);
    });
    this.titleObserver.observe(box);
  }

  // Cached connected lists
  cachedTriggerLists: CdkDropList[] = [];
  private destroyed = false;

  private listsSub: Subscription;

  /** "When the game starts · 2 actions · 1 inner rule" for a folded rule. */
  get summary(): string {
    const labels = cellLabelsOf(this.signalr.createGameForm?.value?.grid);
    const whens = (this.triggers.value as any[])
      .map(t => ({
        words: renderSentence(this.triggerDefinitions[t.id], t.parameters ?? [], labels, true, this.signalr.createGameForm?.value),
        named: this.triggerDefinitions[t.id]?.sentence?.startsWith('{'), // it begins with a name of the game's ("Turn_Clock ends"), which stays as written
      }))
      .filter(w => w.words);
    const said = whens.map(w => w.words).join(' or ');
    const parts = [whens.length ? 'When ' + (whens[0].named ? said : lowerFirst(said)) : 'No trigger yet'];
    const actions = stepsOf(this.actions.value).length;
    const inner = innerRulesOf(this.actions.value).length;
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

  /** v0.52: "Otherwise" is on (an inner rule only). */
  get otherwise(): boolean {
    return !!this.ruleForm().get('otherwise')?.value;
  }

  /** WHEN, IF, OTHERWISE IF or OTHERWISE. */
  get conditionWord(): string {
    if (!this.inner()) return 'WHEN';
    if (!this.otherwise) return 'IF';
    return this.triggers.length ? 'OTHERWISE IF' : 'OTHERWISE';
  }

  /** The control exists only while it is on, so an inner rule without it is saved as before. */
  /** v0.52: what the rule calls its row ("as"): a control only while it has one, so a rule without it comes out as before. */
  setRowName(name: string) {
    const form = this.ruleForm();
    renameRowUses(form, form.get('as')?.value, name); // v0.53: its uses inside follow the new name
    if (!name) form.removeControl('as');
    else if (form.get('as')) form.get('as')!.setValue(name);
    else form.addControl('as', new FormControl(name));
    form.markAsDirty();
  }

  toggleOtherwise() {
    if (this.otherwise) turnOtherwiseOff(this.ruleForm()); // v0.53: leaves an empty condition, not none
    else this.ruleForm().addControl('otherwise', new FormControl(true));
    this.ruleForm().markAsDirty();
  }

  ngOnInit(): void {
    this.collapsed = !this.inner() && (this.triggers.length > 0 || this.actions.length > 0);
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
    this.watchTitleWidth();
    // The drop lists registered themselves as they appeared (the @ViewChild setters). Use setTimeout to avoid ExpressionChangedAfterItHasBeenCheckedError
    setTimeout(() => {
      if (this.destroyed) return;
      this.updateCachedLists();
      this.cdr.detectChanges();
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.titleObserver?.disconnect();
    this.triggersSub?.unsubscribe();
    // Stop listening first: a rule being removed must not redraw itself for the lists it removes.
    this.listsSub?.unsubscribe();
    // Unregister drop lists when component is destroyed
    if (this.triggerDropList) {
      this.dragDropService.unregisterTriggerList(this.triggerDropList);
    }
  }

  updateCachedLists(): void {
    this.cachedTriggerLists = this.dragDropService.getTriggerLists().filter(list => list !== this.triggerDropList);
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

  removeTrigger(index: number) {
    this.triggers.removeAt(index);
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

  getConnectedTriggerLists(): CdkDropList[] {
    return this.cachedTriggerLists;
  }

}

/** "A card is moved" → "a card is moved"; a short name in capitals or with a number ("P1 Deck", "UI") stays. */
function lowerFirst(text: string): string {
  return text.length > 1 && !/^.[\p{Lu}\p{N}]/u.test(text) ? text[0].toLowerCase() + text.slice(1) : text;
}
