import {Component, computed, input} from '@angular/core';

/** The word that says whose a variable is, by its scope (0 game, 1 player, 2 side, 3 card). */
export function whoseWord(scope: unknown): string | null {
  switch (Number(scope)) {
    case 0: return 'game';
    case 1: return 'player';
    case 2: return 'side';
    case 3: return 'card';
    default: return null;
  }
}

/** A variable as a list names it, with whose it is in plain text (for lists that can't hold colours: <select>). */
export function variableWithWhose(name: string, scope: unknown): string {
  const whose = whoseWord(scope);
  return whose ? `${name} (${whose})` : name;
}

/**
 * v0.51 (layer 5, the PO's note 31): a variable's name in a pick list with whose it is after it, faint and in the
 * owner's formula colour ("Phase (game)", "Ability (card)", "Balance (player)", "Wins (side)"), so a list and a
 * formula look alike. One label for every list that picks a variable.
 */
@Component({
  selector: 'app-variable-name',
  template: `{{ name() }}@if (whose(); as word) {<span class="whose whose-{{ ink() }}"> ({{ word }})</span>}`,
})
export class VariableNameComponent {
  readonly name = input<string>('');
  /** The variable's scope; null or missing: nothing is said (not a variable). */
  readonly scope = input<unknown>(null);

  readonly whose = computed(() => this.scope() == null ? null : whoseWord(this.scope()));
  /** The formula colour: a side's variables are written like a player's (me.Wins). */
  readonly ink = computed(() => this.whose() === 'side' ? 'player' : this.whose());
}
