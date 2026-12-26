import {withFileData} from '../../shared/files/file-data';
import {GameVariantsService} from "../../shared/services/game-variants.service";
import {Component, inject, OnInit, signal} from '@angular/core';
import {FormsModule} from "@angular/forms";
import {MatDialogActions, MatDialogClose, MatDialogContent, MatDialogRef} from "@angular/material/dialog";
import {MatButton} from "@angular/material/button";
import {MatFormField, MatHint, MatLabel} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatIcon} from "@angular/material/icon";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {SignalRService} from "../../shared/services/signalr.service";
import {LibraryService} from "../../shared/services/library.service";
import {MyGamesService} from "../../shared/services/my-games.service";
import {GameThumbComponent} from "../../shared/components/game-thumb/game-thumb.component";
import {filterDictBySize} from "../../shared/functions/global";

/**
 * Adds the game in the builder to the library (development server only): the server writes it into the app's
 * source with its pictures, and the next commit ships it. The pictures are the ones My games took the last time
 * this game was played, so play it once first.
 */
@Component({
  selector: 'app-add-to-library',
  imports: [FormsModule, MatDialogContent, MatDialogActions, MatDialogClose, MatButton, MatFormField, MatLabel,
    MatHint, MatInput, MatIcon, DialogHeaderComponent, GameThumbComponent],
  template: `
    <app-dialog-header icon="library_add" title="Add to Library"></app-dialog-header>
    <mat-dialog-content class="content">
      <app-game-thumb [game]="game" [pictures]="pictures()" class="thumb"></app-game-thumb>
      @if (pictures().length === 0) {
        <p class="note">
          No pictures yet: play this game once (Save &amp; play, then Start game) and the card gets screenshots.
          Without them it shows a drawing of the board.
        </p>
      } @else {
        <p class="note">{{ pictures().length }} pictures from the last time you played it.</p>
      }
      <mat-form-field appearance="outline" subscriptSizing="dynamic">
        <mat-label>Title</mat-label>
        <input [(ngModel)]="title" matInput maxlength="60">
        <mat-hint>A game with the same title replaces the one in the library.</mat-hint>
      </mat-form-field>
      <mat-form-field appearance="outline" subscriptSizing="dynamic">
        <mat-label>Description</mat-label>
        <textarea [(ngModel)]="description" matInput rows="3"
                  placeholder="How it plays, in two or three sentences"></textarea>
      </mat-form-field>
      <mat-form-field appearance="outline" subscriptSizing="dynamic">
        <mat-label>Kinds of game</mat-label>
        <input [(ngModel)]="tags" matInput placeholder="e.g. trick-taking, teams">
        <mat-hint>Comma separated. In use: {{ knownTags || 'none yet' }}</mat-hint>
      </mat-form-field>
      @if (error()) {
        <p class="error">{{ error() }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cancel</button>
      <button (click)="add()" [disabled]="!game || !title.trim() || saving()" color="accent" mat-raised-button>
        <mat-icon>library_add</mat-icon>
        {{ saving() ? 'Adding…' : 'Add to Library' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .content { display: flex; flex-direction: column; gap: 12px; width: 440px; max-width: 100%; }
    .thumb { border-radius: 10px; overflow: hidden; }
    .note { margin: 0; font-size: 13px; opacity: 0.75; }
    .error { margin: 0; color: var(--error); font-size: 13px; }
  `]
})
export class AddToLibraryComponent implements OnInit {
  private dialogRef = inject<MatDialogRef<AddToLibraryComponent>>(MatDialogRef);
  private signalr = inject(SignalRService);
  private variants = inject(GameVariantsService);
  private library = inject(LibraryService);
  private myGames = inject(MyGamesService);

  game: any;
  title = '';
  description = '';
  tags = '';
  knownTags = '';
  pictures = signal<Blob[]>([]);
  saving = signal(false);
  error = signal<string | null>(null);

  async ngOnInit() {
    // The whole file: the game with its variants as differences. Without it nothing is added (the form alone
    // holds the open variant's full game, which is not the game)
    this.game = await this.variants.file(this.signalr.createGameForm);
    if (!this.game) {
      this.error.set('The open variant could not be saved, so the game can\'t be added now. ' + this.variants.problems().join(' '));
      return;
    }
    this.game.grid = filterDictBySize(this.game.grid, this.game.width * this.game.height);
    this.title = this.game.name ?? '';
    await this.library.load();
    const existing = this.library.games().find(g => g.title.toLowerCase() === this.title.trim().toLowerCase());
    if (existing) {
      this.description = existing.description;
      this.tags = existing.tags.join(', ');
    }
    this.knownTags = this.library.allTags().join(', ');
    const id = this.myGames.currentEntryId;
    if (id) this.pictures.set((await this.myGames.get(id))?.pictures ?? []);
  }

  async add() {
    this.saving.set(true);
    this.error.set(null);
    try {
      const pictures = await Promise.all(this.pictures().map(toDataUrl));
      const result = await this.library.add({
        title: this.title.trim(),
        description: this.description.trim(),
        tags: this.tags.split(',').map(t => t.trim()).filter(Boolean),
        game: this.game,
        pictures,
        fileData: (await withFileData(this.game)).game.fileData,
      });
      this.dialogRef.close(result);
    } catch (e: any) {
      this.error.set(e?.message ?? String(e));
    } finally {
      this.saving.set(false);
    }
  }
}

function toDataUrl(blob: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result as string);
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(blob);
  });
}
