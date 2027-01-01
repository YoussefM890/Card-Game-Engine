import {Component, Input} from '@angular/core';

/**
 * v0.63: a small piece of the page around a table, in a theme's own colours, font and corners (the class in-theme-...), whatever
 * theme the page itself has: Felt Lounge and Paper put the same felt on the table, only what is around it differs.
 */
@Component({
  selector: 'app-theme-sample',
  templateUrl: './theme-sample.component.html',
  styleUrl: './theme-sample.component.scss',
  host: {'[class]': '"in-theme-" + theme'},
})
export class ThemeSampleComponent {
  /** Its id (THEMES). */
  @Input({required: true}) theme!: string;
  /** The game's name, as the bar shows it. */
  @Input() game = '';
}
