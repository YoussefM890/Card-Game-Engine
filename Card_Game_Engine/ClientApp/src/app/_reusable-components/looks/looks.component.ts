import {Component, inject, input, signal, viewChild} from '@angular/core';
import {FormArray, FormBuilder, Validators} from '@angular/forms';
import {SelectOption} from '../../shared/models/classes/select-option';
import {MoveLook} from '../../shared/card-moves/looks';
import {meant} from '../../shared/card-moves/moves';
import {ThemeService} from '../../shared/services/theme.service';
import {Parameter} from '../parameter/namespace/classes/parameter';
import {LookStageComponent} from './look-stage.component';

/**
 * v0.56: a step's looks (the settings the engine marks as "look": they never change the rules) as one quiet chip,
 * "Looks: automatic", beside + Option. Opened, one row of choices per setting, each played on a small table. What there
 * is to choose comes from the engine's catalog, so a step or a look added there shows here by itself.
 */
@Component({
  selector: 'app-looks',
  imports: [LookStageComponent],
  template: `
    <button (click)="toggle()" [attr.aria-expanded]="open()" [class.set]="chosen.length" class="looks-chip" type="button"
            title="How the cards move on the table. The rules don't change.">Looks: {{ chosen.length ? chosen.join(' · ') : 'automatic' }}</button>
    @if (open()) {
      <div class="looks-panel">
        <div class="looks-layout">
          <div class="rows">
            @for (row of looks(); track row.id) {
              <div [attr.aria-label]="row.display" class="look-row" role="group">
                <span class="look-name">{{ row.display }}</span>
                <span class="look-choices">
                  @for (option of optionsOf(row); track option.value) {
                    <button (click)="choose(row, option)" [attr.aria-pressed]="isChosen(row, option)" [title]="option.description ?? ''"
                            type="button">{{ option.display }}</button>
                  }
                </span>
                <span class="look-says">{{ says(row) }}</span>
              </div>
            }
          </div>
          @if (movesCards) {
            <app-look-stage></app-look-stage>
          }
          <div class="look-buttons">
            @if (movesCards) {
              <button (click)="play()" type="button">Play it</button>
            }
            @if (chosen.length) {
              <button (click)="clear()" class="quiet" type="button">Back to automatic</button>
            }
            <button (click)="open.set(false)" class="quiet" type="button">Close</button>
          </div>
        </div>
      </div>
    }
  `,
  styles: `
    :host { display: contents; }

    button {
      min-height: 30px;
      padding: 3px 11px;
      border: 1px solid var(--chip-border);
      border-radius: 15px;
      background: var(--chip-bg);
      color: var(--chip-text);
      font: 600 12px var(--font-body);
      cursor: pointer;

      &:hover { border-color: var(--accent); }

      &[aria-pressed=true] {
        border-color: var(--accent);
        background: var(--accent);
        color: var(--on-accent, #fff);
      }
    }

    // Beside "+ Option", drawn like it (themes/_rules.scss)
    .looks-chip {
      order: 2;
      border: 1px dashed color-mix(in srgb, var(--cat-block-text) 50%, transparent);
      background: transparent;
      color: var(--cat-block-text);
      opacity: .8;

      &:hover, &.set, &[aria-expanded=true] { opacity: 1; }
      &.set { border-style: solid; border-color: var(--accent); }
    }

    .looks-panel {
      order: 2;
      flex: 0 0 100%;
      min-width: 0;
      box-sizing: border-box;
      padding: 12px;
      border: 1px solid color-mix(in srgb, var(--cat-block-text) 22%, transparent);
      border-radius: 12px;
      container: looks-panel / inline-size;
    }

    .looks-layout { display: grid; grid-template-columns: minmax(0, 1fr) minmax(190px, 300px); gap: 10px 16px; }
    .rows { display: grid; gap: 10px; align-content: start; min-width: 0; }
    .look-row { display: grid; gap: 4px; }
    .look-name { color: var(--cat-block-text); font: 700 12px var(--font-body); }
    .look-says { color: var(--cat-block-text); font: 12px/1.35 var(--font-body); opacity: .75; }
    .look-choices, .look-buttons { display: flex; flex-wrap: wrap; gap: 6px; }
    .look-buttons { grid-column: 1 / -1; }
    .quiet { background: transparent; border-color: transparent; color: var(--cat-block-text); }

    // By the panel's own width: a step deep inside other blocks is narrow in a wide window too
    @container looks-panel (max-width: 520px) {
      .looks-layout { grid-template-columns: minmax(0, 1fr); }
      app-look-stage { order: -1; } // in sight while choosing
    }

    @media (pointer: coarse) {
      button { min-height: 40px; border-radius: 20px; padding: 6px 14px; }
    }
  `,
})
export class LooksComponent {
  private fb = inject(FormBuilder);
  private readonly theme = inject(ThemeService);

  /** The step's settings that are looks, from the catalog. */
  readonly looks = input.required<Parameter[]>();
  /** The step's settings as the form keeps them (automatic = not there). */
  readonly settings = input.required<FormArray>();

  readonly open = signal(false);
  private readonly stage = viewChild(LookStageComponent);

  /** Only a step that moves cards has something to play on the small table. */
  get movesCards(): boolean {
    return this.looks().some(p => p.key === 'travels');
  }

  optionsOf(look: Parameter): SelectOption[] {
    return Array.isArray(look.args) ? look.args : [];
  }

  /** What is chosen, in words, for the chip. */
  get chosen(): string[] {
    return this.looks().map(look => {
      const value = this.valueOf(look);
      if (value === this.usual(look)) return '';
      const words = this.optionsOf(look).find(o => String(o.value) === value)?.display.toLowerCase() ?? value;
      return words === 'yes' || words === 'no' ? `${look.display.toLowerCase()}: ${words}` : words;
    }).filter(text => text);
  }

  /**
   * What the choice of a row does, in one line (a phone shows no tooltips): the engine's words for it. "Automatic" says
   * what it comes to beside the other rows' choices.
   */
  says(look: Parameter): string {
    const text = (value: string) => this.optionsOf(look).find(o => String(o.value) === value)?.description || look.description || '';
    const value = this.valueOf(look), comesTo = String(meant(this.look())[look.key as keyof MoveLook] ?? value);
    return comesTo === value ? text(value) : `What fits: ${text(comesTo).replace(/^./, first => first.toLowerCase())}`;
  }

  isChosen(look: Parameter, option: SelectOption): boolean {
    return String(option.value) === this.valueOf(look);
  }

  choose(look: Parameter, option: SelectOption) {
    this.set(look, String(option.value));
    this.show();
  }

  clear() {
    this.looks().forEach(look => this.set(look, this.usual(look)));
    this.show();
  }

  toggle() {
    this.open.update(open => !open);
    if (this.open()) setTimeout(() => this.show()); // once the table is there
  }

  /** What was chosen plays by itself, unless this person wants nothing to move (then only when they ask for it). */
  private show() {
    if (!this.theme.still) this.play();
  }

  play() {
    void this.stage()?.play(this.look());
  }

  /** What is chosen, as the moves read it. */
  private look(): MoveLook {
    return Object.fromEntries(this.looks().map(one => [one.key!, Number(this.valueOf(one)) || 0]));
  }

  private usual(look: Parameter): string {
    return String(look.defaultValue ?? '0');
  }

  private valueOf(look: Parameter): string {
    const value = this.settings().controls.find(c => c.value?.id === look.id)?.value?.value;
    return value == null || value === '' ? this.usual(look) : String(value);
  }

  /** The engine's own choice is not written down, so a step nobody touched stays as it was. */
  private set(look: Parameter, value: string) {
    const settings = this.settings(), at = settings.controls.findIndex(c => c.value?.id === look.id);
    if (value === this.usual(look)) {
      if (at >= 0) settings.removeAt(at);
    } else if (at >= 0) settings.at(at).get('value')!.setValue(value);
    else settings.push(this.fb.group({id: [look.id, Validators.required], value: [value, Validators.required]}));
    settings.markAsDirty();
  }
}
