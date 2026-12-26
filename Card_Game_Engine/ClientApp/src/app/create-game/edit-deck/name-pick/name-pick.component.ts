import {Component, computed, input, output} from '@angular/core';
import {MatTooltip} from '@angular/material/tooltip';

/**
 * v0.57: whether a card's name is written on it. For one card, and for the whole game (then there is nothing above it to
 * follow, so no first choice).
 */
@Component({
  selector: 'app-name-pick',
  imports: [MatTooltip],
  template: `
    <div [attr.aria-label]="label()" class="choices" role="radiogroup">
      @for (one of choices(); track one.name) {
        <button (click)="chosen() === one.shown || picked.emit(one.shown)" [attr.aria-checked]="chosen() === one.shown" [class.active]="chosen() === one.shown"
                [matTooltip]="one.help" role="radio" type="button">{{ one.name }}</button>
      }
    </div>
  `,
  styleUrl: '../behind-pick/behind-pick.component.scss',
})
export class NamePickComponent {
  /** Shown, not shown, or nothing (as the default says). */
  readonly value = input<boolean | null | undefined>(null);
  readonly label = input('The name on the card');
  /** What the first choice is called ("As the game says"); left out: there is none, and nothing said means shown. */
  readonly follow = input<string | null>(null);
  readonly picked = output<boolean | null>();

  readonly chosen = computed(() => this.value() ?? (this.follow() ? null : true));
  readonly choices = computed<{ shown: boolean | null, name: string, help: string }[]>(() => [
    ...(this.follow() ? [{shown: null, name: this.follow()!, help: 'It follows what is chosen for all of them, also when that changes'}] : []),
    {shown: true, name: 'Shown', help: 'A card without a picture, or a rank and suit, shows its name'},
    {shown: false, name: 'Not shown', help: 'The name is only for rules, messages and the lists here'},
  ]);
}
