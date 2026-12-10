import {Component, computed, input, output} from '@angular/core';
import {AskField} from '../namespace/classes/game';

/**
 * One value a player chooses (v0.41): an option in the lobby or the question the rules ask (Ask). A list for
 * choices, numbers with a list and players; a number box (with its range) for free numbers; Yes / No buttons.
 * Read-only, it shows the value as text (what the others see while the host chooses).
 */
@Component({
  selector: 'app-ask-field',
  template: `
    @let f = field();
    @if (readonly()) {
      <span class="ask-value">{{ label() }}</span>
    } @else {
      @switch (f.kind) {
        @case ('yesno') {
          <span class="ask-toggle" role="radiogroup" [attr.aria-label]="f.name">
            @for (c of f.choices; track c.value) {
              <button (click)="changed.emit(c.value)" [attr.aria-checked]="c.value === f.value"
                      [class.on]="c.value === f.value" role="radio" type="button">{{ c.label }}</button>
            }
          </span>
        }
        @case ('number') {
          <input #box (change)="pickNumber(box)" (keydown.enter)="box.blur()" [attr.aria-label]="f.name"
                 [attr.max]="f.max ?? null" [attr.min]="f.min ?? null" [value]="f.value" class="ask-number"
                 inputmode="numeric" step="1" type="number">
          @if (range()) {
            <span class="ask-range">{{ range() }}</span>
          }
        }
        @default {
          <select #pick (change)="changed.emit(pick.value)" [attr.aria-label]="f.name" class="ask-select">
            @if (!hasValue()) {
              <option disabled selected value="">Choose…</option>
            }
            @for (c of f.choices; track c.value) {
              <option [selected]="c.value === f.value" [value]="c.value">{{ c.label }}</option>
            }
          </select>
        }
      }
    }
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 8px;
    }

    .ask-value {
      font-weight: 600;
    }

    .ask-select, .ask-number {
      min-height: 36px;
      padding: 4px 10px;
      border: 1px solid color-mix(in srgb, currentColor 35%, transparent);
      border-radius: 8px;
      background: var(--surface-1);
      color: var(--text);
      font: inherit;
    }

    .ask-select {
      min-width: 120px;
    }

    .ask-number {
      width: 90px;
    }

    .ask-range {
      font-size: 13px;
      opacity: 0.7;
    }

    .ask-toggle {
      display: inline-flex;
      border: 1px solid color-mix(in srgb, currentColor 35%, transparent);
      border-radius: 8px;
      overflow: hidden;

      button {
        min-width: 56px;
        min-height: 36px;
        padding: 4px 12px;
        border: 0;
        background: transparent;
        color: inherit;
        font: inherit;
        cursor: pointer;

        &.on {
          background: var(--accent);
          color: var(--accent-contrast);
          font-weight: 600;
        }
      }
    }
  `,
})
export class AskFieldComponent {
  readonly field = input.required<AskField>();
  readonly readonly = input(false);
  readonly changed = output<string>();

  readonly hasValue = computed(() => this.field().choices.some(c => c.value === this.field().value));

  /** The value as players read it. */
  readonly label = computed(() => {
    const f = this.field();
    return f.choices.find(c => c.value === f.value)?.label ?? (f.value === '' ? '-' : f.value);
  });

  readonly range = computed(() => {
    const {min, max} = this.field();
    if (min != null && max != null) return `${min} to ${max}`;
    if (min != null) return `${min} or more`;
    if (max != null) return `up to ${max}`;
    return '';
  });

  /**
   * A typed number, kept within its range (9 of "1 to 5" becomes 5) and whole, so the box shows what is sent: the
   * server refuses anything else and the box would keep showing a number nobody plays with. Empty or not a number:
   * the box goes back to the value.
   */
  pickNumber(box: HTMLInputElement) {
    const {min, max, value} = this.field();
    const typed = Math.round(Number(box.value));
    if (box.value.trim() === '' || !Number.isFinite(typed)) {
      box.value = value;
      return;
    }
    const kept = Math.min(max ?? Infinity, Math.max(min ?? -Infinity, typed));
    box.value = String(kept);
    this.changed.emit(box.value);
  }
}
