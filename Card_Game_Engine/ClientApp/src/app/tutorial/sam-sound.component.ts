import {ChangeDetectionStrategy, Component, inject} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {MOODS} from './chapter';
import {COMMON} from './sam-says';
import {SamSoundService} from './sam-sound.service';

/** v0.63: the small speaker beside Sam: his voice and his sounds, on or off. */
@Component({
  selector: 'app-sam-sound',
  imports: [MatIcon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ng-content/>
    <!-- On trial: three voices to choose from. Only the one that is picked stays, and this group goes. -->
    <span aria-label="Sam's voice" class="voices" role="group">Voice
      @for (voice of [].constructor(sound.voices); track $index) {
        <button (click)="pick($index)" [attr.aria-pressed]="sound.voice() === $index" [title]="'Voice ' + ($index + 1) + ' (press again: his other moods)'" type="button">{{ $index + 1 }}</button>
      }
    </span>
    <button (click)="sound.toggle()" [attr.aria-label]="says.sound" [attr.aria-pressed]="sound.on()" [title]="sound.on() ? says.soundOff : says.soundOn" class="speaker" type="button">
      <mat-icon>{{ sound.on() ? 'volume_up' : 'volume_off' }}</mat-icon>
    </button>`,
  styles: `
    /* (a surface of its own: during a talk the page behind it is dimmed) */
    :host { position: fixed; z-index: 1; right: 14px; bottom: 6px; display: flex; align-items: center; gap: 8px; padding-left: 10px; border-radius: 16px; background: var(--surface-1); color: var(--text-muted); font-size: 12px; }
    :host:not(:has(.voices)) { padding: 0; }
    .voices { display: flex; align-items: center; gap: 4px; }
    button { display: grid; place-content: center; border: 0; background: none; color: inherit; cursor: pointer; }
    .voices button { width: 22px; height: 22px; border: 1px solid var(--border-strong); border-radius: 50%; font: 600 12px/1 var(--font-body, sans-serif); }
    .voices [aria-pressed=true] { background: var(--accent); border-color: var(--accent); color: var(--accent-contrast); }
    .speaker { width: 30px; height: 30px; padding: 0; border-radius: 50%; }
    .speaker mat-icon { width: 20px; height: 20px; font-size: 20px; }
    button:focus-visible { outline: 3px solid var(--focus-ring); outline-offset: 1px; }
    @media (hover: hover) { .speaker:hover { background: var(--surface-3); color: var(--text); } }`,
})
export class SamSoundComponent {
  protected readonly sound = inject(SamSoundService);
  protected readonly says = COMMON;
  private mood = 0;

  protected pick(voice: number) {
    this.mood = this.sound.voice() === voice ? (this.mood + 1) % MOODS.length : 0;
    this.sound.pick(voice, MOODS[this.mood]);
  }
}
