import {ChangeDetectionStrategy, Component, computed, input, output} from '@angular/core';
import {CHAPTERS, collection} from './chapters';
import {HOME} from './sam-says';

/** v0.63: the collection, a card for each chapter: won ones show their face, the next one can be started, the others wait. */
@Component({
  selector: 'app-chapter-cards',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ol [class.small]="small()" [style.--row]="row">
      @for (c of cards(); track c.key) {
        <li [class.done]="c.done" [class.next]="c.next" [title]="c.title + (c.open ? '' : ' (' + soon + ')')">
          @if (small()) {
            <span [class.joker]="c.done && !c.card.suit" [class.red]="c.red" class="sheet">{{ c.done ? c.card.rank + c.card.suit : c.id }}</span>
          } @else {
            <button (click)="picked.emit(c.key)" [attr.aria-label]="c.id + '. ' + c.title + (c.done ? ', done' : c.open ? '' : ', ' + soon)" [disabled]="!c.open || waiting()" type="button">
              <span [class.joker]="c.done && !c.card.suit" [class.red]="c.red" class="sheet">{{ c.done ? c.card.rank + c.card.suit : c.id }}</span>
              <span class="title">{{ c.title }}</span>
            </button>
          }
        </li>
      }
    </ol>`,
  styles: `
    ol { display: grid; grid-template-columns: repeat(var(--row), minmax(0, 1fr)); gap: 8px; margin: 0; padding: 0; list-style: none; }
    button {
      display: block; width: 100%; padding: 0; border: 0; background: none; color: var(--text-muted);
      font: 500 12px/1.25 var(--font-body, sans-serif); text-align: center; cursor: pointer;
    }
    button:disabled { cursor: default; }
    button:focus-visible { outline: 3px solid var(--focus-ring); outline-offset: 3px; border-radius: 9px; }
    .title { display: block; margin-top: 6px; }
    .sheet {
      display: grid; place-content: center; aspect-ratio: 5 / 7; max-width: 84px; margin: auto; border: 2px dashed var(--border-strong);
      border-radius: 9px; color: var(--text-faint); font-size: 20px; font-weight: 600;
    }
    .done .sheet { border: 2px solid #534ab7; background: #fffdf8; color: #26215c; }
    .done .sheet.red { color: #c22f3f; }
    .next .sheet { border: 2px solid var(--accent); background: var(--accent-soft); color: var(--accent); }
    .next .title, .done .title { color: var(--text); }
    .small { gap: 6px; }
    .small .sheet { font-size: 14px; border-radius: 6px; }
    .sheet.joker { font-size: 14px; }
    .small .sheet.joker { font-size: 10px; }
    @media (hover: hover) {
      button:hover:not(:disabled) .sheet { transform: translateY(-4px); }
    }
    .sheet { transition: transform .15s ease; }`,
})
export class ChapterCardsComponent {
  /** The chapters that are finished. */
  readonly finished = input.required<ReadonlySet<string>>();
  readonly small = input(false);
  readonly waiting = input(false);
  readonly picked = output<string>();

  protected readonly soon = HOME.soon;
  /** So many in a row: a suit, and what comes after it beside it as long as that is only the ace of spades and the joker. */
  protected readonly row = CHAPTERS.length > 15 ? 13 : CHAPTERS.length;
  protected readonly cards = computed(() => collection(this.finished()).map(c => ({...c, red: c.card.suit === '♥' || c.card.suit === '♦'})));
}
