import {Component, Input, input, output} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {
  Appearance,
  AppearanceOption,
  CARD_BACKS,
  ANIMATION_SPEEDS,
  CARD_FACES,
  TABLES,
  ThemeOption,
  THEMES
} from '../../services/theme.service';

type Field = keyof Appearance;

/**
 * Picks a theme, table, card back and card face. Used by players (their own look) and by game makers (the
 * game's look). Each row can be left on "Default", which means the game's choice for a player, or the
 * theme's choice for a game.
 */
@Component({
  selector: 'app-appearance-picker',
  imports: [MatIcon],
  templateUrl: './appearance-picker.component.html',
  styleUrl: './appearance-picker.component.scss'
})
export class AppearancePickerComponent {
  @Input() value: Appearance = {};
  /** What "Default" means here, e.g. "Game's choice" or "Theme's choice". */
  readonly defaultLabel = input('Default');
  /** v0.61: a game chooses the speed of its cards with their animations (Look & sound). */
  readonly speed = input(true);
  readonly valueChange = output<Appearance>();

  readonly themes: ThemeOption[] = THEMES;
  readonly tables: AppearanceOption[] = TABLES;
  readonly backs: AppearanceOption[] = CARD_BACKS;
  readonly faces: AppearanceOption[] = CARD_FACES;
  readonly speeds: AppearanceOption[] = ANIMATION_SPEEDS;

  isPicked(field: Field, id: string | null): boolean {
    return (this.value?.[field] ?? null) === id;
  }

  pick(field: Field, id: string | null) {
    this.value = {...this.value, [field]: id};
    this.valueChange.emit(this.value);
  }
}
