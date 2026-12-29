import {Component, computed, input, output} from '@angular/core';
import {MatTooltip} from '@angular/material/tooltip';
import {NOTHING_BEHIND, USUAL_CARD} from '../../../_reusable-components/card/card-visuals';
import {isColor} from '../../../shared/table-look/table-look';

type Choice = 'default' | 'card' | 'none' | 'color';

/**
 * v0.57: what is behind a card: the usual card, nothing (the table shows through) or a color. For one card, for the game's
 * own back, and for the whole game (then there is nothing above it to follow, so no first choice).
 */
@Component({
  selector: 'app-behind-pick',
  imports: [MatTooltip],
  template: `
    <div [attr.aria-label]="label()" class="choices" role="radiogroup">
      @for (one of choices(); track one.id) {
        <button (click)="choose(one.id)" [attr.aria-checked]="chosen() === one.id" [class.active]="chosen() === one.id" [matTooltip]="one.help"
                role="radio" type="button">{{ one.name }}</button>
      }
    </div>
    @if (chosen() === 'color') {
      <label class="color">
        <input #color (input)="picked.emit(color.value)" [value]="value()" type="color">
        <span>The color</span>
      </label>
    }
  `,
  styleUrl: './behind-pick.component.scss',
})
export class BehindPickComponent {
  /** "none", "card", a color, or nothing (as the default says). */
  readonly value = input<string | null | undefined>(null);
  readonly label = input('Behind it');
  /** What the first choice is called ("As the game says"); left out: there is none, and nothing said means the usual card. */
  readonly follow = input<string | null>(null);
  /** The color a click on "Card in a color" starts with. */
  readonly start = input('#f3d9a4');
  readonly picked = output<string | null>();

  readonly chosen = computed<Choice>(() => {
    const value = this.value();
    return isColor(value) ? 'color' : value === NOTHING_BEHIND ? 'none' : value === USUAL_CARD || !this.follow() ? 'card' : 'default';
  });
  readonly choices = computed<{ id: Choice, name: string, help: string }[]>(() => [
    ...(this.follow() ? [{id: 'default' as const, name: this.follow()!, help: 'It follows what is chosen for all of them, also when that changes'}] : []),
    {id: 'card', name: 'Usual card', help: 'The same card as in every other game'},
    {id: 'none', name: 'Nothing', help: 'The table shows through everything the picture or the words leave open. On a pile the card under it does'},
    {id: 'color', name: 'Card in a color', help: 'The same card, in a color you pick'},
  ]);

  choose(choice: Choice) {
    if (choice === this.chosen()) return;
    this.picked.emit(choice === 'default' ? null : choice === 'card' ? (this.follow() ? USUAL_CARD : null) : choice === 'none' ? NOTHING_BEHIND : this.start());
  }
}
