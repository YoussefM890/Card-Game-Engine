import {Component, input, output} from '@angular/core';
import {BotLevel} from "../namespace/classes/moves";

/** How well a bot plays (v0.58): one button a level, from the weakest to the strongest. */
@Component({
  selector: 'app-level-choice',
  template: `
    <div [attr.aria-label]="label()" class="levels" role="radiogroup">
      @for (level of levels(); track level.key) {
        <button (click)="picked.emit(level.key)" [attr.aria-checked]="level.key === value()" [class.on]="level.key === value()"
                [disabled]="disabled()" [title]="level.about" role="radio" type="button">{{ level.name }}</button>
      }
    </div>
  `,
  styleUrl: './level-choice.component.scss',
})
export class LevelChoiceComponent {
  readonly levels = input.required<BotLevel[]>();
  readonly value = input<string | null>(null);
  readonly label = input('How well it plays');
  readonly disabled = input(false);
  readonly picked = output<string>();
}
