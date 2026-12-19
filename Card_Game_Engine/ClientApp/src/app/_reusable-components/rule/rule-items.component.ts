import {NgTemplateOutlet} from '@angular/common';
import {ChangeDetectorRef, Component, OnDestroy, OnInit, ViewChild, forwardRef, inject, input} from '@angular/core';
import {AbstractControl, FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule} from '@angular/forms';
import {CdkDrag, CdkDragDrop, CdkDropList, DragDropModule, moveItemInArray} from '@angular/cdk/drag-drop';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {Subscription} from 'rxjs';
import {ActionComponent} from '../action/action.component';
import {RuleComponent} from './rule.component';
import {EachRowComponent} from '../each-row/each-row.component';
import {RuleDragDropService} from './rule-drag-drop.service';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {copyItemFormGroup, createItemFormGroup} from '../../create-game/import-rules/game-json';
import {itemKind, RuleItemKind} from './namespace/rule-items';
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
  private signalr = inject(SignalRService);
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

  ngOnInit(): void {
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
    if (group.get('as')) group.get('as')!.setValue(name);
    else group.addControl('as', new FormControl(name));
    block.markAsDirty();
  }

  /** A block of one step and no where is drawn short (its step on the head's line, no add line). */
  isShort(block: AbstractControl): boolean {
    const items = (block.get('actions') as FormArray)?.controls ?? [];
    return items.length === 1 && this.kindOf(items[0]) === 'step' && !String(block.get('where')?.value ?? '').trim()
      && !this.rowNameOf(block).trim() && !this.opened.has(block);
  }

  /** Blocks opened in full by hand (a short block's "+" button). */
  private opened = new WeakSet<AbstractControl>();

  openBlock(block: AbstractControl) {
    this.opened.add(block);
  }

  /** Adds an item of the kind at `at` (the end when not given). */
  add(kind: RuleItemKind, at?: number) {
    const items = this.items();
    const index = at ?? items.length;
    const item = createItemFormGroup(this.fb, this.newItem(kind));
    if (kind === 'block') this.opened.add(item); // a new block shows its where
    items.insert(index, item);
    items.markAsDirty();
    this.addingAt = null;
  }

  private newItem(kind: RuleItemKind): any {
    const step = {id: null, parameters: []};
    switch (kind) {
      case 'rule':
        return {rule: {triggers: [{...step}], actions: [{...step}]}};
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
