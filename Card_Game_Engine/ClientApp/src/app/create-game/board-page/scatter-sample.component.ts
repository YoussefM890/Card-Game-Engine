import {Component, computed, input, linkedSignal} from '@angular/core';
import {CardSpot, placeCards} from '../../_reusable-components/cell-cards/cell-layouts';

/** The biggest the sample gets, in px. */
const ROOM = {w: 116, h: 92};
/** So many cards lie in it. */
const CARDS = 4;

interface SampleCard {
  id: number;
  at: CardSpot;
}

const thrown = (id: number): SampleCard => ({id, at: {x: Math.random(), y: Math.random()}});

/**
 * v0.61, the Board page: a cell of this size with a messy pile in it, laid out as on the table (cell-layouts.ts): where the
 * last card lies. A click lays another card, as each move does.
 */
@Component({
  selector: 'app-scatter-sample',
  template: `
    <button (click)="lay()" [style.height.px]="size().h" [style.width.px]="size().w" aria-label="Lay another card"
            title="Click: another card lands" type="button">
      @for (card of drawn(); track card.id) {
        <i [class.last]="card.last" [style.height.px]="card.place.height" [style.left.px]="card.place.x - card.place.width / 2"
           [style.top.px]="card.place.y - card.place.height / 2" [style.transform]="'rotate(' + card.place.rotate + 'deg)'"
           [style.width.px]="card.place.width" [style.z-index]="card.id"></i>
      }
    </button>
  `,
  styles: `
    button {
      position: relative;
      display: block;
      flex: none;
      padding: 0;
      border: 1px dashed var(--border-strong);
      border-radius: 6px;
      background: transparent;
      cursor: pointer;
    }

    i {
      position: absolute;
      border: 1px solid var(--border-strong);
      border-radius: 3px;
      background: var(--surface-2);
      transition: left 0.26s ease, top 0.26s ease, transform 0.26s ease;
    }

    .last {
      border-color: var(--accent);
      background: var(--accent);
    }
  `,
})
export class ScatterSampleComponent {
  readonly anywhere = input(false);
  readonly cols = input(1);
  readonly rows = input(1);

  /** From the top down. */
  private readonly cards = linkedSignal<boolean, SampleCard[]>({
    source: this.anywhere,
    computation: () => Array.from({length: CARDS}, (_, i) => thrown(CARDS - i)),
  });

  readonly size = computed(() => {
    const part = Math.min(ROOM.w / (this.cols() * 3), ROOM.h / (this.rows() * 4));
    return {w: this.cols() * 3 * part, h: this.rows() * 4 * part, part};
  });

  readonly drawn = computed(() => {
    const cards = this.cards(), {w, h, part} = this.size();
    const places = placeCards('scatter', cards.length, w, h, cards.map(card => card.id),
      {unitWidth: 3 * part, unitHeight: 4 * part, spots: this.anywhere() ? cards.map(card => card.at) : undefined});
    return cards.map((card, i) => ({id: card.id, place: places[i], last: i === 0}));
  });

  lay() {
    this.cards.update(cards => [thrown(cards[0].id + 1), ...cards.slice(0, CARDS - 1)]);
  }
}
