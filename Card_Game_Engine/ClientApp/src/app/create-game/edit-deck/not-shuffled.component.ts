import {Component, inject, input} from '@angular/core';
import {AbstractControl, FormArray, FormBuilder, FormGroup} from '@angular/forms';
import {GameCheck} from '../../shared/services/game-check.service';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {createRuleFormGroup} from '../import-rules/game-json';
import {placeOfShuffle, shuffleRule} from './not-shuffled';

/**
 * v0.63: a quiet line on the Deck page while the checker says that nothing shuffles the deck, with a button that makes the rule.
 * Then it says where the rule is, with Undo, until the page is left.
 */
@Component({
  selector: 'app-not-shuffled',
  template: `
    @if (number(); as at) {
      <p data-place="deck.shuffle" role="status">
        <span>“{{ name }}” is rule {{ at }} now, on the Rules page.</span>
        <button (click)="show()" type="button">Show it</button>
        <button (click)="undo()" type="button">Undo</button>
      </p>
    } @else if (said()) {
      <p data-place="deck.shuffle">
        <span>Nothing shuffles this deck yet.</span>
        <button (click)="add()" type="button">Add a shuffle rule</button>
      </p>
    }
  `,
  styles: `
    p { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; margin: 0; }
    button {
      min-height: 30px; padding: 0 12px; border: 1px solid var(--border-strong); border-radius: 999px; background: transparent;
      color: var(--accent); font: inherit; font-size: 13px; font-weight: 600; white-space: nowrap; cursor: pointer;
    }
    button:hover, button:focus-visible { background: var(--surface-2); }
    @media (pointer: coarse) { button { min-height: 44px; } }
  `,
})
export class NotShuffledComponent {
  /** What the checker said last about the game (null: not asked yet). */
  readonly checks = input<GameCheck[] | null>(null);
  readonly game = input.required<FormGroup>();

  readonly name = shuffleRule(0).description;
  private fb = inject(FormBuilder);
  private uses = inject(NameUsesService);
  private made: AbstractControl | null = null;

  said(): boolean {
    return !!this.checks()?.some(check => check.fix === 'shuffle' && !check.safe);
  }

  /** The number of the rule made here; 0: none was, or it is gone. */
  number(): number {
    return this.made ? this.rules.controls.indexOf(this.made) + 1 : 0;
  }

  add() {
    this.made = createRuleFormGroup(this.fb, shuffleRule(Number(this.game().get('startingPosition')?.value ?? 0)));
    this.rules.insert(placeOfShuffle(this.rules.value), this.made);
  }

  show() {
    this.uses.goTo$.next({pointer: `/rules/${this.number() - 1}`, from: '/startingDeck'});
  }

  undo() {
    this.rules.removeAt(this.number() - 1);
    this.made = null;
  }

  private get rules(): FormArray {
    return this.game().get('rules') as FormArray;
  }
}
