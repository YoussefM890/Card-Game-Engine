import {Component, computed, input} from '@angular/core';
import {parseMessageText} from "./message-text";

/** A message's text with its lines and bold words (see message-text.ts); plain text looks as before. */
@Component({
  selector: 'app-message-text',
  template: `@for (line of lines(); track $index) {<span [class.block]="lines().length > 1" class="ml">@for (part of line; track $index) {@if (part.bold) {<b>{{ part.text }}</b>} @else {{{ part.text }}}}</span>}`,
  styles: `
    :host { display: contents; }
    .ml.block { display: block; min-height: 1.3em; }
    b { font-weight: 700; color: var(--table-accent, var(--accent)); }
  `
})
export class MessageTextComponent {
  readonly text = input<string | null | undefined>('');
  readonly lines = computed(() => parseMessageText(this.text()));
}
