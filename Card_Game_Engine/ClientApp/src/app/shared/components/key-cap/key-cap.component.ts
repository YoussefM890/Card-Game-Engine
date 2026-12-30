import {Component, input} from '@angular/core';
import {keyCap} from '../../functions/keys';

/** v0.62: a key as it stands on a keyboard. Beside what it does while playing it shows on a computer only (`always`: the builder's). */
@Component({
  selector: 'app-key-cap',
  template: `<kbd>{{ cap(key()) }}</kbd>`,
  host: {'[class.always]': 'always()'},
  styles: `
    :host {
      display: none;
    }

    :host(.always) {
      display: inline-flex;
    }

    @media (hover: hover) and (pointer: fine) {
      :host {
        display: inline-flex;
      }
    }

    kbd {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      box-sizing: border-box;
      min-width: 1.9em;
      height: 1.85em;
      padding: 0 0.5em;
      border: 1px solid rgba(255, 255, 255, 0.45);
      border-bottom-width: 3px;
      border-radius: 0.45em;
      background: rgba(16, 12, 42, 0.78);
      color: #fff;
      font: 700 1em/1 var(--font-body);
    }
  `,
})
export class KeyCapComponent {
  readonly key = input.required<string>();
  /** Also without a mouse. */
  readonly always = input(false);
  protected readonly cap = keyCap;
}
