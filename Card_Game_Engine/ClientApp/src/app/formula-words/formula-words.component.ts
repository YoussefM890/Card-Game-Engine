import {Component, computed, inject, signal} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {Router} from "@angular/router";
import {MAT_DIALOG_DATA, MatDialogClose} from "@angular/material/dialog";
import {MatToolbar} from "@angular/material/toolbar";
import {MatIconButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {FormulaWord, FormulaWordsOpen, FormulaWordsService, WordGroup} from "../shared/services/formula-words.service";

/** The filter buttons, in the page's order, and what each group is called in the Kind column. */
const GROUPS: { group: WordGroup, label: string, kind: string }[] = [
  {group: 'start', label: 'Start a formula', kind: 'start a formula'},
  {group: 'game', label: 'The game', kind: 'after game'},
  {group: 'rule', label: 'What started the rule', kind: 'what started the rule'},
  {group: 'cell', label: 'A cell', kind: 'after a cell'},
  {group: 'card', label: 'A card', kind: 'after a card'},
  {group: 'player', label: 'A player', kind: 'after a player'},
  {group: 'side', label: 'A side', kind: 'after a side'},
  {group: 'row', label: 'A table row', kind: 'after a table row'},
  {group: 'list', label: 'A list', kind: 'after a list'},
  {group: 'timer', label: 'A timer', kind: 'after a timer'},
  {group: 'function', label: 'Functions', kind: 'function'},
  {group: 'sign', label: 'Signs', kind: 'sign'},
];



/**
 * v0.51 (layer 2): the Formula words page, one list of every word formulas know, with search and a filter per
 * group (layout B, the PO's pick). Made from the engine's one list, so it says what the list as you type and the
 * hover notes say. A table on a laptop, one card per word on a phone.
 */
@Component({
  selector: 'app-formula-words',
  imports: [MatToolbar, MatIconButton, MatIcon, MatDialogClose],
  templateUrl: './formula-words.component.html',
  styleUrls: ['./formula-words.component.scss'],
})
export class FormulaWordsComponent {
  private opened = inject<FormulaWordsOpen | null>(MAT_DIALOG_DATA, {optional: true}) ?? {};
  private words = toSignal(inject(FormulaWordsService).words$, {initialValue: [] as FormulaWord[]});
  private router = inject(Router);
  /** v0.53: opened in the builder: the game's own names are drawn on its Game map page. */
  readonly inBuilder = this.router.url.startsWith('/create');

  openMap() {
    void this.router.navigate(['/create'], {queryParams: {page: 'map'}});
  }

  readonly groups = GROUPS;
  readonly search = signal(this.opened.word ?? '');
  readonly group = signal<WordGroup | null>(this.opened.group ?? null);
  /** v0.53: the second row of filters, by where a word can be written (null: any place). */
  readonly place = signal<string | null>(null);
  /** The places some word is written in, in the page's order. */
  readonly places = computed(() => this.placeOrder()
    .filter(label => this.words().some(w => (w.places ?? []).includes(label)))
    .map(label => ({id: label, label})));
  private placeOrder = toSignal(inject(FormulaWordsService).places$, {initialValue: [] as string[]});
  /** The word it was opened on, marked in the list. */
  readonly marked = (this.opened.word ?? '').toLowerCase();

  readonly shown = computed(() => {
    const text = this.search().trim().toLowerCase();
    const group = this.group();
    const place = this.place();
    const rows = this.words().filter(w => (!group || w.group === group) && (!place || (w.places ?? []).includes(place)));
    if (!text) return rows;
    // The word itself first, then words that start so, then any that say it
    const rank = (w: FormulaWord) => {
      const word = w.word.toLowerCase();
      if (word === text) return 0;
      if (word.startsWith(text)) return 1;
      if (word.includes(text)) return 2;
      // v0.53: the place names too ("anywhere", "in a rule"), as the Where column says them
      return [w.note, w.what, w.where, w.example, ...(w.places ?? [])].some(t => t.toLowerCase().includes(text)) ? 3 : 9;
    };
    return rows.map(w => ({w, r: rank(w)})).filter(x => x.r < 9).sort((a, b) => a.r - b.r).map(x => x.w);
  });

  kind(w: FormulaWord) {
    return GROUPS.find(g => g.group === w.group)?.kind ?? '';
  }

  /** How the word is written: with brackets when it is called (at(...), max(...)). */
  written(w: FormulaWord) {
    return w.call ? `${w.word}(...)` : w.word;
  }

  isMarked(w: FormulaWord) {
    return !!this.marked && w.word.toLowerCase() === this.marked && (!this.opened.of || w.group === this.opened.of);
  }

  pick(group: WordGroup | null) {
    this.group.set(this.group() === group ? null : group);
  }

  pickPlace(id: string | null) {
    this.place.set(this.place() === id ? null : id);
  }

  typed(event: Event) {
    this.search.set((event.target as HTMLInputElement).value);
  }
}
