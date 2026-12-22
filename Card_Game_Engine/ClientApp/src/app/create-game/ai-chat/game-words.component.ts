import {Component, input} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {RulesTextComponent} from '../../shared/components/rules-text/rules-text.component';

/**
 * v0.54: what the AI says about the game it made: what it is, in a few sentences, and the rules as it built them,
 * folded. They go with the game (its description and "How to play").
 */
@Component({
  selector: 'app-game-words',
  imports: [MatIcon, RulesTextComponent],
  template: `
    @if (about()) { <p class="about selectable">{{ about() }}</p> }
    @if (rules()) {
      <details class="rules">
        <summary><mat-icon>menu_book</mat-icon> How to play <span class="hint">The rules as the AI built them. Players can read them on the table.</span></summary>
        <app-rules-text [text]="rules()" class="selectable"></app-rules-text>
      </details>
    }
  `,
  styles: `
    .about { margin: 0 0 8px; line-height: 1.5; }
    .rules {
      margin: 0 0 8px; border: 1px solid var(--border); border-radius: var(--radius-md); background: var(--surface-1);
      font-size: .92em;
    }
    summary {
      display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; padding: 8px 12px; font-weight: 600; cursor: pointer;
      list-style: none;
    }
    summary::-webkit-details-marker { display: none; }
    summary::after { content: 'Show'; margin-left: auto; font-weight: 600; font-size: .9em; color: var(--accent); }
    [open] > summary::after { content: 'Hide'; }
    summary:focus-visible { outline: 2px solid var(--accent); outline-offset: 1px; border-radius: var(--radius-md); }
    mat-icon { width: 18px; height: 18px; font-size: 18px; }
    .hint { order: 1; flex-basis: 100%; font-weight: 400; font-size: .85em; color: var(--text-muted); }
    app-rules-text { padding: 0 12px 10px; }
  `,
})
export class GameWordsComponent {
  readonly about = input<string | null>(null);
  readonly rules = input<string | null>(null);
}
