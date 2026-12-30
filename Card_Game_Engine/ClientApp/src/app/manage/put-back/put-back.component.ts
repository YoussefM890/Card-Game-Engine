import {Component, computed, inject, OnInit, signal} from '@angular/core';
import {MatButton} from '@angular/material/button';
import {MatCheckbox} from '@angular/material/checkbox';
import {MAT_DIALOG_DATA, MatDialog, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogRef} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {DialogHeaderComponent} from '../../_reusable-components/dialog-header/dialog-header.component';
import {OwnerLibraryService} from '../../shared/services/owner-library.service';
import {fileText, ReturnGame, ReturnPlan, returnText} from '../../shared/functions/return-words';

/** v0.62: a file of the whole Library: shows what putting it back would do, game by game, and does what is ticked. */
@Component({
  selector: 'app-put-back',
  imports: [DialogHeaderComponent, MatButton, MatCheckbox, MatDialogActions, MatDialogClose, MatDialogContent, MatIcon, MatProgressSpinner],
  template: `
    <app-dialog-header icon="settings_backup_restore" title="Put the Library back"></app-dialog-header>
    <mat-dialog-content class="content">
      @if (plan(); as plan) {
        <p class="hint">{{ about(plan) }}</p>
        @for (game of plan.games; track game.id) {
          <mat-checkbox (change)="tick(game, $event.checked)" [checked]="chosen().has(game.id)" [class.off]="game.blocked" [disabled]="!!game.blocked || saving()" class="game">
            <b>{{ game.title }}</b>
            <small [class.careful]="game.problem || game.blocked">{{ game.blocked ?? text(game) }}</small>
          </mat-checkbox>
        }
        @if (plan.games.length) {
          <p class="hint">Nothing that is in the Library now is lost: it stays under each game's versions.</p>
        }
      } @else if (!error()) {
        <div class="wait"><mat-spinner diameter="32"></mat-spinner><p class="hint">Looking at every game in the file…</p></div>
      }
      @if (error(); as why) {
        <div class="box" role="alert"><mat-icon aria-hidden="true">block</mat-icon><span>{{ why }}</span></div>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button [disabled]="saving()" mat-button mat-dialog-close>{{ plan()?.games?.length ? 'Cancel' : 'Close' }}</button>
      @if (plan()?.games?.length) {
        <button (click)="putBack()" [disabled]="!chosen().size || saving()" color="accent" mat-raised-button>
          <mat-icon>settings_backup_restore</mat-icon>
          {{ saving() ? 'One moment…' : chosen().size === 1 ? 'Put 1 game back' : 'Put ' + chosen().size + ' games back' }}
        </button>
      }
    </mat-dialog-actions>
  `,
  styleUrls: ['../manage.scss', './put-back.component.scss'],
})
export class PutBackComponent implements OnInit {
  private ref = inject<MatDialogRef<PutBackComponent, string>>(MatDialogRef);
  private owned = inject(OwnerLibraryService);
  private file = inject<Blob>(MAT_DIALOG_DATA);

  readonly plan = signal<ReturnPlan | null>(null);
  readonly error = signal('');
  readonly saving = signal(false);
  readonly chosen = signal<ReadonlySet<string>>(new Set());
  private readonly seen = computed(() => new Set(this.owned.games().filter(g => g.everyone).map(g => g.id)));

  static open(dialog: MatDialog, file: Blob) {
    return dialog.open<PutBackComponent, Blob, string>(PutBackComponent, {data: file, width: '620px', maxWidth: '94vw', autoFocus: 'dialog'});
  }

  async ngOnInit() {
    try {
      const plan = await this.owned.lookAtEverything(this.file);
      this.chosen.set(new Set(plan.games.filter(g => g.byItself).map(g => g.id)));
      this.plan.set(plan);
    } catch (problem: any) {
      this.error.set(problem?.message ?? String(problem));
    }
  }

  readonly about = fileText;

  text(game: ReturnGame): string {
    return returnText(game, this.seen().has(game.id));
  }

  tick(game: ReturnGame, on: boolean) {
    const chosen = new Set(this.chosen());
    if (on) chosen.add(game.id); else chosen.delete(game.id);
    this.chosen.set(chosen);
  }

  async putBack() {
    const plan = this.plan()!;
    const games = plan.games.filter(g => this.chosen().has(g.id));
    this.saving.set(true);
    this.error.set('');
    this.ref.disableClose = true;
    try {
      await this.owned.putEverythingBack(plan.key, games);
      this.ref.close(games.length === 1 ? `${games[0].title} is put back.` : `${games.length} games are put back.`);
    } catch (problem: any) {
      this.error.set(problem?.message ?? String(problem));
    } finally {
      this.saving.set(false);
      this.ref.disableClose = false;
    }
  }
}
