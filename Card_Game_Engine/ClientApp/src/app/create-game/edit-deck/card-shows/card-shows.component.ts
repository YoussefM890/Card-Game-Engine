import {Component, computed, inject, input, linkedSignal, output, signal} from '@angular/core';
import {NgTemplateOutlet} from "@angular/common";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatCheckbox} from "@angular/material/checkbox";
import {MatDialog} from "@angular/material/dialog";
import {MatFormField, MatHint, MatLabel} from "@angular/material/form-field";
import {MatIcon} from "@angular/material/icon";
import {MatInput} from "@angular/material/input";
import {MatMenu, MatMenuItem, MatMenuTrigger} from "@angular/material/menu";
import {MatTooltip} from "@angular/material/tooltip";
import {CardComponent} from "../../../_reusable-components/card/card.component";
import {TRAVELS} from "../../../shared/card-values/changes";
import {EFFECTS} from "../../../shared/card-values/effects";
import {LibraryPart} from "../../../shared/card-values/library";
import {HEIGHT, WIDTH} from "../../../shared/card-values/look";
import {LOOKS, aboutLook} from "../../../shared/card-values/looks";
import {
  CardShow, ColorMode, Higher, LEVEL_WORDS, LONGEST_WORD, MOST_STATES, MOST_VALUES, PALETTES, PLACES, Palette, Place, Seat, ShowSettings, ShownValue, WHEN_NOT_NORMAL
} from "../../../shared/card-values/model";
import {cardKey, differentNames, isOnCard, isState, leftOutOn, shareACard, withRoom} from "../../../shared/card-values/picked-cards";
import {RANGES, ReadyShow, Spot, lookAt, readyShow, settingsOf, spotOf, standing, withSettings} from "../../../shared/card-values/settings";
import {FormulaInkDirective} from "../../../shared/directives/formula-ink.directive";
import {GameFiles} from "../../../shared/files/file-rules";
import {NOTHING_BEHIND} from "../../../_reusable-components/card/card-visuals";
import {CardShowsResult} from "../../../shared/services/game-check.service";
import {TableLook, TableLookDirective} from "../../../shared/table-look/table-look.directive";
import {CardPickComponent, PickableCard} from "./card-pick/card-pick.component";
import {FigurePickComponent} from "./figure-pick/figure-pick.component";
import {LookLibraryComponent, LookLibraryData} from "./look-library/look-library.component";
import {WholeTextDirective} from "../../../shared/directives/whole-text.directive";

/** The text has these words, not as the beginning of a longer name (this.Fire in this.Firepower). */
const nameStands = (text: string, words: string): boolean =>
  text.split(words).slice(1).some(rest => !/^[\p{L}\p{N}_]/u.test(rest));

/** A deck card as the Deck page draws it. */
interface DeckView {
  value: number;
  suit: number;
  name: string;
  face?: string | null;
  behind?: string | null;
  showName?: boolean | null;
  /** v0.61: its rank and suit in words, to find it by. */
  words?: string;
}

/** Something each card has that can be shown on it: a card variable, or Rank, Suit or Color. */
export interface ShowSource {
  /** Its formula: this.Health. */
  formula: string;
  /** The variable's id (null: Rank, Suit or Color). */
  id: number | null;
  name: string;
  kind: 'number' | 'yes' | 'choice';
  min: number | null;
  max: number | null;
  /** Players may see it. */
  seen: boolean;
  /** What each deck card starts with, in deck order (missing until the server answered). */
  values: (string | undefined)[];
}

type Text = 'value' | 'name' | 'normal' | 'empty' | 'full' | 'when';
type Part = 'shows' | 'look' | 'place' | 'change';
const FORMULA = {formula: '', id: null, name: '', kind: 'number', min: null, max: null, seen: true, values: []} as ShowSource;
/** How close to one of the nine places a dragged value jumps to it, in hundredths of the card's width. */
const SNAP = 5;

/**
 * "On the card": which values the cards of the game show, and how. A value is picked, its look comes from the library on
 * the maker's own card, and then everything about it can be changed: dragged to its place, colored, sized, and what is
 * seen when it changes. The numbers are the engine's own; the try buttons play a change the way the table does.
 */
@Component({
  selector: 'app-card-shows',
  imports: [
    WholeTextDirective, NgTemplateOutlet, MatButton, MatIconButton, MatCheckbox, MatFormField, MatHint, MatIcon, MatInput, MatLabel, MatMenu, MatMenuItem,
    MatMenuTrigger, MatTooltip, CardComponent, CardPickComponent, FigurePickComponent, FormulaInkDirective, TableLookDirective,
  ],
  templateUrl: './card-shows.component.html',
  styleUrls: ['./card-shows.component.scss', './card-shows-settings.component.scss']
})
export class CardShowsComponent {
  private readonly dialog = inject(MatDialog);

  readonly shows = input.required<CardShow[]>();
  readonly cards = input.required<DeckView[]>();
  readonly sources = input.required<ShowSource[]>();
  /** What the engine says the deck's cards show (null: not known yet). */
  readonly facts = input<CardShowsResult | null>(null);
  /** The game's table, and what is behind its cards (v0.57): a card the table shows through is tried on that table. */
  readonly table = input<TableLook | null>(null);
  readonly tableFiles = input<GameFiles | null | undefined>(null);
  readonly background = input<string | null | undefined>(null);
  readonly changed = output<CardShow[]>();
  /** Players should be able to see this variable (its id). */
  readonly letSee = output<number>();

  readonly most = MOST_VALUES;
  readonly looks = LOOKS;
  readonly ranges = RANGES;
  readonly places = PLACES;
  readonly palettes = Object.entries(PALETTES).map(([name, colors]) => ({name, colors}));
  readonly colorModes: { id: ColorMode, name: string, text: string }[] = [
    {id: 'blend', name: 'Blend', text: 'The color runs from full to empty.'},
    {id: 'steps', name: 'Three steps', text: 'Full above 60%, half above 30%, then empty.'},
    {id: 'one', name: 'One color', text: 'Always the same color.'},
  ];
  readonly meanings: { id: Higher, name: string, text: string }[] = [
    {id: 'good', name: 'More is good', text: 'Health: going down is red, going up is green.'},
    {id: 'bad', name: 'More is bad', text: 'Cost: going up is red, going down is green.'},
    {id: 'neither', name: 'Neither', text: 'No good or bad color.'},
  ];
  readonly seats: { id: Seat, name: string, text: string }[] = [
    {id: 'on', name: 'On the icon', text: ''}, {id: 'corner', name: 'In its corner', text: 'The icon stays seen.'}, {id: 'beside', name: 'Beside it', text: ''},
  ];
  readonly about = aboutLook;
  /** The words of a look that says how the card is doing. */
  readonly levels = ['Above full', 'Full', 'Half', 'Low', 'Empty'];
  readonly usualWords = LEVEL_WORDS;
  readonly longestWord = LONGEST_WORD;
  readonly sizes = [{px: 118, name: 'Computer'}, {px: 70, name: 'Phone'}, {px: 42, name: 'Small'}];

  /** The values as they are edited; the game gets them when an edit ends (a slider let go, a card dropped). */
  readonly list = linkedSignal(() => this.shows());
  private readonly selectedId = signal<number | null>(null);
  readonly selected = computed<CardShow | null>(() => this.list().find(s => s.id === this.selectedId()) ?? this.list()[0] ?? null);
  readonly settings = computed(() => this.selected() ? settingsOf(this.selected()!) : null);
  readonly look = computed(() => this.settings() ? LOOKS[this.settings()!.look] : null);
  readonly source = computed(() => this.selected() ? this.sourceOf(this.selected()!) : null);

  /** The value players may not see that keeps it off the cards: the one it shows, or for a state one its formulas read. */
  readonly unseen = computed(() => {
    const show = this.selected(), from = this.source();
    if (from && !from.seen) return from;
    if (!show || !this.isState(show)) return null;
    const read = `${show.value} ${show.when ?? ''}`.toLowerCase();
    return this.sources().find(one => !one.seen && nameStands(read, one.formula.toLowerCase())) ?? null;
  });

  // ---- its settings, in four parts: one at a time, with the card always in view

  readonly part = signal<Part>('shows');
  readonly parts = computed(() => ([
    {id: 'shows', name: 'What it shows'}, {id: 'look', name: 'Look'}, {id: 'place', name: 'Place'}, {id: 'change', name: 'When it changes'},
  ] as { id: Part, name: string }[]).filter(({id}) => !(id === 'place' && this.look()?.whole && !this.look()?.places) && !(id === 'change' && this.isYesNo()) && !(id !== 'shows' && this.look()?.state)));
  /** The part being looked at; the first one where the value has no such part. */
  readonly shownPart = computed<Part>(() => this.parts().some(({id}) => id === this.part()) ? this.part() : 'shows');
  readonly partName = computed(() => this.parts().find(({id}) => id === this.shownPart())!.name);

  // ---- the card everything is tried on

  /** Every different card of the deck once: of those the value being edited is on. */
  readonly different = computed(() => {
    const show = this.selected(), all = this.everyCard();
    const on = show ? all.filter(({name}) => isOnCard(show, name)) : all;
    return on.length ? on : all;
  });
  private readonly everyCard = computed(() => {
    const seen = new Set<string>();
    return this.cards().flatMap((card, index) => {
      const key = `${card.name}|${card.face ?? ''}|${card.behind ?? ''}|${card.showName ?? ''}|${card.value}|${card.suit}`;
      return seen.has(key) ? [] : (seen.add(key), [{index, name: card.name}]);
    });
  });
  /** The place in the deck of the card being looked at. */
  private readonly at = signal(0);
  readonly shownAt = computed(() => Math.max(0, this.different().findIndex(({index}) => index === this.at())));
  readonly cardName = computed(() => this.different()[this.shownAt()]?.name ?? '');
  private readonly deckIndex = computed(() => this.different()[this.shownAt()]?.index ?? 0);
  /** What the try buttons made of its values. */
  private readonly tried = signal<Record<number, ShownValue>>({});

  /** The values this card has, and the one being edited. */
  private readonly there = computed(() => {
    const name = this.cardName(), list = this.list();
    return list.filter(show => show === this.selected() || isOnCard(show, name) && !leftOutOn(list, show, [name]).length);
  });
  readonly ready = computed<ReadyShow[]>(() => this.there().map(show => readyShow({show, name: this.nameOf(show)})));
  /** All of them, for the small cards to pick from. */
  readonly allReady = computed<ReadyShow[]>(() => this.list().map(show => readyShow({show, name: this.nameOf(show)})));
  /** What it shows now, tried or as the game starts; also what is hidden then, because it is being made here. */
  private readonly values = computed(() => this.there().map(show => {
    const value = this.tried()[show.id] ?? this.startOf(show);
    // (of the states only the one being made: a card that is all of them at once can't be read)
    return this.isState(show) && show !== this.selected() ? {...value, text: 'No'} : value;
  }));
  readonly view = computed(() => ({
    ...(this.cards()[this.deckIndex()] ?? {value: 0, suit: 0, name: 'Card', face: 'none'}), isFaceUp: true, id: -1 - this.deckIndex(), shows: this.values(),
  }));

  /** The table under the card, when it shows through it. */
  readonly under = computed(() => (this.view().behind || this.background()) === NOTHING_BEHIND ? this.table() : null);

  /** The part of the card each value takes; one that uses the whole card lies under the others and takes none. */
  private readonly taken = computed(() => this.takenBy(this.there()));

  private takenBy(shows: CardShow[]) {
    return shows.flatMap(show => {
      const ready = readyShow({show, name: this.nameOf(show)});
      return ready.look.state || ready.look.whole && !ready.look.places ? [] : [{
        id: ready.id, name: ready.name, whole: !!ready.look.whole, spot: this.spot(ready, this.tried()[show.id] ?? this.startOf(show)),
      }];
    });
  }

  /** The other values that are on one of its cards. */
  private besides(show: CardShow) {
    return this.takenBy(this.list().filter(other => other.id !== show.id && shareACard(other, show, this.names())));
  }

  /** What can be taken hold of on the big card. */
  readonly handles = computed(() => this.look()?.state ? [] : this.taken().flatMap(({id, name, whole, spot}) => {
    if (whole) return [];
    return [{
      id, name, spot, left: (spot.x - spot.w / 2) / WIDTH * 100, top: (spot.y - spot.h / 2) / HEIGHT * 100,
      width: spot.w / WIDTH * 100, height: spot.h / HEIGHT * 100,
    }];
  }));

  /** What the maker should know about these values, each beside a way out where there is one. */
  readonly notes = computed(() => {
    const show = this.selected();
    if (!show) return [];
    const notes: string[] = [];
    const problem = this.facts()?.problems[show.id];
    if (this.isState(show)) {
      if (!show.value.trim() && !show.when?.trim()) notes.push('Write while what is true a card looks like this, like this.Frozen > 0.');
      else notes.push(...this.noRoom(show));
      return problem ? [...notes, problem] : notes;
    }
    if (!show.value.trim()) notes.push('Write what it shows first: a formula about the card, like this.Attack + 1.');
    if (problem) notes.push(problem);
    notes.push(...this.noRoom(show));
    const mine = this.taken().find(t => t.id === show.id);
    for (const other of this.besides(show))
      if (mine && covered(mine.spot, other.spot) > 0.2) notes.push(`It lies on ${other.name}. ${mine.whole ? 'Give it another place' : 'Drag one of them away'}.`);
    return notes;
  });

  /** v0.61: the cards that have so many already that they leave this one out. */
  private noRoom(show: CardShow): string[] {
    const cards = leftOutOn(this.list(), show, this.names());
    if (!cards.length) return [];
    const said = `A card shows ${this.isState(show) ? `${MOST_STATES} states` : `${MOST_VALUES} values`} at most`;
    if (!show.cards && cards.length >= this.names().length) return [`${said}: this one is left out.`];
    const more = cards.length - 3;
    return [`${said}: it is left out on ${more > 1 ? `${cards.slice(0, 3).join(', ')} and ${more} more` : cards.join(', ')}. Take another one off there, or leave ${cards.length === 1 ? 'that card' : 'those cards'} out here.`];
  }

  readonly hiddenAtStart = computed(() => !!this.selected() && isOnCard(this.selected()!, this.cardName()) && !!this.facts()?.hidden[this.deckIndex()]?.includes(this.selected()!.id));

  nameOf(show: CardShow): string {
    return show.name?.trim() || this.sourceOf(show)?.name || show.value.trim() || (this.isState(show) ? LOOKS[show.look!].name : 'A formula');
  }

  readonly isState = isState;

  /** No card has room for another value (or state). */
  readonly full = computed(() => !withRoom(this.list(), false, this.names()).length);
  readonly fullOfStates = computed(() => !withRoom(this.list(), true, this.names()).length);

  /** v0.61: a new value goes on every card, or on those that have room for it and don't show the same one already. */
  private whereRoom(show: CardShow, source: ShowSource | null = null): CardShow {
    const without = source ? this.without(source) : this.names();
    const cards = withRoom(this.list(), this.isState(show), this.names()).filter(name => without.includes(name));
    return cards.length < this.names().length ? {...show, cards} : show;
  }

  /** The cards that don't show this one yet. */
  private without(source: ShowSource): string[] {
    const shows = this.list().filter(show => this.sourceOf(show) === source);
    return this.names().filter(name => !shows.some(show => isOnCard(show, name)));
  }

  private sourceOf(show: CardShow): ShowSource | null {
    const formula = show.value.trim().toLowerCase();
    return this.sources().find(source => source.formula.toLowerCase() === formula) ?? null;
  }

  /** What a value starts with on the card being tried: the engine's answer, or the best guess until it is there. */
  private startOf(show: CardShow): ShownValue {
    const known = this.facts()?.cards[this.deckIndex()]?.find(v => v.id === show.id);
    const value: ShownValue = this.isState(show) ? {id: show.id, number: null, text: 'Yes', normal: null, full: null} : known ?? this.guess(show, this.sourceOf(show));
    // A yes/no is only drawn while it is yes: here it is always seen, or it could not be placed
    return value.text === 'No' ? {...value, text: 'Yes'} : value;
  }

  private guess(show: CardShow, source: ShowSource | null): ShownValue {
    const text = source?.values[this.deckIndex()], number = Number(text);
    const base = {id: show.id, normal: null, full: null, empty: Number(show.empty) || source?.min || null};
    if (source?.kind === 'yes') return {...base, number: 1, text: 'Yes'};
    if (source?.kind === 'choice') return {...base, number: null, text: text || source.name};
    const known = text !== undefined && Number.isFinite(number) ? number : 5;
    const full = Number(show.full) || source?.max || known;
    return {...base, number: known, text: null, normal: known, full};
  }

  private spot(ready: ReadyShow, value: ShownValue): Spot {
    return spotOf(ready, lookAt(ready, value, standing(value), false, ''), false);
  }

  /** A choice or a yes/no: nothing to count, so nothing to try and no bars. */
  readonly isWord = computed(() => !!this.selected() && this.wordly(this.startOf(this.selected()!)));

  private wordly(value: ShownValue): boolean {
    return value.number === null || value.text === 'Yes';
  }

  readonly isYesNo = computed(() => !!this.selected() && this.startOf(this.selected()!).text === 'Yes');

  /** Where a bar is empty and full while the maker writes nothing. */
  readonly emptyAt = computed(() => this.source()?.min ? `its least, ${this.source()!.min}` : '0');
  readonly fullAt = computed(() => typeof this.source()?.max === 'number' ? `its most, ${this.source()!.max}` : 'its normal');

  /** Its number (or word) is written, so it has a size of its own. */
  readonly hasNumber = computed(() => !!this.look()?.parts.includes('numberSize') && (!this.look()!.parts.includes('number') || this.settings()!.number));
  readonly sizeNames = computed(() => {
    const {parts} = this.look()!;
    if (this.isYesNo()) return ['Size', 'Icon size'];
    return [parts.includes('shape') || parts.includes('icon') ? 'Icon size' : 'Size', this.isWord() ? 'Word size' : 'Number size'];
  });

  // ---- picking

  select(id: number) {
    this.selectedId.set(id);
  }

  turn(by: number) {
    const count = this.different().length;
    if (count) this.at.set(this.different()[(this.shownAt() + by + count) % count].index);
    this.tried.set({});
  }

  /** Opens the values on this variable: its own, or the library for a new one (the Deck page's link beside it). */
  open(source: ShowSource) {
    const there = this.list().find(show => this.sourceOf(show) === source);
    if (there) this.select(there.id); else this.add(source);
  }

  /** What can be added: not on the cards yet, or v0.61 only on some of them (a heart on the heroes, a bar on the monsters). */
  readonly free = computed(() => this.sources().filter(source => {
    const there = this.list().filter(show => this.sourceOf(show) === source).length;
    return !there || this.without(source).length > 0 && this.without(source).length < this.names().length;
  }));

  /** A state: its look first, then while what is true. A yes/no of the cards is the likely one. */
  addState() {
    if (this.fullOfStates()) return;
    const id = Math.max(0, ...this.list().map(show => show.id)) + 1, known = this.sources().find(source => source.kind === 'yes');
    const show = this.whereRoom({id, value: '', look: 'iced', when: known?.formula ?? ''});
    this.library('state', show, {id, number: null, text: 'Yes', normal: null, full: null}, 'What can a card be?', picked => {
      this.list.update(list => [...list, picked]);
      this.select(id);
      this.part.set('shows');
      this.done();
    });
  }

  add(source: ShowSource | null) {
    if (this.full()) return;
    const id = Math.max(0, ...this.list().map(show => show.id)) + 1;
    const show = this.whereRoom({id, value: source?.formula ?? ''}, source);
    const value = this.guess(show, source ?? FORMULA);
    this.library('look', show, value, `How should ${source?.name ?? 'it'} look?`, picked => {
      const added = this.withFull(picked, source, value);
      this.list.update(list => [...list, this.inFreePlace(added)]);
      this.select(id);
      this.part.set(source ? 'look' : 'shows');
      this.done();
      if (source && !source.seen && source.id !== null) this.letSee.emit(source.id);
    });
  }

  /** A bar needs a full: where every card starts with nothing and no most is known, it gets one to begin with. */
  private withFull(show: CardShow, source: ShowSource | null, value: ShownValue): CardShow {
    if (!LOOKS[settingsOf(show).look].needsFull || show.full || this.wordly(value) || source?.max) return show;
    const some = source?.values.some(text => Number(text) > 0) ?? true;
    return some ? show : {...show, full: '10'};
  }

  /** The place its look comes with, or the first one where nothing lies yet. */
  private inFreePlace(show: CardShow): CardShow {
    const value = this.guess(show, this.sourceOf(show)), others = this.besides(show);
    const own = settingsOf(show).at;
    const {whole, places} = LOOKS[settingsOf(show).look];
    if (whole && !places) return show;
    for (const at of [own, 'top left', 'top right', 'bottom left', 'bottom right', 'top', 'bottom', 'left', 'right', 'center'] as Place[]) {
      if (places && !places.includes(at)) continue;
      const there = withSettings(show, {at});
      const ready = readyShow({show: there, name: ''});
      const spot = this.spot(ready, value);
      if (others.every(other => covered(spot, other.spot) < 0.1)) return there;
    }
    return show;
  }

  /** Another look, or another way to change, for the value being edited. */
  change(part: LibraryPart) {
    const show = this.selected();
    if (!show) return;
    if (part === 'look' && this.isState(show)) part = 'state';
    const name = this.nameOf(show);
    const title = {
      look: `How should ${name} look?`, state: 'What can a card be?', travel: `How does ${name} change?`, down: `When ${name} goes down`, up: `When ${name} goes up`,
    }[part];
    const value = this.startOf(show);
    this.library(part, show, value, title, picked => {
      this.put(part === 'look' ? this.inFreePlace(this.withFull(picked, this.sourceOf(show), value)) : picked);
      this.done();
    });
  }

  private library(part: LibraryPart, show: CardShow, value: ShownValue, title: string, then: (show: CardShow) => void) {
    const {shows, isFaceUp, id, ...card} = this.view();
    const data: LookLibraryData = {part, title, show, card, value, word: this.wordly(value)};
    this.dialog.open<LookLibraryComponent, LookLibraryData, CardShow>(LookLibraryComponent, {data, autoFocus: false, maxWidth: '96vw'})
      .afterClosed().subscribe(picked => picked && then(picked));
  }

  remove() {
    const show = this.selected();
    if (!show) return;
    this.list.update(list => list.filter(s => s.id !== show.id));
    this.selectedId.set(null);
    this.done();
  }

  /** Small cards show the first two values only. */
  first() {
    const show = this.selected();
    if (!show) return;
    this.list.update(list => [show, ...list.filter(s => s !== show)]);
    this.selectedId.set(show.id);
    this.done();
  }

  readonly isFirst = computed(() => this.list()[0] === this.selected());

  // ---- its settings

  private put(show: CardShow) {
    this.list.update(list => list.map(s => s.id === show.id ? show : s));
  }

  /** Changes settings of the value being edited; `done` false while a slider is still moving. */
  set(changes: Partial<ShowSettings>, done = true) {
    const show = this.selected();
    if (!show) return;
    this.put(withSettings(show, changes));
    if (done) this.done();
  }

  done() {
    this.changed.emit(this.list());
  }

  write(key: Text, text: string) {
    const show = this.selected();
    if (!show) return;
    const next = {...show, [key]: text};
    if (key !== 'value' && !text.trim()) delete next[key];
    this.put(next);
    this.tried.set({});
    this.done();
  }

  readonly when = computed<'always' | 'not normal' | 'condition'>(() => {
    const when = this.selected()?.when?.trim();
    return !when ? 'always' : when.toLowerCase() === WHEN_NOT_NORMAL ? 'not normal' : 'condition';
  });
  readonly whens = [
    {id: 'always', name: 'Always', text: ''}, {id: 'not normal', name: 'When it changed', text: 'Only while it is not what it normally is.'},
    {id: 'condition', name: 'On a condition', text: 'Only while something about the card is true.'},
  ];

  setWhen(when: string) {
    if (when === this.when()) return;
    this.write('when', when === 'always' ? '' : when === 'condition' ? 'this.Rank > 0' : WHEN_NOT_NORMAL);
  }

  // ---- v0.61: the cards it is on

  readonly onAll = computed(() => !this.selected()?.cards);
  readonly ons = [
    {id: 'all', name: 'All cards', text: 'Also the ones you add later'}, {id: 'picked', name: 'These cards', text: 'Only the ones you pick from the deck'},
  ];
  readonly pickOn = (on: string) => {
    const show = this.selected();
    if (!show || (on === 'all') === this.onAll()) return;
    this.putOn(on === 'all' ? null : []);
  };
  putOn(cards: string[] | null) {
    const {cards: _, ...show} = this.selected()!;
    this.put(cards ? {...show, cards} : show);
    this.done();
  }

  private readonly names = computed(() => differentNames(this.cards().map(({name}) => name)));

  /** The deck's cards to pick from, each with the values that are on it. */
  readonly pickable = computed<PickableCard[]>(() => {
    const cards = new Map<string, PickableCard>(), facts = this.facts();
    this.cards().forEach((card, index) => {
      const key = cardKey(card.name);
      if (cards.has(key)) return;
      // (what was picked a moment ago is drawn when the engine has answered; what was left out is gone at once)
      const shows = facts?.cards[index]?.filter(({id}) => !facts.hidden[index]?.includes(id) && this.list().some(show => show.id === id && isOnCard(show, card.name)));
      cards.set(key, {name: card.name, words: [card.words, ...this.sources().map(source => wordsOf(source, index))].join(' '), card: {...card, isFaceUp: true, shows}});
    });
    return [...cards.values()];
  });
  readonly nonePicked = computed(() => !this.names().some(name => isOnCard(this.selected()!, name)));
  /** Names in the game's file that no card of the deck has. */
  readonly missing = computed(() => {
    const names = new Set(this.names().map(cardKey));
    return (this.selected()?.cards ?? []).filter(name => !names.has(cardKey(name)));
  });

  /** Takes the names no card has off the list. */
  forgetMissing() {
    const gone = new Set(this.missing());
    this.putOn(this.selected()!.cards!.filter(name => !gone.has(name)));
  }

  setColor(index: number, color: string, done: boolean) {
    const colors = [...this.settings()!.colors] as Palette;
    colors[index] = color;
    this.set({colors}, done);
  }

  setWord(index: number, word: string) {
    this.set({words: this.settings()!.words.map((w, i) => i === index ? word.trim() || LEVEL_WORDS[i] : w)});
  }

  readonly settingsOf = settingsOf;
  readonly pickColorMode = (colorMode: ColorMode) => this.set({colorMode});
  readonly pickMeaning = (higher: Higher) => this.set({higher});
  readonly pickWhen = (when: string) => this.setWhen(when);

  readonly pickSeat = (numberAt: Seat) => this.set({numberAt});

  slide(key: 'size' | 'numberSize' | 'strength' | 'duration' | 'force', value: string, done: boolean) {
    // The icon and its number each keep their size while the other one changes
    const kept = key === 'size' && this.hasNumber() ? {numberSize: this.settings()!.numberSize} : {};
    this.set({...kept, [key]: Number(value)}, done);
  }

  rounded(value: number): number {
    return Math.round(value * 100) / 100;
  }

  isPalette(colors: Palette): boolean {
    return JSON.stringify(colors) === JSON.stringify(this.settings()?.colors);
  }

  /** What is seen when it goes down or up, by name. */
  effects(part: 'down' | 'up'): { id: string, name: string }[] {
    return this.settings()![part].map(id => ({id, name: EFFECTS[id].name}));
  }

  travelName(): string {
    return TRAVELS[this.settings()!.travel].name;
  }

  removeEffect(part: 'down' | 'up', id: string) {
    this.set({[part]: this.settings()![part].filter(e => e !== id)});
  }

  // ---- trying it

  readonly tries = [
    {name: '−3', by: -3}, {name: '−1', by: -1}, {name: '+1', by: 1}, {name: '+3', by: 3},
  ];

  try(to: (value: ShownValue) => number) {
    const show = this.selected();
    if (!show) return;
    const value = this.tried()[show.id] ?? this.startOf(show);
    if (value.number === null) return;
    const least = value.empty ?? (value.number >= 0 ? 0 : -Infinity);
    this.tried.update(tried => ({...tried, [show.id]: {...value, number: Math.max(least, Math.round(to(value)))}}));
  }

  readonly isTried = computed(() => Object.keys(this.tried()).length > 0);

  reset() {
    this.tried.set({});
  }

  // ---- dragging it to its place

  private held: { id: number, dx: number, dy: number, moved: boolean } | null = null;

  hold(event: PointerEvent, handle: { id: number, spot: Spot }, stage: HTMLElement) {
    if (event.button) return;
    this.select(handle.id);
    const [x, y] = onCard(event, stage);
    this.held = {id: handle.id, dx: handle.spot.x - x, dy: handle.spot.y - y, moved: false};
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    event.preventDefault();
    (event.currentTarget as HTMLElement).focus({preventScroll: true});
  }

  drag(event: PointerEvent, stage: HTMLElement) {
    if (!this.held) return;
    const [x, y] = onCard(event, stage);
    if (!this.held.moved && Math.hypot(event.movementX, event.movementY) === 0) return;
    this.held.moved = true;
    this.moveTo(x + this.held.dx, y + this.held.dy, SNAP);
  }

  drop() {
    if (this.held?.moved) this.done();
    this.held = null;
  }

  nudge(event: KeyboardEvent, handle: { id: number, spot: Spot }) {
    const step = {ArrowLeft: [-2, 0], ArrowRight: [2, 0], ArrowUp: [0, -2], ArrowDown: [0, 2]}[event.key];
    if (!step) return;
    event.preventDefault();
    this.select(handle.id);
    this.moveTo(handle.spot.x + step[0], handle.spot.y + step[1], 0);
    this.done();
  }

  /** Puts the value's middle there: written as the nearest of the nine places and how far from it. */
  private moveTo(x: number, y: number, snap: number) {
    const index = this.there().indexOf(this.selected()!), ready = this.ready()[index];
    if (!ready) return;
    x = Math.min(WIDTH, Math.max(0, x));
    y = Math.min(HEIGHT, Math.max(0, y));
    let best = {at: ready.settings.at, dx: 0, dy: 0, away: Infinity};
    for (const at of PLACES) {
      const spot = this.spot({...ready, settings: {...ready.settings, at, x: 0, y: 0}}, this.values()[index]);
      const [dx, dy] = [x - spot.x, y - spot.y], away = Math.hypot(dx, dy);
      if (away < best.away) best = {at, dx, dy, away};
    }
    const round = (v: number, length: number) => best.away <= snap ? 0 : Math.round(v / length * 1000) / 10;
    this.set({at: best.at, x: round(best.dx, WIDTH), y: round(best.dy, HEIGHT)}, false);
  }
}

/** What finds a card by one of its values: "Health 3", "Beast", or a yes/no while it is yes. */
function wordsOf({kind, name, values}: ShowSource, card: number): string {
  const value = values[card];
  return !value || value === 'No' ? '' : kind === 'choice' ? value : kind === 'yes' ? name : `${name} ${value}`;
}

/** Where on the card (100 wide) the pointer is. */
function onCard(event: PointerEvent, stage: HTMLElement): [number, number] {
  const r = stage.getBoundingClientRect();
  return [(event.clientX - r.left) / r.width * WIDTH, (event.clientY - r.top) / r.height * HEIGHT];
}

/** How much of the smaller of two values the other one covers. */
function covered(a: Spot, b: Spot): number {
  const over = (x1: number, w1: number, x2: number, w2: number) => Math.max(0, Math.min(x1 + w1 / 2, x2 + w2 / 2) - Math.max(x1 - w1 / 2, x2 - w2 / 2));
  return over(a.x, a.w, b.x, b.w) * over(a.y, a.h, b.y, b.h) / Math.max(1, Math.min(a.w * a.h, b.w * b.h));
}
