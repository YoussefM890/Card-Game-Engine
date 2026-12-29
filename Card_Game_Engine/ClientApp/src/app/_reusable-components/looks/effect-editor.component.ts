import {AfterViewInit, Component, inject, signal, viewChild} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {MatButton} from '@angular/material/button';
import {MAT_DIALOG_DATA, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogRef} from '@angular/material/dialog';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {isPickedName, namesPicked, pickedInFormula} from '../../shared/functions/picked-value';
import {EFFECTS, EffectKind, effectKind} from '../../shared/effects/library';
import {MakerEffectsService} from '../../shared/effects/maker-effects.service';
import {GameEffect} from '../../shared/effects/own-effects';
import {ThemeService} from '../../shared/services/theme.service';
import {DialogHeaderComponent} from '../dialog-header/dialog-header.component';
import {FormulaSwitchComponent} from '../../shared/components/formula-switch/formula-switch.component';
import {LookPickComponent} from '../look-pick/look-pick.component';
import {EffectStageComponent} from './effect-stage.component';

export interface EffectEditorData {
  /** The one that is changed; left out: a new one. */
  id?: string;
  effect: GameEffect;
  picker: string;
  amount: string;
}

/** The id it is kept under, or nothing: it was removed. */
export interface EffectEditorResult {
  id?: string;
}

/** What is one of a list, or a formula giving one (as a step's color and sound are). */
const PICKS = [
  {key: 'color', name: 'Color', usual: 'Its usual color', example: 'if(game.Turn = me, "#ef5350", none)'},
  {key: 'sound', name: 'Sound', usual: 'Its usual sound', example: 'if(game.Turn = me, coin, bell)'},
] as const;
type PickKey = typeof PICKS[number]['key'];

const SPEEDS = [{id: 'slow', name: 'Slow'}, {id: 'normal', name: 'Normal'}, {id: 'fast', name: 'Fast'}];

/** v0.59: an effect of the maker's own: made of one of the library, with a name, a color, words, a sound and a speed. */
@Component({
  selector: 'app-effect-editor',
  imports: [FormsModule, MatDialogContent, MatDialogActions, MatDialogClose, MatButton, DialogHeaderComponent, EffectStageComponent, LookPickComponent, FormulaSwitchComponent, FormulaInkDirective],
  template: `
    <app-dialog-header [title]="data.id ? 'Change ' + (data.effect.name ?? data.id) : 'Make your own effect'" icon="auto_awesome"></app-dialog-header>
    <mat-dialog-content class="content">
      <div class="side">
        <app-effect-stage [kind]="kind().id"></app-effect-stage>
        <button (click)="play()" mat-stroked-button type="button">Play it</button>
      </div>
      <div class="rows">
        <label class="row"><span>Name</span><input [ngModel]="own().name" (ngModelChange)="change({name: $event})" maxlength="60" placeholder="Fireball" type="text"></label>
        <div class="row"><span>Made of</span>
          <span class="choices">
            @for (one of kinds; track one.id) {
              <button (click)="change({looks: one.id})" [attr.aria-pressed]="one.id === own().looks" [title]="one.text" type="button">{{ one.name }}</button>
            }
          </span>
        </div>
        @for (pick of picks; track pick.key) {
          <div class="row"><span>{{ pick.name }}</span>
            @if (written()[pick.key]) {
              <span class="written">
                <input #box appFormulaInk data-chance="yes" (ngModelChange)="set(pick.key, $event, false)" [attr.aria-label]="pick.name" [inkTakes]="pick.key" [ngModel]="own()[pick.key]" [placeholder]="pick.example" type="text">
                <app-look-pick (picked)="insert(pick.key, $event, box)" [insert]="true" [kind]="pick.key" [whenLeftOut]="pick.usual"></app-look-pick>
                <app-formula-switch (switched)="flip(pick.key)" [formula]="true"/>
              </span>
            } @else {
              <app-look-pick (picked)="set(pick.key, $event)" [kind]="pick.key" [value]="own()[pick.key] ?? ''" [whenLeftOut]="pick.usual">
                <app-formula-switch (switched)="flip(pick.key)" [formula]="false" [writeTip]="'Write a formula instead, e.g. ' + pick.example"/>
              </app-look-pick>
            }
          </div>
        }
        <label class="row"><span>Words</span><input appFormulaInk data-chance="yes" [ngModel]="own().text" (ngModelChange)="change({text: $event}, false)" inkTakes="effectText" placeholder="{{ '{amount}' }}" type="text">
          <small>Read as it touches. {{ '{amount}' }} is how much the number changed. Empty: the amount, where nothing else shows it.</small></label>
        <div class="row"><span>Speed</span>
          <span class="choices">
            @for (one of speeds; track one.id) {
              <button (click)="change({speed: one.id === 'normal' ? '' : one.id})" [attr.aria-pressed]="(own().speed || 'normal') === one.id" type="button">{{ one.name }}</button>
            }
          </span>
        </div>
        @if (uses > 1) {
          <p class="note">{{ uses }} steps use it: they all change with it.</p>
        }
      </div>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (data.id) {
        <button (click)="remove()" color="warn" mat-button type="button">Remove it</button>
      }
      <button mat-button mat-dialog-close type="button">Cancel</button>
      <button (click)="save()" [disabled]="!own().name?.trim()" color="primary" mat-raised-button type="button">{{ data.id ? 'Save' : 'Keep it' }}</button>
    </mat-dialog-actions>`,
  styles: `
    .content { display: grid; grid-template-columns: 280px minmax(0, 1fr); gap: 20px; width: 720px; max-width: 100%; }
    .side { display: grid; gap: 10px; align-content: start; }
    app-effect-stage { --stage-height: 190px; }
    .rows { display: grid; gap: 14px; align-content: start; }
    .row { display: grid; gap: 5px; color: var(--text); font: 600 13px var(--font-body); }
    small, .note { margin: 0; color: var(--text-muted); font: 12px/1.4 var(--font-body); }
    input { box-sizing: border-box; width: 100%; min-height: 36px; padding: 6px 10px; border: 1px solid var(--border-strong); border-radius: var(--radius-md, 8px); background: var(--surface-1); color: var(--text); font: 14px var(--font-body); }
    app-look-pick { height: 36px; }
    .written { display: flex; align-items: center; gap: 2px; }
    .written app-look-pick { height: auto; }
    .written > :not(app-look-pick, app-formula-switch) { flex: 1; min-width: 0; }
    .choices { display: flex; flex-wrap: wrap; gap: 6px; }
    .choices button { min-height: 32px; padding: 3px 12px; border: 1px solid var(--border-strong); border-radius: 16px; background: var(--surface-2); color: var(--text); font: 600 12px var(--font-body); cursor: pointer; }
    .choices button[aria-pressed=true] { border-color: var(--accent); background: var(--accent); color: var(--on-accent, #fff); }
    @media (max-width: 640px) { .content { grid-template-columns: minmax(0, 1fr); } app-effect-stage { --stage-height: 130px; } }
    @media (pointer: coarse) { .choices button { min-height: 40px; border-radius: 20px; } }
  `,
})
export class EffectEditorComponent implements AfterViewInit {
  readonly data = inject<EffectEditorData>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<EffectEditorComponent, EffectEditorResult>);
  private readonly maker = inject(MakerEffectsService);
  private readonly still = inject(ThemeService).still;
  private readonly stage = viewChild.required(EffectStageComponent);

  readonly own = signal<GameEffect>({...this.data.effect});
  readonly kinds: EffectKind[] = EFFECTS.filter(kind => this.data.picker === 'animation' || !kind.only || kind.id === this.data.effect.looks);
  readonly speeds = SPEEDS;
  readonly picks = PICKS;
  /** Which of them is written as a formula. */
  readonly written = signal<Record<PickKey, boolean>>({color: !isPickedName(this.data.effect.color), sound: !isPickedName(this.data.effect.sound)});
  readonly uses = this.data.id ? this.maker.uses(this.data.id) : 0;

  ngAfterViewInit() {
    if (!this.still) setTimeout(() => this.play(), 350);
  }

  kind(): EffectKind {
    return effectKind(this.own().looks) ?? EFFECTS[0];
  }

  change(part: Partial<GameEffect>, plays = !('name' in part)) {
    this.own.update(own => ({...own, ...part}));
    if (plays && !this.still) setTimeout(() => this.play());
  }

  set(key: PickKey, value: string, plays = true) {
    this.change({[key]: value}, plays);
  }

  /** The name picked starts the formula; back in the list, a formula that is only a name is that one again. */
  flip(key: PickKey) {
    const formula = !this.written()[key], names = namesPicked(this.own()[key]);
    this.set(key, names.length !== 1 ? '' : formula ? pickedInFormula(names[0]) : names[0], false);
    this.written.update(written => ({...written, [key]: formula}));
  }

  /** A name from the list goes where the caret is. */
  insert(key: PickKey, name: string, box: HTMLInputElement) {
    const text = this.own()[key] ?? '', start = box.selectionStart ?? text.length, put = pickedInFormula(name);
    this.set(key, text.slice(0, start) + put + text.slice(box.selectionEnd ?? start), false);
    setTimeout(() => {
      box.focus();
      box.setSelectionRange(start + put.length, start + put.length);
    });
  }

  play() {
    const {color, text, speed} = this.own(), amount = /^\s*-?\d+\s*$/.test(this.data.amount) ? this.data.amount.trim().replace(/^(?=\d)/, '+') : this.kind().fits === 1 ? '+2' : '-2';
    void this.stage().play({kind: this.kind().id, color, speed, text: text?.replace(/\{\s*amount\s*\}/gi, amount).replace(/\{[^{}]*\}/g, '…') || (this.kind().only ? null : amount)});
  }

  save() {
    this.ref.close({id: this.maker.keep({...this.own(), name: this.own().name!.trim()}, this.data.id)});
  }

  remove() {
    this.maker.remove(this.data.id!);
    this.ref.close({});
  }
}
