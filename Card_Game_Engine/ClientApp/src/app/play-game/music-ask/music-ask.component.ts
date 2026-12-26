import {Component, inject} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {SoundService} from '../../shared/services/sound.service';

/**
 * v0.57: a game with music of its own asks each player once whether to play it (never by itself: nobody likes a page that
 * starts singing). The answer is about this game's tune only and stays in this browser; the Music switch changes it.
 */
@Component({
  selector: 'app-music-ask',
  imports: [MatIcon],
  template: `
    @if (sound.askMusic()) {
      <div aria-label="Music" class="ask" role="group">
        <mat-icon aria-hidden="true">music_note</mat-icon>
        <p>This game has its own music. Play it?</p>
        <div class="answers">
          <button (click)="sound.playMusic(false, true)" class="no" type="button">No, thanks</button>
          <button (click)="sound.playMusic(true, true)" class="yes" type="button">Play it</button>
        </div>
      </div>
    }
  `,
  styleUrl: './music-ask.component.scss',
})
export class MusicAskComponent {
  readonly sound = inject(SoundService);
}
