import {NgTemplateOutlet} from '@angular/common';
import {ChangeDetectorRef, Component, DestroyRef, OnDestroy, OnInit, QueryList, ViewChild, ViewChildren, effect, forwardRef, inject, input} from '@angular/core';
import {AbstractControl, FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators} from '@angular/forms';
import {CdkDrag, CdkDragDrop, CdkDropList, DragDropModule, moveItemInArray} from '@angular/cdk/drag-drop';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {Subscription} from 'rxjs';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {ActionComponent} from '../action/action.component';
import {RuleComponent} from './rule.component';
import {EachRowComponent} from '../each-row/each-row.component';
import {RuleDragDropService} from './rule-drag-drop.service';
import {BuilderFeaturesService} from '../../create-game/features/builder-features.service';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {copyItemFormGroup, createItemFormGroup} from '../../create-game/import-rules/game-json';
import {itemKind, renameRowUses, RuleItemKind, rowNameOfPart, settleOtherwise} from './namespace/rule-items';
import {ActionService} from '../action/namespace/action.service';
import {Action} from '../action/namespace/classes/action';
import {columnKind} from '../../create-game/namespace/classes/game-table';
import {rowNameMark, rowTableMark} from '../../shared/functions/row-table';
import {RowNameComponent} from '../each-row/row-name.component';
import {MatFormField} from '@angular/material/form-field';
import {MatInput} from '@angular/material/input';
import {SignalRService} from '../../shared/services/signalr.service';

/**
 * v0.52: a rule's DO, one list run top to bottom (see namespace/rule-items.ts): steps, inner rules ("IF …", or
 * "OTHERWISE" when the one above did not run) and "for each row" blocks, whose own list is drawn by this component
 * again. Items are dragged within a list and between lists (any rule's, any block's); "+ add here" puts a new item
 * after a block or an inner rule, "+ add inside the block" at the end of a block.
 */
@Component({
  selector: 'app-rule-items',
  imports: [
    ReactiveFormsModule,
    NgTemplateOutlet,
    DragDropModule,
    MatIcon,
    MatTooltip,
    MatMenu,
    MatMenuItem,
    MatMenuTrigger,
    ActionComponent,
    EachRowComponent,
    RowNameComponent,
    MatFormField,
    MatInput,
    FormulaInkDirective,
    forwardRef(() => RuleComponent),
  ],
  templateUrl: './rule-items.component.html',
  styleUrl: './rule-items.component.scss'
})
export class RuleItemsComponent implements OnInit, OnDestroy {
  /** The list: a rule's or a block's "actions". */
  readonly items = input.required<FormArray>();
  /** Where the list's owner is in the game file ("/rules/2", "/rules/2/actions/1"): its items are at place/actions/j. */
  readonly place = input<string>('');
  /** The list of a "for each row" block (its end reads "+ add inside the block"). */
  readonly inBlock = input(false);

  private fb = inject(FormBuilder);
  private dragDrop = inject(RuleDragDropService);
  private cdr = inject(ChangeDetectorRef);
  private destroyRef = inject(DestroyRef);
  private signalr = inject(SignalRService);
  private actionService = inject(ActionService);
  readonly features = inject(BuilderFeaturesService);
  readonly rowTableMark = rowTableMark;
  readonly rowNameMark = rowNameMark;

  /** Where the add chips are open: the index a new item goes to (null: closed). */
  addingAt: number | null = null;

  private list?: CdkDropList;
  connected: CdkDropList[] = [];
  private sub?: Subscription;
  private destroyed = false;

  @ViewChild('list') set listQuery(list: CdkDropList | undefined) {
    if (list === this.list) return;
    if (this.list) this.dragDrop.unregisterActionList(this.list);
    this.list = list;
    if (list) this.dragDrop.registerActionList(list);
  }

  /** v0.53: the actions the builder offers, to know which parameters a step can take (For players, For teams). */
  private actionDefs: Record<number, Action> = {};
  /** v0.53: the variable each step had when last seen (to act only when it is changed, never on one that was there). */
  private seenVariable = new WeakMap<AbstractControl, string>();
  @ViewChildren(ActionComponent) private stepViews?: QueryList<ActionComponent>;
  private listSub?: Subscription;

  /**
   * v0.53: every change to this list (drag, add, remove, edits inside) goes through here: an inner rule marked
   * Otherwise with no inner rule right above it is turned off, and a step whose variable was just set to a player's or
   * a side's inside a "for each row" gets that row's player (or team) in For players (For teams).
   */
  private readonly watchList = effect(onCleanup => {
    const items = this.items();
    this.scanSteps(items, false);
    this.listSub = items.valueChanges.subscribe(() => {
      settleOtherwise(items);
      this.scanSteps(items, true);
    });
    onCleanup(() => this.listSub?.unsubscribe());
  });

  ngOnInit(): void {
    this.actionService.actions$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(actions => {
      this.actionDefs = Object.fromEntries(actions.map(a => [a.id, a]));
    });
    this.dragDrop.trackPointer();
    this.sub = this.dragDrop.listsChanged$.subscribe(() => {
      if (this.destroyed) return;
      this.connected = this.dragDrop.getActionLists().filter(l => l !== this.list);
      this.cdr.detectChanges();
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.sub?.unsubscribe();
    if (this.list) this.dragDrop.unregisterActionList(this.list);
  }

  kindOf(control: AbstractControl): RuleItemKind {
    return itemKind(control.value);
  }

  /** The kind of the item at j (none before the first). */
  kindAt(j: number): RuleItemKind | null {
    const control = this.items().at(j);
    return j >= 0 && control ? this.kindOf(control) : null;
  }

  group(control: AbstractControl | null): FormGroup {
    return control as FormGroup;
  }

  control(control: AbstractControl | null): FormControl {
    return control as FormControl;
  }

  at(j: number): string {
    return this.place() ? `${this.place()}/actions/${j}` : '';
  }

  /** The block's table, read from its "each" control. */
  eachOf(block: AbstractControl): string {
    return String(block.get('each')?.value ?? '');
  }

  setEach(block: AbstractControl, name: string | undefined) {
    block.get('each')?.setValue(name ?? '');
    block.markAsDirty();
  }

  /** v0.52: what the block calls its row ("as"); empty: row. */
  rowNameOf(block: AbstractControl): string {
    return String(block.get('as')?.value ?? '');
  }

  setRowName(block: AbstractControl, name: string) {
    const group = block as FormGroup;
    renameRowUses(block, group.get('as')?.value, name); // v0.53: its uses inside follow the new name
    if (group.get('as')) group.get('as')!.setValue(name);
    else group.addControl('as', new FormControl(name));
    block.markAsDirty();
  }

  /** v0.56: said wherever "at the same time" is on. */
  readonly ONLY_LOOKS = 'Only the look: the rules still run from top to bottom.';

  /** v0.56: a plain "at the same time" part: its steps play together, no table. */
  isTogether(block: AbstractControl): boolean {
    return this.atOnce(block) && !block.get('each');
  }

  /** v0.56: whether what the block does for every row plays at the same time. */
  atOnce(block: AbstractControl): boolean {
    return block.get('atOnce')?.value === true;
  }

  toggleAtOnce(block: AbstractControl) {
    const group = block as FormGroup;
    if (this.atOnce(block)) group.removeControl('atOnce');
    else group.setControl('atOnce', new FormControl(true));
    group.markAsDirty();
  }

  /** A block of one step and no where is drawn short (its step on the head's line, no add line). */
  isShort(block: AbstractControl): boolean {
    if (this.isTogether(block)) return false;
    const items = (block.get('actions') as FormArray)?.controls ?? [];
    return items.length === 1 && this.kindOf(items[0]) === 'step' && !String(block.get('where')?.value ?? '').trim()
      && !this.rowNameOf(block).trim() && !this.opened.has(block);
  }

  /** Blocks opened in full by hand (a short block's "+" button). */
  private opened = new WeakSet<AbstractControl>();

  openBlock(block: AbstractControl) {
    this.opened.add(block);
  }

  /** v0.53: the variable param value of a step (its id), or null. */
  private variableOf(step: AbstractControl, def: Action | undefined): string | null {
    const picker = def?.parameters.find(p => p.key === 'variable');
    if (!picker) return null;
    const param = (step.get('parameters') as FormArray | null)?.controls.find(c => c.value?.id === picker.id);
    const value = param?.value?.value;
    return value == null || value === '' ? null : String(value);
  }

  /** The nearest "for each row" around a list item: the block (or rule) with its table, and its name for the row. */
  private enclosingRow(step: AbstractControl): AbstractControl | null {
    for (let node: AbstractControl | null = step.parent; node; node = node.parent) {
      if (node instanceof FormGroup && String(node.get('each')?.value ?? '').trim() && node.get('actions')) return node;
    }
    return null;
  }

  /** v0.53: the step's variable was just set to a player's or side's inside a "for each row": give it that row's player/team. */
  private scanSteps(items: FormArray, act: boolean) {
    for (const step of items.controls) {
      if (itemKind(step.value) !== 'step') continue;
      const def = this.actionDefs[step.value.id];
      const variable = this.variableOf(step, def);
      const before = this.seenVariable.get(step);
      this.seenVariable.set(step, variable ?? '');
      if (!act || before === undefined || before === (variable ?? '') || variable == null) continue;
      this.fillRowOwner(step, def!, variable);
    }
  }

  private fillRowOwner(step: AbstractControl, def: Action, variable: string) {
    const row = this.enclosingRow(step);
    const game = this.signalr.createGameForm?.value;
    const variableDef = (game?.variables ?? []).find((v: any) => String(v?.id) === variable);
    if (!row || !variableDef) return;
    const team = variableDef.scope === 2;
    if (variableDef.scope !== 1 && !team) return;
    const wanted = def.parameters.find(p => p.key === (team ? 'teams' : 'players'));
    const params = step.get('parameters') as FormArray;
    if (!wanted || params.controls.some(c => c.value?.id === wanted.id)) return;
    const table = (game?.tables ?? []).find((t: any) => String(t?.name ?? '').trim().toLowerCase() === String(row.get('each')?.value).trim().toLowerCase());
    const column = (table?.columns ?? []).find((c: any) => columnKind(c?.type) === (team ? 'team' : 'player'));
    if (!column) return;
    params.push(this.fb.group({id: [wanted.id, Validators.required], value: [`${rowNameOfPart(row)}.${column.name}`, Validators.required]}));
    this.stepViews?.find(v => v.actionForm() === step)?.updateParameters();
    step.markAsDirty();
  }

  /** Adds an item of the kind at `at` (the end when not given). */
  add(kind: RuleItemKind | 'together', at?: number) {
    const items = this.items();
    const index = at ?? items.length;
    const item = createItemFormGroup(this.fb, this.newItem(kind));
    if (kind === 'block') this.opened.add(item); // a new block shows its where
    items.insert(index, item);
    items.markAsDirty();
    this.addingAt = null;
  }

  private newItem(kind: RuleItemKind | 'together'): any {
    const step = {id: null, parameters: []};
    switch (kind) {
      case 'rule':
        return {rule: {triggers: [{...step}], actions: [{...step}]}};
      case 'together':
        return {atOnce: true, actions: [{...step}, {...step}]};
      case 'block': {
        const tables = this.signalr.createGameForm?.get('tables')?.value;
        const first = Array.isArray(tables) ? String(tables[0]?.name ?? '') : '';
        return {each: first, where: '', actions: [{...step}]};
      }
      default:
        return step;
    }
  }

  duplicate(j: number) {
    this.items().insert(j + 1, copyItemFormGroup(this.fb, this.items().at(j).value));
    this.items().markAsDirty();
  }

  remove(j: number) {
    this.items().removeAt(j);
    this.items().markAsDirty();
  }

  /** A list takes a dragged item only while it is the nearest list under the pointer, and never one inside the item. */
  readonly canEnter = (drag: CdkDrag, drop: CdkDropList): boolean => {
    const list = drop.element.nativeElement;
    return !drag.element.nativeElement.contains(list) && this.dragDrop.isNearestList(list);
  };

  drop(event: CdkDragDrop<FormArray>) {
    if (event.previousContainer === event.container) {
      moveItemInArray(event.container.data.controls, event.previousIndex, event.currentIndex);
    } else {
      const item = event.previousContainer.data.at(event.previousIndex);
      event.previousContainer.data.removeAt(event.previousIndex);
      event.container.data.insert(event.currentIndex, item);
      event.previousContainer.data.updateValueAndValidity();
    }
    event.container.data.updateValueAndValidity();
    event.container.data.markAsDirty();
    // A block or an inner rule moved: the lists inside it moved too
    setTimeout(() => this.dragDrop.notifyChange());
  }
}
