import {Component, computed, inject, input, signal} from '@angular/core';
import {FormArray, FormBuilder, FormGroup} from '@angular/forms';
import {MatOptionModule} from '@angular/material/core';
import {MatFormFieldModule} from '@angular/material/form-field';
import {MatInputModule} from '@angular/material/input';
import {MatSelectChange, MatSelectModule} from '@angular/material/select';
import {MatTooltipModule} from '@angular/material/tooltip';
import {BuilderFeaturesService} from '../../../create-game/features/builder-features.service';
import {FormulaSwitchComponent} from '../../../shared/components/formula-switch/formula-switch.component';
import {FormulaInkDirective} from '../../../shared/directives/formula-ink.directive';
import {SelectOption} from '../../../shared/models/classes/select-option';
import {HandedOutService} from '../../../shared/places/handed-out.service';
import {afterClick, asFormula, choiceOf, formulaListOf, isChoice, isWritten, Pick, pickOf, picksIn, putField, settingsFrom, textsIn, writtenIn} from '../../_namespace/one-field';
import {Parameter} from '../namespace/classes/parameter';

/**
 * v0.63: the box of a field that is several settings in the game file ("Visible to"): a list with its choices, of which one stands
 * alone, and the things it can name (players, teams), of which any number do; or a formula. Empty, it says what counts then.
 */
@Component({
  selector: 'app-one-field',
  imports: [FormulaInkDirective, FormulaSwitchComponent, MatFormFieldModule, MatInputModule, MatOptionModule, MatSelectModule, MatTooltipModule],
  template: `
    <mat-form-field appearance="outline" class="compact-field">
      @if (isFormula) {
        <input (input)="write($any($event.target).value)" [matTooltip]="entry().description" [value]="written" appFormulaInk inkTakes="players" matInput
               placeholder="Players, e.g. game.Turn, row.Player">
      } @else {
        <mat-select #list (selectionChange)="pick($event)" [value]="picks" [placeholder]="whenEmpty()" multiple panelClass="one-field-list" [panelWidth]="null">
          @for (option of choices; track option.value) {
            <mat-option [matTooltip]="option.description" [value]="pickOf(choiceId(), option.value)" class="stands-alone" matTooltipPosition="right">{{ option.display }}</mat-option>
          }
          @for (group of lists(); track group.id) {
            @if (group.options.length) {
              <mat-optgroup [label]="group.label">
                @for (option of group.options; track option.value) {
                  <mat-option [value]="pickOf(group.id, option.value)">{{ option.display }}</mat-option>
                }
              </mat-optgroup>
            }
          }
          @for (text of texts; track text.pick) {
            <mat-option [value]="text.pick">{{ text.words }}</mat-option>
          }
        </mat-select>
      }
      @if (canBeFormula()) {
        <app-formula-switch (switched)="toggleFormula()" [formula]="isFormula" class="suffix-btn" matSuffix
                            writeTip="Write a formula instead, e.g. game.Turn or row.Player"/>
      }
    </mat-form-field>`,
  styleUrl: '../parameter.component.scss',
  styles: [`:host { display: block; }`],
})
export class OneFieldComponent {
  private fb = inject(FormBuilder);
  private features = inject(BuilderFeaturesService);
  private handedOut = inject(HandedOutService);
  /** The list's entry of the field, with the settings it stands for. */
  readonly entry = input.required<Parameter>();
  /** The row's own setting, and all settings of the step. */
  readonly box = input.required<FormGroup>();
  readonly form = input.required<FormArray>();

  protected readonly pickOf = pickOf;
  protected readonly choiceId = computed(() => this.entry().field!.choice);
  protected readonly lists = computed(() => this.entry().parts!.filter(part => part.id !== this.choiceId())
    .map(part => ({id: part.id, label: part.optionSource === 'teams' ? 'Teams' : 'Players', options: (Array.isArray(part.args) ? part.args : []) as SelectOption[]})));
  /** What counts while nothing is picked, in the list's own words. */
  protected readonly whenEmpty = computed(() => {
    const byDefault = this.allChoices().find(o => String(o.value) === choiceOf(this.entry())?.defaultValue);
    return byDefault ? `${byDefault.display} (default)` : 'Values...';
  });
  /** In the tutorial formulas come with their words, as in every other box. */
  protected readonly canBeFormula = computed(() => !!formulaListOf(this.entry()) && this.handedOut.has('bar.words'));
  private readonly allChoices = computed(() => (choiceOf(this.entry())?.args ?? []) as SelectOption[]);
  /** Switched by hand between the list and a formula; null: what stands there says it. */
  private readonly byHand = signal<boolean | null>(null);

  private get settings() {
    return this.form().value as { id: any, value: any }[];
  }

  private shown: Pick[] = [];

  /** (The same list while nothing changed: the select sets its ticks anew for another one.) */
  get picks(): Pick[] {
    const picks = picksIn(this.entry(), this.settings);
    return picks.length === this.shown.length && picks.every((one, i) => one === this.shown[i]) ? this.shown : this.shown = picks;
  }

  /** The choices there are: one of a feature that is off only while it is picked. */
  get choices(): SelectOption[] {
    const picks = this.picks;
    return this.allChoices().filter(o => this.features.isOn(o.module) || picks.includes(pickOf(this.choiceId(), o.value)));
  }

  /** What is picked that the lists don't have (a formula beside players): shown as it is written, and kept. */
  get texts(): { pick: Pick, words: string }[] {
    return textsIn(this.entry(), this.settings).map(pick => ({pick, words: writtenIn(pick)}));
  }

  get isFormula(): boolean {
    return this.canBeFormula() && (this.byHand() ?? isWritten(this.entry(), this.settings));
  }

  /** The formula as the file has it; of things picked, how a formula names them. */
  get written(): string {
    return asFormula(this.entry(), this.settings);
  }

  pick(change: MatSelectChange) {
    const before = this.picks, picks = afterClick(this.entry(), before, change.value);
    // (the list ticked what was clicked: a choice that stands alone, or one that stays, is told to it)
    change.source.value = [...picks];
    if (picks.some(one => isChoice(this.entry(), one))) change.source.close();
    if (picks.length !== before.length || !picks.every(one => before.includes(one))) this.put(settingsFrom(this.entry(), picks));
  }

  /** What is typed goes in the list that takes formulas, as it is typed. */
  write(text: string) {
    this.byHand.set(true);
    this.put([{id: text.trim() ? formulaListOf(this.entry())!.id : this.entry().id, value: text.trim() ? text : ''}]);
  }

  /** The file stays as it is until something is picked or typed; things picked become their names, and the other way round. */
  toggleFormula() {
    this.byHand.set(!this.isFormula);
  }

  private put(settings: { id: any, value: any }[]) {
    putField(this.form(), this.box(), this.entry(), settings, this.fb);
  }
}
