import {Component, computed, input} from '@angular/core';
import {FIGURES} from '../../shared/card-values/figures';

/** v0.57: the drawing a message shows (Show Message's Icon), as large as its words. Nothing for a name nobody drew. */
@Component({
  selector: 'app-message-icon',
  template: `
    @if (shape(); as d) {
      <svg aria-hidden="true" viewBox="-15 -15 30 30"><path [attr.d]="d" fill-rule="evenodd"></path></svg>
    }
  `,
  styles: `
    :host { display: inline-block; flex: none; }
    :host:empty { display: none; }
    svg { display: block; width: 1.5em; height: 1.5em; fill: var(--msg-tint, var(--table-accent, currentColor)); }
  `,
})
export class MessageIconComponent {
  readonly name = input<string | null | undefined>(null);
  readonly shape = computed(() => FIGURES[this.name() ?? '']?.d ?? null);
}
