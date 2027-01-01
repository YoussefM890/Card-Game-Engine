import {NameFormDirective} from "../../shared/directives/name-form.directive";
import {Component, DoCheck, inject, OnDestroy} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {MAT_DIALOG_DATA, MatDialogRef} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {MatOptgroup, MatOption, MatSelect} from '@angular/material/select';
import {DialogHeaderComponent} from '../../_reusable-components/dialog-header/dialog-header.component';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {VariableDefinition} from '../namespace/classes/variable';
import {functionTypeOptions, GameFunction, isFunctionName} from '../namespace/classes/game-function';
import {GameCheckService} from '../../shared/services/game-check.service';
import {UsedInComponent} from '../../shared/components/used-in/used-in.component';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {NameChange} from '../../shared/services/game-variants.service';
import {copyName} from '../namespace/classes/name-changes';
import {DraftPage, indexOfThing, unchangedSince} from '../namespace/classes/draft-page';
import {blankFunction, NAME_CREATORS} from '../namespace/classes/name-creators';
import {MadeForYouComponent} from '../../shared/components/made-for-you/made-for-you.component';
import {WholeTextDirective} from '../../shared/directives/whole-text.directive';

export interface EditFunctionsData {
  functions: GameFunction[];
  variables: VariableDefinition[];
  /** The rest of the game the formulas read (tables, card columns, players, teams), for working out answers. */
  game?: any;
}

/** What the engine found in one function (POST api/check/function-answers). */
interface FunctionFound {
  answer: string | null;
  problem?: string | null;
  /** By input: what is wrong with its name (as the checker says it). */
  inputs?: (string | null)[];
  parts?: { answer: string | null, problem?: string | null, nameProblem?: string | null }[];
}

/** What a formula field says at its end. */
export interface Gives {
  state: 'known' | 'wrong' | 'unknown' | 'waiting' | 'empty';
  text: string;
  tip: string;
}

/** The engine's words for a type, as the type pickers say it: "yes/no" → "Yes / No", "a list of cards" → "List of cards". */
function typeWords(words: string): string {
  const plain = words === 'yes/no' ? 'Yes / No' : words.replace(/^an? /, '');
  return plain.charAt(0).toUpperCase() + plain.slice(1);
}

export interface EditFunctionsResult {
  functions: GameFunction[];
  /** v0.48: functions that got another name: every formula that calls them follows. */
  renamed?: NameChange[];
}

/** Ready-made examples a maker can start from (each is plain formula text they can change). */
const EXAMPLES: GameFunction[] = [
  {
    name: 'isSet', description: '3 or 4 cards of one rank, every suit once',
    inputs: [{name: 'cards', type: 'list of card'}],
    formula: 'cards.count >= 3 and cards.count <= 4 and cards.all(c => c.rank = cards.first.rank) and cards.distinct(c => c.suit).count = cards.count',
  },
  {
    name: 'points', description: 'What some cards are worth',
    inputs: [{name: 'cards', type: 'list of card'}],
    formula: 'cards.sum(c => c.rank)',
  },
];

/**
 * The game's own functions (v0.47): a name, inputs with a type and one formula. What a function answers, and what
 * each part worked out first gives, is shown at the end of its formula field, never picked: the engine works it out
 * as it is typed. Formulas anywhere in the game call them by
 * name, like max() or cards(). A function changes nothing in the game.
 */
@Component({
  selector: 'app-edit-functions',
  imports: [WholeTextDirective, FormsModule, MatIcon, MatTooltip, MatSelect, MatOption, MatOptgroup, DialogHeaderComponent, FormulaInkDirective, UsedInComponent,
    MadeForYouComponent, NameFormDirective],
  templateUrl: './edit-functions.component.html',
  styleUrl: './edit-functions.component.scss',
})
export class EditFunctionsComponent implements DoCheck, OnDestroy, DraftPage {
  data = inject<EditFunctionsData>(MAT_DIALOG_DATA);
  private dialogRef = inject<MatDialogRef<EditFunctionsComponent, EditFunctionsResult>>(MatDialogRef);
  private checker = inject(GameCheckService);
  private uses = inject(NameUsesService);

  readonly types = functionTypeOptions(this.data.variables ?? []);
  /** What the page edits (the bar under the page watches it for changes that are not applied). */
  readonly settings: { functions: GameFunction[] } = {functions: JSON.parse(JSON.stringify(this.data.functions ?? []))};
  readonly examples = EXAMPLES;
  /** The name each function had when the page opened (its uses are listed under it until Apply). */
  private readonly cameAs = new Map<GameFunction, string>(this.settings.functions.map(f => [f, (f.name ?? '').trim()]));

  nameAtOpen(fn: GameFunction): string | undefined {
    return this.cameAs.get(fn);
  }

  get functions() {
    return this.settings.functions;
  }

  // ---- what each formula gives, worked out by the engine ----

  /** By function: what the engine found last (none yet: being asked). */
  private found = new Map<GameFunction, FunctionFound | undefined>();
  private sent = '';
  private timer?: ReturnType<typeof setTimeout>;
  private asking = 0;

  ngDoCheck() {
    const now = JSON.stringify(this.functions.map(f => [f.name, f.inputs, f.with, f.formula]));
    if (now === this.sent) return;
    this.sent = now;
    // What was found last stays shown until the new answer comes (no flicker while typing)
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.workOut(), 350);
  }

  ngOnDestroy() {
    clearTimeout(this.timer);
  }

  private async workOut() {
    const ask = ++this.asking;
    const functions = [...this.functions];
    const game = this.data.game ?? {};
    const found = await this.checker.functionAnswers({
      variables: this.data.variables ?? [], tables: game.tables, cardColumns: game.cardColumns,
      players: game.players, teams: game.teams, functions,
    });
    if (ask !== this.asking) return; // typed again meanwhile: a newer answer is on its way
    if (!found.length && functions.length) return; // the server could not be asked: keep what was found last
    functions.forEach((fn, i) => this.found.set(fn, found[i] ?? {answer: null}));
  }

  /** What is wrong with an input's name (index), or with a part's name worked out first (part = true). */
  nameProblemOf(fn: GameFunction, index: number, part = false): string | null {
    const found = this.found.get(fn);
    return (part ? found?.parts?.[index]?.nameProblem : found?.inputs?.[index]) ?? null;
  }

  /**
   * What a formula gives, for the end of its field: the answer's (part = undefined) or a part's worked out first.
   * state: known (a type), wrong (a problem: fix it), unknown (told only when played), waiting, empty (no formula).
   */
  gives(fn: GameFunction, part?: number): Gives {
    const text = part === undefined ? fn.formula : fn.with?.[part]?.formula;
    if (!(text ?? '').trim()) return {state: 'empty', text: '', tip: ''};
    const all = this.found.get(fn);
    if (!all) return {state: 'waiting', text: '…', tip: 'Working out what it gives'};
    const piece = part === undefined ? all : all.parts?.[part];
    if (piece?.problem) return {state: 'wrong', text: 'fix', tip: piece.problem};
    if (!piece?.answer) return {
      state: 'unknown', text: '→ ?',
      tip: 'Known only when the game runs: formulas that use it are not checked on its type',
    };
    return {state: 'known', text: '→ ' + typeWords(piece.answer), tip: 'What it gives, worked out from the formula'};
  }

  add(example?: GameFunction) {
    // (an empty one is the same blank a function made where its name is typed starts from, v0.49)
    const fn: GameFunction = example ? JSON.parse(JSON.stringify(example)) : blankFunction('');
    fn.id = this.nextId();
    if (example && this.functions.some(f => f.name.trim().toLowerCase() === fn.name.toLowerCase())) fn.name += '2';
    this.functions.push(fn);
  }

  remove(fn: GameFunction) {
    const name = this.cameAs.get(fn);
    if (name && !this.uses.confirmRemove({kind: 'function', name}, `${name}()`)) return;
    this.functions.splice(this.functions.indexOf(fn), 1);
  }

  /** v0.48: a copy right after it, named fits_2, used nowhere yet. */
  duplicate(fn: GameFunction) {
    const copy: GameFunction = JSON.parse(JSON.stringify(fn));
    copy.id = this.nextId();
    copy.name = copyName(fn.name, [...this.functions.map(f => f.name), ...this.uses.namesInUse(this.layNames)], '_');
    // A copy is the person's own: never made for you
    delete copy.madeForYou;
    this.functions.splice(this.functions.indexOf(fn) + 1, 0, copy);
  }

  move(fn: GameFunction, by: number) {
    const i = this.functions.indexOf(fn);
    const j = i + by;
    if (j < 0 || j >= this.functions.length) return;
    [this.functions[i], this.functions[j]] = [this.functions[j], this.functions[i]];
  }

  addInput(fn: GameFunction) {
    fn.inputs.push({name: '', type: 'number'});
  }

  addWith(fn: GameFunction) {
    (fn.with ??= []).push({name: '', formula: ''});
  }

  removeFrom<T>(list: T[], item: T) {
    list.splice(list.indexOf(item), 1);
  }

  /** What is wrong with a function's name, said at once (the checker says the rest). */
  nameProblem(fn: GameFunction): string | null {
    const name = (fn.name ?? '').trim();
    if (!name) return 'Give it a name formulas can call it by.';
    if (!isFunctionName(name)) return 'One word: letters, digits and _, starting with a letter (isSet, points_left).';
    return this.nameTaken(fn);
  }

  /** v0.49, one name, one thing: what already has this function's name (another function, a variable, a table...). */
  nameTaken(fn: GameFunction): string | null {
    return this.uses.nameTakenBy(fn.name, `/functions/${this.functions.indexOf(fn)}`, this.layNames);
  }

  /** Lays the page's functions over the game, as they stand (every one, in the page's order), for the name rule. */
  private readonly layNames = (game: any) => game.functions = this.functions.map(f => ({name: f.name}));

  /** How the function is called, as formulas write it: isSet(cards). */
  signature(fn: GameFunction): string {
    return `${(fn.name ?? '').trim() || '…'}(${fn.inputs.map(i => (i.name ?? '').trim() || '…').join(', ')})`;
  }

  private nextId(): number {
    return Math.max(0, ...this.functions.map(f => f.id ?? 0)) + 1;
  }

  /**
   * v0.49: the names a formula of this function may read besides the game's: its inputs, and the parts worked out
   * before it (`upTo`: the part's index; none: the answer, which reads every part). Never offered as missing.
   */
  localsOf(fn: GameFunction, upTo?: number): string[] {
    const parts = (fn.with ?? []).slice(0, upTo ?? (fn.with ?? []).length);
    return [...fn.inputs.map(i => (i.name ?? '').trim()), ...parts.map(w => (w.name ?? '').trim())].filter(n => n);
  }

  private localsKept = new Map<string, string[]>();

  /** The same list while the names are the same (a new list each check would make every field ask again). */
  locals(fn: GameFunction, upTo?: number): string[] {
    const now = this.localsOf(fn, upTo);
    const key = now.join('\u0001');
    const kept = this.localsKept.get(key);
    if (kept) return kept;
    this.localsKept.set(key, now);
    return now;
  }

  // ---- v0.49: the page's draft for things made where their name is typed

  draftGame(game: any) {
    game.functions = this.result().functions;
    if (!game.functions.length) delete game.functions;
  }

  addDraft(kind: string, item: any): string | null {
    if (kind !== 'function') return null;
    const fn: GameFunction = JSON.parse(JSON.stringify(item));
    fn.inputs ??= [];
    this.functions.push(fn);
    return 'function:' + (this.functions.length - 1);
  }

  removeDraft(kind: string, item: any): boolean {
    if (kind !== 'function') return false;
    const index = indexOfThing(this.functions, item);
    if (index < 0 || !unchangedSince(this.functions[index], item, NAME_CREATORS['function'].essence!)) return false;
    this.functions.splice(index, 1);
    return true;
  }

  // ---- apply ----

  /** v0.49: a function has a name another thing of the game has (the builder greys Apply). */
  nameClash(): boolean {
    return this.functions.some(f => (f.name ?? '').trim() && !!this.nameTaken(f));
  }

  save() {
    // v0.49: a name another thing of the game has is refused (the function's field says which)
    if (this.functions.some(f => (f.name ?? '').trim() && this.nameTaken(f))) return;
    this.dialogRef.close(this.result());
  }

  /** What Apply gives: the functions as the game keeps them, and the ones that got another name. */
  private result(): EditFunctionsResult {
    const functions = this.functions.map(f => {
      const fn: GameFunction = {
        ...(f.id != null ? {id: f.id} : {}),
        name: (f.name ?? '').trim(),
        ...(f.description?.trim() ? {description: f.description.trim()} : {}),
        inputs: f.inputs.map(i => ({name: (i.name ?? '').trim(), type: i.type})).filter(i => i.name),
        ...(f.with?.some(w => w.name?.trim()) ? {with: f.with.filter(w => w.name?.trim()).map(w => ({name: w.name.trim(), formula: (w.formula ?? '').trim()}))} : {}),
        formula: (f.formula ?? '').trim(),
        ...(f.madeForYou ? {madeForYou: true} : {}),
      };
      return fn;
    }).filter(f => f.name || f.formula);
    const renamed: NameChange[] = [];
    this.functions.forEach(f => {
      const from = this.cameAs.get(f);
      const to = (f.name ?? '').trim();
      if (from && to && from !== to) renamed.push({kind: 'function', from, to});
    });
    return {functions, renamed};
  }
}
