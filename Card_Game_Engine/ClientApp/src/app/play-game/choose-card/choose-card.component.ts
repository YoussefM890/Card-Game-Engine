import {Component, computed, DestroyRef, effect, ElementRef, inject, input, output, signal, untracked, viewChild, viewChildren} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {CardComponent} from '../../_reusable-components/card/card.component';
import {ThemeService} from '../../shared/services/theme.service';
import {MessageTextComponent} from '../game-messages/message-text.component';
import {OfferedCard, QuestionView} from '../namespace/classes/game';
import {ClockFaceComponent} from '../table-clocks/clock-face.component';
import {TableClock} from '../table-clocks/table-clocks.service';

const RATIO = 4 / 3, GAP = 14;
/** Never smaller than a finger can tell apart; with more cards than fit like this the list scrolls. */
const SMALLEST = 64, WIDEST = 230;
/** The others see at most this many of the cards, small. */
const SHOWN = 8;

/**
 * v0.59: a question answered with a card ("choose one", Ask with cards). For whoever answers the cards come up from where
 * they lie, big before the dark table, and a tap takes one; "See the table" puts them away for a moment. The others read
 * who chooses, with the cards as they may see them.
 */
@Component({
  selector: 'app-choose-card',
  imports: [CardComponent, ClockFaceComponent, MatIcon, MessageTextComponent],
  templateUrl: './choose-card.component.html',
  styleUrl: './choose-card.component.scss',
})
export class ChooseCardComponent {
  private readonly theme = inject(ThemeService);

  readonly question = input.required<QuestionView>();
  readonly board = input<HTMLElement | null>(null);
  /** Cards are still on their way: nothing can be taken yet. */
  readonly busy = input(false);
  /** v0.60: the timer that limits it. */
  readonly clock = input<TableClock | null>(null);
  /** The number of the card taken, from 1. */
  readonly chosen = output<string>();
  /** The player goes back (the question lets them). */
  readonly back = output<void>();

  protected readonly asked = computed(() => !!this.question().field);
  protected readonly cards = computed(() => this.question().cards ?? []);
  /** What the others see of them, and how many more there are. */
  protected readonly few = computed(() => this.cards().slice(0, SHOWN));
  protected readonly more = computed(() => this.cards().length - this.few().length);

  /** The player looks at the table meanwhile. */
  protected readonly away = signal(false);
  protected readonly taken = signal<number | null>(null);

  private readonly room = viewChild<ElementRef<HTMLElement>>('room');
  private readonly shown = viewChildren<ElementRef<HTMLElement>>('one');
  private readonly size = signal({width: 0, height: 0});
  /** As big as they can all be without lying over each other. */
  protected readonly cardWidth = computed(() => {
    const {width, height} = this.size(), n = this.cards().length;
    let best = 0;
    for (let columns = 1; columns <= n; columns++) {
      const rows = Math.ceil(n / columns);
      best = Math.max(best, Math.min((width - GAP * (columns - 1)) / columns, (height - GAP * (rows - 1)) / rows / RATIO));
    }
    return Math.floor(Math.min(WIDEST, Math.max(SMALLEST, best)));
  });
  /** Rows of about as many cards (5 and 4, not 6 and 3), so that they keep clear of the table's buttons in the corner. */
  protected readonly inARow = computed(() => {
    const n = this.cards().length, fit = Math.max(1, Math.floor((this.size().width + GAP) / (this.cardWidth() + GAP)));
    return Math.ceil(n / Math.ceil(n / fit)) || 1;
  });

  constructor() {
    const watch = new ResizeObserver(([entry]) => this.size.set({width: entry.contentRect.width, height: entry.contentRect.height}));
    effect(() => {
      const room = this.room()?.nativeElement;
      watch.disconnect();
      if (room) watch.observe(room);
    });
    inject(DestroyRef).onDestroy(() => watch.disconnect());
    // The same question again after a tap: the answer wasn't taken
    effect(() => {
      this.question();
      untracked(() => this.taken.set(null));
    });
    let came = false;
    effect(() => {
      const shown = this.shown();
      if (!shown.length) came = false;
      else if (!came && this.size().width) {
        came = true;
        untracked(() => this.comeUp(shown.map(one => one.nativeElement)));
      }
    });
  }

  take(nth: number) {
    if (this.busy() || this.taken() !== null) return;
    this.taken.set(nth);
    this.chosen.emit(String(nth + 1));
  }

  /** From its place on the table to its place before the eyes. */
  private comeUp(shown: HTMLElement[]) {
    if (this.theme.still) return;
    const ends = shown.map(el => el.getBoundingClientRect());
    shown.forEach((el, i) => {
      const from = this.liesAt(this.cards()[i]), end = ends[i];
      if (!from || !end.width) return;
      const x = from.left + from.width / 2 - end.left - end.width / 2, y = from.top + from.height / 2 - end.top - end.height / 2;
      el.animate([{transform: `translate(${x}px, ${y}px) scale(${Math.min(1, from.width / end.width)})`, opacity: .4}, {opacity: 1, offset: .35}, {transform: 'none', opacity: 1}],
        {duration: 380, delay: Math.min(i, 8) * 45, easing: 'cubic-bezier(.2, .8, .25, 1)', fill: 'backwards'});
    });
  }

  private liesAt(card: OfferedCard): DOMRect | null {
    const cell = this.board()?.querySelector(`[data-cell-id="${card.cell}"]`);
    const own = card.place == null ? null : cell?.querySelector(`[data-index="${card.place}"]`);
    return (own ?? cell?.querySelector('app-card') ?? cell)?.getBoundingClientRect() ?? null;
  }
}
