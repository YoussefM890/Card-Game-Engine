import {Component, effect, inject} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {SoundService} from '../../shared/services/sound.service';

/**
 * v0.57: a game with music of its own asks each player once whether to play it (never by itself: nobody likes a page that
 * starts singing). The answer is about this game's tune only and stays in this browser; the music button beside the sound
 * button (a phone's menu) changes it. Asked in the lobby, where no card lies: over a table it hid a hand or a cell. Who comes to a running
 * game gets a short offer among the messages instead (game-messages).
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
          <button (click)="sound.playMusic(false, true)" class="no" type="button">No</button>
          <button (click)="sound.playMusic(true, true)" class="yes" type="button">Play it</button>
        </div>
      </div>
    }
  `,
  styleUrl: './music-ask.component.scss',
})
export class MusicAskComponent {
  readonly sound = inject(SoundService);

  constructor() {
    effect(() => {
      if (this.sound.askMusic()) this.sound.musicAsked();
    });
  }
}
