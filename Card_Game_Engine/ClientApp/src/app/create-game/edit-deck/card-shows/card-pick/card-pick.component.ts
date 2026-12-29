import {Component, computed, input, linkedSignal, output, signal, untracked} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {CardComponent} from '../../../../_reusable-components/card/card.component';
import {CardLook} from '../../../../_reusable-components/card/card-visuals';
import {ReadyShow} from '../../../../shared/card-values/settings';
import {ShownValue} from '../../../../shared/card-values/model';
import {cardKey as key} from '../../../../shared/card-values/picked-cards';

/** A card of the deck as it can be picked: all its copies are one. */
export interface PickableCard {
  name: string;
  /** What else finds it: its rank, suit and values in words. */
  words: string;
  card: CardLook & { isFaceUp: true, shows?: ShownValue[] };
}

/** More cards than this get a box to find one by its name. */
const FIND_FROM = 12;

/**
 * v0.61: picks cards of the deck by looking at them: a tap takes a card or leaves it out. Cards of the same name are one,
 * so a copy made later is picked too.
 */
@Component({
  selector: 'app-card-pick',
  imports: [MatIcon, CardComponent],
  templateUrl: './card-pick.component.html',
  styleUrl: './card-pick.component.scss',
})
export class CardPickComponent {
  readonly cards = input.required<PickableCard[]>();
  readonly picked = input.required<readonly string[]>();
  readonly shows = input<ReadyShow[]>([]);
  /** What is picked for: another one starts again, with its own cards in front. */
  readonly of = input<unknown>();
  readonly label = input('Its cards');
  readonly changed = output<string[]>();

  /** The cards that were picked when this opened come first; they stay where they are while the maker taps. */
  private readonly front = linkedSignal({source: this.of, computation: () => new Set(untracked(this.picked).map(key))});
  private readonly inOrder = computed(() => {
    const first = (one: PickableCard) => this.front().has(key(one.name));
    return [...this.cards().filter(first), ...this.cards().filter(one => !first(one))];
  });

  readonly find = signal('');
  readonly canFind = computed(() => this.cards().length > FIND_FROM);
  readonly seen = computed(() => {
    const words = this.canFind() ? this.find().trim().toLowerCase().split(/\s+/).filter(word => word) : [];
    return this.inOrder().filter(({name, words: more}) => words.every(word => `${name} ${more}`.toLowerCase().includes(word)));
  });
  private readonly names = computed(() => new Set(this.picked().map(key)));
  readonly count = computed(() => this.cards().filter(({name}) => this.names().has(key(name))).length);
  readonly allSeen = computed(() => this.seen().length > 0 && this.seen().every(({name}) => this.isPicked(name)));

  isPicked(name: string): boolean {
    return this.names().has(key(name));
  }

  toggle(name: string) {
    this.give(one => key(one) === key(name) ? !this.isPicked(one) : this.isPicked(one));
  }

  /** All that are seen now (after a search: only those), or none of them. */
  take(all: boolean) {
    const seen = new Set(this.seen().map(({name}) => key(name)));
    this.give(one => seen.has(key(one)) ? all : this.isPicked(one));
  }

  /** In the order of the deck, so the same pick is always written the same. */
  private give(picked: (name: string) => boolean) {
    this.changed.emit(this.cards().map(({name}) => name).filter(picked));
  }
}
