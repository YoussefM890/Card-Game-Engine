import {Component, ElementRef, inject, input, output} from '@angular/core';
import {AbstractControl, FormArray, FormBuilder, FormGroup, ReactiveFormsModule} from '@angular/forms';
import {MatButton} from '@angular/material/button';
import {MatCheckbox} from '@angular/material/checkbox';
import {MatIcon} from '@angular/material/icon';
import {KeyCapComponent} from '../../../shared/components/key-cap/key-cap.component';
import {FormulaInkDirective} from '../../../shared/directives/formula-ink.directive';
import {GAME_KEYS, keyCap, keyName, keyRefusal} from '../../../shared/functions/keys';
import {ActionStartEnum} from '../../namespace/classes/manual-trigger';

/**
 * v0.62: the keys that do a player action on a computer. A maker clicks a box and presses the key; for an action that starts with a
 * click each key may name the cells it taps. What another action of the same player also has is said here, not refused: the first
 * that can be done is done.
 */
@Component({
  selector: 'app-action-keys',
  imports: [ReactiveFormsModule, MatButton, MatCheckbox, MatIcon, KeyCapComponent, FormulaInkDirective],
  templateUrl: './action-keys.component.html',
  styleUrl: './action-keys.component.scss',
})
export class ActionKeysComponent {
  /** The action's form (keys, showKeys, startsWith, ...) and every action's on the page. */
  readonly action = input.required<FormGroup>();
  readonly actions = input.required<FormArray>();
  /** What the engine's checks say about these keys. */
  readonly findings = input<string[]>([]);
  /** The board, to choose the cells in this box. */
  readonly pickCells = output<{ box: AbstractControl, event: Event }>();

  private readonly fb = inject(FormBuilder);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Without a mouse (a phone) there is most likely no keyboard either: the key is chosen from a list. */
  protected readonly keyboard = matchMedia('(hover: hover) and (pointer: fine)').matches;
  protected readonly cap = keyCap;

  /** The key that waits for a press, and why the last press can't be it. */
  protected waits: AbstractControl | null = null;
  protected refused: string | null = null;
  /** The press that was just taken: letting the key go does nothing more (Space would click the box again). */
  private taken = false;
  /** Keys written as text ("{row.Key}") by hand; else those that hold a formula. */
  private readonly written = new WeakMap<AbstractControl, boolean>();

  protected get keys(): FormArray<FormGroup> {
    return this.action().get('keys') as FormArray<FormGroup>;
  }

  protected get isButton(): boolean {
    return Number(this.action().get('startsWith')!.value) === ActionStartEnum.Button;
  }

  protected add() {
    const key = keyGroup(this.fb);
    this.keys.push(key);
    if (this.keyboard) this.listen(key);
  }

  /** The keys to choose from: those this action doesn't have yet, and the one it has here (whatever a file wrote). */
  protected choices(key: AbstractControl): string[] {
    const [now, had] = [key.get('key')!.value, this.keys.controls.map(other => other.get('key')!.value)];
    return [...(now && !GAME_KEYS.includes(now) ? [now] : []), ...GAME_KEYS.filter(name => name === now || !had.includes(name))];
  }

  protected remove(index: number) {
    if (this.waits === this.keys.at(index)) this.waits = this.refused = null;
    this.keys.removeAt(index);
  }

  protected listen(key: AbstractControl) {
    this.waits = key;
    this.refused = null;
    setTimeout(() => this.host.nativeElement.querySelector<HTMLElement>('.key-box.waits')?.focus());
  }

  /** Left without a press: the key stays as it was, and a new one goes. */
  protected left(key: AbstractControl) {
    if (this.waits !== key) return;
    this.waits = this.refused = null;
    const index = this.keys.controls.indexOf(key as FormGroup);
    if (index >= 0 && !key.get('key')!.value) this.keys.removeAt(index);
  }

  protected pressed(event: KeyboardEvent, key: AbstractControl) {
    this.taken = false;
    if (this.waits !== key || event.key === 'Tab') return;
    event.preventDefault();
    event.stopPropagation(); // (Esc would close the page)
    if (event.repeat || ['Shift', 'Control', 'Alt', 'AltGraph', 'Meta', 'CapsLock'].includes(event.key)) return;
    const name = keyName(event);
    this.refused = keyRefusal(event)
      ?? (this.keys.controls.some(other => other !== key && other.get('key')!.value === name) ? `This action already has ${keyCap(name!)}.` : null);
    if (this.refused) return;
    this.taken = true;
    this.waits = null;
    key.get('key')!.setValue(name);
  }

  protected released(event: KeyboardEvent) {
    if (this.taken || this.waits) event.preventDefault();
    this.taken = false;
  }

  /** An action written once for each row of a table can take its key from the row. */
  protected canWrite(key: AbstractControl): boolean {
    return !!String(this.action().get('each')?.value ?? '').trim() || this.writes(key);
  }

  protected writes(key: AbstractControl): boolean {
    return this.written.get(key) ?? isFormula(key.get('key')!.value);
  }

  protected switchWriting(key: AbstractControl) {
    const writes = !this.writes(key);
    this.written.set(key, writes);
    this.waits = null;
    key.get('key')!.setValue('');
    if (!writes && this.keyboard) this.listen(key);
  }

  /** What a key does, in words, under the keys. */
  protected get note(): string {
    if (this.isButton) return 'On a computer the key does the same as pressing the button. Players see it on the button.';
    const click = Number(this.action().get('startsWith')!.value) === ActionStartEnum.DoubleClick ? 'double click' : 'click';
    const taps = this.keys.controls.map(key => String(key.get('taps')!.value ?? '').trim()).filter(cells => cells);
    const where = !taps.length ? 'the first card this action takes' : taps.every(cells => /^\d+$/.test(cells)) ? 'the card in that cell' : 'the first card this action takes from those cells';
    return `On a computer the key does the same as a ${click} on ${where}.`;
  }

  /** The other actions that a player of this one has on the same keys, each set of them once. */
  protected get shared(): string[] {
    const lines = new Map<string, string[]>();
    for (const {value: {key}} of this.keys.controls) {
      if (!key || isFormula(key)) continue;
      const others = this.actions().controls.filter(other => other !== this.action() && samePlayer(other, this.action())
        && (other.get('keys') as FormArray).controls.some(k => k.value.key === key)).map(other => `“${other.get('name')!.value || 'no name'}”`);
      const names = [...new Set(others)].join(', ');
      if (names) lines.set(names, [...lines.get(names) ?? [], keyCap(key)]);
    }
    return [...lines].map(([names, keys]) => `${keys.join(', ')} ${keys.length > 1 ? 'are' : 'is'} also on ${names}: a press does the first of them on this page that can be done at that moment.`);
  }
}

const isFormula = (key: unknown) => String(key ?? '').includes('{');

/** Whether some player may have both actions: only two lists of other players say no. */
function samePlayer(a: AbstractControl, b: AbstractControl): boolean {
  const [one, two] = [a, b].map(action => (action.get('visibleTo')!.value ?? []) as unknown[]);
  return one.some(who => two.includes(who)) || [...one, ...two].some(who => typeof who === 'string' && !/^-?\d+$/.test(who));
}

/** One key's form: its cells are edited as text ("8, 9", "me.Hand"). */
export function keyGroup(fb: FormBuilder, key: any = {}): FormGroup {
  return fb.group({
    key: [typeof key?.key === 'string' ? key.key : ''],
    taps: [[key?.taps ?? []].flat().join(', ')],
  });
}
