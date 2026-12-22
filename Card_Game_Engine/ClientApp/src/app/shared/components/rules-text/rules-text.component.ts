import {Component, computed, input} from '@angular/core';
import {parseMessageText} from '../../../play-game/game-messages/message-text';
import {rulesLines} from '../../functions/rules-text';

/** v0.54: a game's "How to play" text (rules-text.ts), the same in the AI chat, the builder and on the table. */
@Component({
  selector: 'app-rules-text',
  template: `
    @for (line of lines(); track $index) {
      <div [class]="line.kind" [class.inner]="line.inner">
        @for (part of line.parts; track $index) {@if (part.bold) {<b>{{ part.text }}</b>} @else {{{ part.text }}}}
      </div>
    }
  `,
  styles: `
    :host { display: block; line-height: 1.5; overflow-wrap: anywhere; }
    .head { margin: 12px 0 2px; font-weight: 700; }
    .head:first-child { margin-top: 0; }
    .line { margin: 2px 0; }
    .item { position: relative; margin: 2px 0; padding-left: 16px; }
    .item.inner { margin-left: 16px; }
    .item::before {
      content: ''; position: absolute; left: 3px; top: .62em; width: 5px; height: 5px; border-radius: 50%;
      background: var(--accent);
    }
  `,
})
export class RulesTextComponent {
  readonly text = input<string | null | undefined>('');
  readonly lines = computed(() => rulesLines(this.text()).map(line => ({...line, parts: parseMessageText(line.text)[0] ?? []})));
}
