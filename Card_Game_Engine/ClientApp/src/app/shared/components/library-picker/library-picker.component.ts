import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {FormsModule} from "@angular/forms";
import {MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {MatButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {DialogHeaderComponent} from "../../../_reusable-components/dialog-header/dialog-header.component";
import {LibraryGame, LibraryService} from "../../services/library.service";
import {GameThumbComponent} from "../game-thumb/game-thumb.component";
import {LibraryStateComponent} from "../library-state/library-state.component";
import {findInLibrary, searchWords} from "../../functions/game-search";

/** What the host chose: a library game, to play as it is or to change in the builder. */
export interface LibraryPick {
  game: LibraryGame;
  play: boolean;
}

/**
 * The library inside a room: the host picks another ready-made game without leaving (friends stay in the room).
 * Only chooses; the page that opened it loads the game.
 */
@Component({
  selector: 'app-library-picker',
  imports: [FormsModule, MatDialogContent, MatButton, MatIcon, MatTooltip, DialogHeaderComponent, GameThumbComponent, LibraryStateComponent],
  template: `
    <app-dialog-header icon="collections_bookmark" title="Ready-made games"></app-dialog-header>
    <mat-dialog-content class="content">
      <p class="note">The game replaces the one in this room. Everyone stays; a game being played ends.</p>
      <input [(ngModel)]="searchText" (ngModelChange)="search.set($event)" class="search" placeholder="Search games"
             aria-label="Search games">
      @if (library.loadError(); as error) {
        <p class="note">{{ error }}</p>
      } @else if (shown().length === 0) {
        <p class="note">No game matches.</p>
      }
      <div class="games">
        @for (game of shown(); track game.id) {
          <article [class.old]="library.problems()?.[game.id]" class="game">
            <app-game-thumb [pictures]="library.pictureUrls(game)" class="thumb"></app-game-thumb>
            <div class="about">
              <h3>{{ game.title }}</h3>
              <div class="meta">
                {{ game.players }} {{ game.players === 1 ? 'player' : 'players' }}{{ game.teams > 0 ? ' · ' + game.teams + ' teams' : '' }}
                @for (tag of game.tags; track tag) {
                  <span class="tag">{{ tag }}</span>
                }
                <app-library-state [game]="game"></app-library-state>
              </div>
              <p>{{ game.description }}</p>
            </div>
            <div class="actions">
              <button (click)="pick(game, true)" color="accent" mat-raised-button
                      matTooltip="Load it and go to the lobby with everyone in the room">
                <mat-icon>play_arrow</mat-icon>
                Play
              </button>
              <button (click)="pick(game, false)" mat-button matTooltip="Load a copy into the builder and change it your way">
                <mat-icon>edit</mat-icon>
                Edit
              </button>
            </div>
          </article>
        }
      </div>
    </mat-dialog-content>
  `,
  styles: [`
    .content { display: flex; flex-direction: column; gap: 12px; width: 720px; max-width: 100%; }
    .note { margin: 0; font-size: 13px; opacity: 0.75; flex: none; }
    .search {
      height: 38px; padding: 0 12px; border-radius: var(--radius-control, 8px); border: 1px solid var(--border-strong);
      background: var(--surface-2); color: var(--text); font: inherit;
    }
    .games { display: flex; flex-direction: column; gap: 10px; }
    .search { flex: none; }
    .game {
      display: grid; grid-template-columns: 150px 1fr auto; gap: 14px; align-items: center; padding: 10px;
      border: 1px solid var(--border, var(--border-strong)); border-radius: 12px; background: var(--surface-2);
    }
    .thumb { border-radius: 8px; overflow: hidden; }
    .about { min-width: 0; }
    .old .thumb, .old h3, .old p { opacity: 0.5; }
    .old .thumb { filter: grayscale(0.6); }
    h3 { margin: 0 0 2px; font-size: 16px; }
    .meta { font-size: 12px; opacity: 0.8; display: flex; flex-wrap: wrap; gap: 6px; align-items: center; }
    .tag { padding: 1px 8px; border-radius: 999px; border: 1px solid var(--border-strong); }
    .about p { margin: 6px 0 0; font-size: 13px; line-height: 1.35; display: -webkit-box; -webkit-line-clamp: 2;
      -webkit-box-orient: vertical; overflow: hidden; }
    .actions { display: flex; flex-direction: column; gap: 4px; }
    @media (max-width: 640px) {
      .game { grid-template-columns: 96px 1fr; }
      .actions { grid-column: 1 / -1; flex-direction: row; }
    }
  `]
})
export class LibraryPickerComponent implements OnInit {
  private dialogRef = inject<MatDialogRef<LibraryPickerComponent, LibraryPick>>(MatDialogRef);
  library = inject(LibraryService);

  searchText = '';
  search = signal('');
  shown = computed(() => findInLibrary(this.library.games(), {words: searchWords(this.search()), players: null, tag: null}));

  ngOnInit() {
    this.library.load();
  }

  pick(game: LibraryGame, play: boolean) {
    this.dialogRef.close({game, play});
  }
}
