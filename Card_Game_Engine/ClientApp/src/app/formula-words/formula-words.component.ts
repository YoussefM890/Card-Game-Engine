import {Component, computed, inject, signal} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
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

  readonly groups = GROUPS;
  readonly search = signal(this.opened.word ?? '');
  readonly group = signal<WordGroup | null>(this.opened.group ?? null);
  /** The word it was opened on, marked in the list. */
  readonly marked = (this.opened.word ?? '').toLowerCase();

  readonly shown = computed(() => {
    const text = this.search().trim().toLowerCase();
    const group = this.group();
    const rows = this.words().filter(w => !group || w.group === group);
    if (!text) return rows;
    // The word itself first, then words that start so, then any that say it
    const rank = (w: FormulaWord) => {
      const word = w.word.toLowerCase();
      if (word === text) return 0;
      if (word.startsWith(text)) return 1;
      if (word.includes(text)) return 2;
      return [w.note, w.what, w.where, w.example].some(t => t.toLowerCase().includes(text)) ? 3 : 9;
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

  typed(event: Event) {
    this.search.set((event.target as HTMLInputElement).value);
  }
}
