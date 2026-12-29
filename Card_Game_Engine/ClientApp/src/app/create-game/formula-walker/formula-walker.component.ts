import {Component, ElementRef, EventEmitter, Output, computed, effect, inject, signal, viewChild} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {Completion, FormulaCompleteService} from '../../shared/services/formula-complete.service';
import {FormulaFocusService} from '../../shared/services/formula-focus.service';
import {stepsAt} from '../../shared/functions/formula-chain';

/** What a thing a word leads to is called on the Map (the same names as the Game map page). */
export function leadTitle(lead: string): string {
  if (lead.startsWith('list:')) return 'a list of ' + plural(lead.slice(5));
  if (lead.startsWith('row:')) return `a ${lead.slice(4)} row`;
  return ({player: 'a player', team: 'a side', cell: 'a cell', card: 'a card', game: "the game's variables", tables: 'the tables', variable: 'a variable: say whose with .of'} as Record<string, string>)[lead] ?? lead;
}

function plural(lead: string): string {
  if (lead.startsWith('row:')) return `${lead.slice(4)} rows`;
  return ({player: 'players', team: 'sides', cell: 'cells', card: 'cards'} as Record<string, string>)[lead] ?? lead;
}

/**
 * v0.53 (n-formula-graph, PO 2026-12-19): the Map beside the rules. It walks a formula one step at a time from the
 * field written in: what that field starts with (row, me, game...), then where each word leads, as typing would
 * offer it (it asks the same list as you type), until a value. "Put in the box" writes it at the field's caret.
 * Whether it helps is judged in the engine (PO).
 */
@Component({
  selector: 'app-formula-walker',
  imports: [MatIcon],
  templateUrl: './formula-walker.component.html',
  styleUrl: './formula-walker.component.scss',
})
export class FormulaWalkerComponent {
  private complete = inject(FormulaCompleteService);
  protected followed = inject(FormulaFocusService);
  /** A formula went into the field (a phone's sheet closes). */
  @Output() put = new EventEmitter<string>();

  /** The formula so far, step by step ("me", "Hand", "top"). */
  readonly steps = signal<string[]>([]);
  /** It ended on a value: nothing more to walk. */
  readonly ended = signal(false);
  readonly items = signal<Completion[] | null>(null);
  /** A word written with brackets was picked: what goes inside them is asked first. */
  readonly calling = signal<Completion | null>(null);
  readonly formula = computed(() => this.steps().join('.'));
  readonly ways = computed(() => (this.items() ?? []).filter(i => !!i.leads));
  readonly values = computed(() => (this.items() ?? []).filter(i => !i.leads));
  private asked = 0;
  private timer = 0;
  private readonly inside = viewChild<ElementRef<HTMLInputElement>>('inside');
  protected readonly leadTitle = leadTitle;

  constructor() {
    // The field followed changed, or its caret or text did: start again from the chain at its caret
    effect(() => {
      this.followed.version();
      const field = this.followed.field();
      clearTimeout(this.timer);
      this.timer = window.setTimeout(() => {
        const input = field?.input;
        this.steps.set(input ? stepsAt(input.value, input.selectionStart ?? input.value.length) : []);
        this.ended.set(false);
        this.calling.set(null);
        void this.ask();
      }, 250);
    });
  }

  /** What the field holds, short, to say which field the Map is for. */
  fieldText(): string {
    const input = this.followed.field()?.input;
    if (!input) return '';
    const text = input.value.trim() || input.placeholder || 'an empty box';
    return text.length > 40 ? text.slice(0, 39) + '…' : text;
  }

  /** Back to a step on the bar (-1: the start). */
  back(index: number) {
    this.steps.update(steps => steps.slice(0, index + 1));
    this.ended.set(false);
    this.calling.set(null);
    void this.ask();
  }

  pick(item: Completion) {
    if (item.call) {
      this.calling.set(item);
      setTimeout(() => this.inside()?.nativeElement.focus(), 0);
      return;
    }
    this.go(item.text, !item.leads);
  }

  /** The brackets of the word picked are filled in: it is a step like any other. */
  fill(inside: string) {
    const item = this.calling();
    if (!item) return;
    this.calling.set(null);
    this.go(`${item.text}(${inside.trim()})`, !item.leads);
  }

  putIn() {
    const formula = this.formula();
    if (!formula || !this.followed.put(formula, !matchMedia('(max-width: 600px)').matches)) return;
    this.put.emit(formula);
  }

  private go(step: string, ends: boolean) {
    this.steps.update(steps => [...steps, step]);
    this.ended.set(ends);
    if (ends) this.items.set([]);
    else void this.ask();
  }

  /** What the list as you type would offer after the steps so far (at the start: what the field's names start with). */
  private async ask() {
    const field = this.followed.field();
    const asked = ++this.asked;
    if (!field) {
      this.items.set(null);
      return;
    }
    const steps = this.steps();
    const text = steps.length ? steps.join('.') + '.' : '';
    const found = await this.complete.at(text, text.length, field.table, field.locals, !steps.length, field.words, null, field.chance);
    if (asked !== this.asked) return;
    this.items.set(found?.items ?? []);
  }
}
