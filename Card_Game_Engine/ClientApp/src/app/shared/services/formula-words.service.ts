import {inject, Injectable} from '@angular/core';
import {HttpClient} from "@angular/common/http";
import {Observable, shareReplay} from "rxjs";
import {MatDialog} from "@angular/material/dialog";
import {ConfigService} from "./config.service";
import {LANGUAGE_WORDS, LIST_WORDS} from "../functions/names-rule";
import {SUBJECT_WORDS} from "../functions/formula-parts";

/** Where a word of the formula language is written (the engine's WordGroup). */
export type WordGroup = 'start' | 'game' | 'rule' | 'cell' | 'card' | 'player' | 'side' | 'row' | 'list' | 'timer' | 'function' | 'sign';

/** One word of the formula language, as the engine lists it (GET api/names/words, v0.51). */
export interface FormulaWord {
  word: string;
  group: WordGroup;
  /** The short line (the list as you type). */
  note: string;
  /** The sentence (the page and the hover). */
  what: string;
  where: string;
  /** v0.53: the places the page filters by (Anywhere, In a rule...), from the engine (FormulaPlaces). */
  places?: string[];
  example: string;
  /** Written with brackets: at(0), max(a, b). */
  call: boolean;
  /** A small picture the page draws (top, moved). */
  picture?: string | null;
}

/** What the Formula words page opens on: one word (its row marked), or one group. */
export interface FormulaWordsOpen {
  word?: string;
  /** Which of the words so named is meant (count after a list, not the function count()): only it is marked. */
  of?: WordGroup;
  /** Shows only this group. */
  group?: WordGroup;
}

/**
 * v0.51: the formula language's words, loaded once from the engine (its one list, FormulaWords), and the page that
 * shows them. Anything that names a word (a hover note, the list as you type, Go to) opens the page here.
 */
@Injectable({providedIn: 'root'})
export class FormulaWordsService {
  private http = inject(HttpClient);
  private config = inject(ConfigService);
  private dialog = inject(MatDialog);

  readonly words$: Observable<FormulaWord[]> =
    this.http.get<FormulaWord[]>(`${this.config.baseUrl}/api/names/words`).pipe(shareReplay(1));

  /** v0.53: the places the page filters by, in the engine's order (Anywhere, After a dot, In a rule...). */
  readonly places$: Observable<string[]> =
    this.http.get<string[]>(`${this.config.baseUrl}/api/names/places`).pipe(shareReplay(1));

  /** The words once loaded (empty before), for the formula fields' pills and list foot. */
  latest: FormulaWord[] = [];

  constructor() {
    this.words$.subscribe({next: words => this.learn(words), error: () => {}});
  }

  /**
   * The language word this is in a formula (top in cell(17).top, moved, max), or undefined when that is
   * none (a name of the game's own). `afterDot`: it follows a dot, so it is one of the words read after one.
   */
  about(word: string, afterDot: boolean): FormulaWord | undefined {
    const key = word.trim().toLowerCase();
    if (!key) return undefined;
    const dotted: WordGroup[] = ['game', 'cell', 'card', 'player', 'side', 'row', 'list', 'timer'];
    return this.latest.find(w => w.word.toLowerCase() === key && dotted.includes(w.group) === afterDot);
  }

  /**
   * The builder's own word sets (the names a name can't be, the hover notes of game, me, moved...) are made from
   * the engine's list once it answers, so a word the engine adds is known here too. What they hold before is only
   * for the moment before the answer (or an engine out of reach: the engine checks names again either way).
   */
  private learn(words: FormulaWord[]) {
    this.latest = words;
    this.byGroup.clear();
    for (const w of words) {
      if (!this.byGroup.has(w.group)) this.byGroup.set(w.group, new Set());
      this.byGroup.get(w.group)!.add(w.word.toLowerCase());
    }
    const plain = (w: FormulaWord) => /^\p{L}+$/u.test(w.word);
    LANGUAGE_WORDS.clear();
    words.filter(w => (w.group === 'start' || w.group === 'rule' || w.group === 'sign') && plain(w))
      .forEach(w => LANGUAGE_WORDS.add(w.word.toLowerCase()));
    LANGUAGE_WORDS.add('top'); // (the engine's LanguageWords: cell(1).top would not read a name top)
    LIST_WORDS.clear();
    words.filter(w => w.group === 'list').forEach(w => LIST_WORDS.add(w.word.toLowerCase()));
    for (const key of Object.keys(SUBJECT_WORDS)) delete SUBJECT_WORDS[key];
    words.filter(w => w.group === 'start' || w.group === 'rule').forEach(w => SUBJECT_WORDS[w.word.toLowerCase()] = w.note);
  }

  /** v0.53: the words of each group (lower case), for the colours: is this word one the engine knows here? */
  private byGroup = new Map<WordGroup, Set<string>>();

  /** v0.53: whether the engine has a word of one of these groups (any when none is given) of this name. */
  has(word: string, groups?: WordGroup[]): boolean {
    const key = word.toLowerCase();
    return (groups ?? [...this.byGroup.keys()]).some(g => this.byGroup.get(g)?.has(key));
  }

  /** v0.53: the word of that name in one of the groups (the Formula words row it opens). */
  find(word: string, groups: WordGroup[]): FormulaWord | undefined {
    const key = word.toLowerCase();
    return this.latest.find(w => w.word.toLowerCase() === key && groups.includes(w.group));
  }

  /**
   * Opens the Formula words page, full screen as the Guide. v0.53: `back` is the formula field it was opened from
   * (and its caret): Back (the browser's, a phone's gesture, or the page's own close) brings the person to that rule
   * with the field and the caret where they were, as Back after Go to does. The page takes one step of the
   * history for it, so Back closes the page instead of leaving the builder.
   */
  async open(at: FormulaWordsOpen = {}, back?: { input: HTMLInputElement, caret: number }) {
    const {FormulaWordsComponent} = await import('../../formula-words/formula-words.component');
    const token = Date.now() + Math.random();
    // (the router's own entry data stays, so Back to the builder's address is still understood by it)
    history.pushState({...history.state, formulaWords: token}, '');
    const ref = this.dialog.open(FormulaWordsComponent, {
      data: at,
      maxWidth: '100vw',
      maxHeight: 'var(--vh100, 100vh)',
      height: 'var(--vh100, 100vh)',
      width: '100%',
      panelClass: 'full-screen-dialog',
      autoFocus: false,
      restoreFocus: false,
    });
    ref.afterClosed().subscribe(() => {
      // Closed with the page's own button: the step it took goes too (not when a link on it went elsewhere)
      if (history.state?.formulaWords === token) history.back();
      if (!back) return;
      const refocus = (tries = 0) => {
        if (!back.input.isConnected) return;
        // (the page's close may be asked again by the closing history step: wait until the field can take focus)
        back.input.focus({preventScroll: false});
        const caret = Math.min(back.caret, back.input.value.length);
        back.input.setSelectionRange(caret, caret);
        if (document.activeElement !== back.input && tries < 5) setTimeout(() => refocus(tries + 1), 80);
      };
      setTimeout(() => refocus(), 50);
    });
  }
}
