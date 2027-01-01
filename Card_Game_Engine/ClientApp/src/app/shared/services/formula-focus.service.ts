import {Injectable, signal} from '@angular/core';
import {putAt} from '../functions/formula-chain';

/** v0.53: the formula field last written in, with what it knows there (its row table, named rows, rule words). */
export interface FormulaFocus {
  input: HTMLInputElement;
  table: string | null;
  locals: string[] | null;
  words: string[] | null;
  /** What the box takes (cells: the side panel shows the Board while it holds only cell numbers). */
  takes?: string | null;
  /** v0.61: the box may ask chance (random(1, 6)). */
  chance?: boolean;
}

/**
 * v0.53 (n-formula-graph): which formula field the side panel follows. Every formula field tells it when it gets the
 * caret and when it is typed in; the Map beside the rules walks from what that field holds, and puts its formula
 * back at the field's caret.
 */
@Injectable({providedIn: 'root'})
export class FormulaFocusService {
  readonly focus = signal<FormulaFocus | null>(null);
  /** Grows with every caret entry and every letter typed in the field followed: the Map looks again. */
  readonly version = signal(0);

  enter(focus: FormulaFocus) {
    this.focus.set(focus);
    this.version.update(v => v + 1);
  }

  /** Typing or a caret move in the field followed, while it has the caret (a name's spelling fixed on leaving it is not). */
  typed(input: HTMLInputElement) {
    if (this.focus()?.input === input && document.activeElement === input) this.version.update(v => v + 1);
  }

  /** The field is gone (its part was closed or deleted): nothing is followed. */
  gone(input: HTMLInputElement) {
    if (this.focus()?.input === input) this.focus.set(null);
  }

  /** v0.63: something else is pointed at: a field that was left is followed no more, except by what is pressed in the panel (the Map). */
  letGo() {
    const input = this.focus()?.input, at = document.activeElement;
    if (input && at !== input && !at?.closest('app-rules-board')) this.focus.set(null);
  }

  /** The field followed, while it is still on the page. */
  field(): FormulaFocus | null {
    const focus = this.focus();
    return focus && focus.input.isConnected ? focus : null;
  }

  /**
   * Puts a formula at the caret of the field followed, in place of the chain written there, as a pick from the list
   * as you type does: the form hears it as typing (colours, checks and undo follow). False: no field.
   */
  put(formula: string, focusField = true): boolean {
    const focus = this.field();
    if (!focus) return false;
    const input = focus.input;
    const placed = putAt(input.value, input.selectionStart ?? input.value.length, formula);
    input.value = placed.text;
    if (focusField) input.focus({preventScroll: false});
    input.setSelectionRange(placed.caret, placed.caret);
    input.dispatchEvent(new Event('input', {bubbles: true}));
    return true;
  }
}
