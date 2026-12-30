import {Component, inject, signal} from '@angular/core';
import {toSignal} from '@angular/core/rxjs-interop';
import {FormsModule} from '@angular/forms';
import {MatButton} from '@angular/material/button';
import {MatDialogActions, MatDialogClose, MatDialogContent, MatDialogRef, MatDialogTitle} from '@angular/material/dialog';
import {MatSnackBar} from '@angular/material/snack-bar';
import {PAGE_NAMES} from '../../functions/stats-words';
import {ConfigService} from '../../services/config.service';
import {OwnerService} from '../../services/owner.service';
import {SignalRService} from '../../services/signalr.service';
import {pageOf} from '../../services/visit.service';
import {SendNoteService} from './send-note.service';

/** As the server takes it (TesterNotes). */
const LONGEST = 2000;

@Component({
  selector: 'app-send-note',
  imports: [FormsModule, MatButton, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle],
  template: `
    <h2 mat-dialog-title>Send a note</h2>
    <mat-dialog-content>
      <label for="note-text">What is broken, missing or hard to understand? What do you like?</label>
      <textarea [(ngModel)]="notes.draft" [attr.maxlength]="longest" cdkFocusInitial id="note-text" placeholder="What did you do, and what happened?" rows="6"></textarea>
      @if (notes.draft.length > longest - 200) { <p class="hint left">{{ longest - notes.draft.length }} letters left</p> }
      <p class="hint">Sent with it: {{ with }}. Not your name: if you want an answer, write who you are.
        <a href="what-we-keep" target="_blank">What we keep</a></p>
      @if (failed(); as why) { <p class="failed" role="alert">{{ why }}</p> }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button class="action" mat-dialog-close mat-button type="button">Cancel</button>
      <button (click)="send()" [disabled]="busy() || !notes.draft.trim()" class="action" color="accent" mat-raised-button type="button">{{ busy() ? 'Sending…' : 'Send' }}</button>
    </mat-dialog-actions>
  `,
  styles: `
    label { display: block; margin-bottom: 8px; color: var(--text); }
    textarea {
      display: block; box-sizing: border-box; width: 100%; min-height: 120px; max-height: 45vh; padding: 10px 12px; resize: vertical; border: 1px solid var(--border-strong);
      border-radius: 12px; background: var(--surface-0); color: var(--text); font: 400 16px/1.45 var(--font-body, inherit);
    }
    textarea:focus { outline: none; border-color: var(--accent); }
    p { margin: 8px 0 0; }
    .hint { font-size: 13px; color: var(--text-muted); }
    .hint a { color: inherit; font-weight: 600; white-space: nowrap; }
    .left { text-align: right; }
    .failed { color: var(--danger); font-weight: 600; }
    .action { min-width: 88px; min-height: 44px; }
    @media (max-height: 500px) { textarea { min-height: 72px; height: 72px; } }
  `,
})
export class SendNoteComponent {
  readonly notes = inject(SendNoteService);
  private config = inject(ConfigService);
  private dialog = inject(MatDialogRef);
  private snackbar = inject(MatSnackBar);
  private readonly game = toSignal(inject(SignalRService).game$);
  readonly longest = LONGEST;
  readonly busy = signal(false);
  readonly failed = signal<string | null>(null);

  private readonly page = pageOf(location.pathname);
  private readonly phone = matchMedia('(pointer: coarse)').matches;
  /** (the last game may still be known on a page that has none) */
  private readonly title = this.page === 'play' || this.page === 'create' ? this.game()?.name?.trim() || null : null;
  readonly with = [
    `the page (${PAGE_NAMES[this.page]})`, ...(this.title ? [`the game (${this.title})`] : []), this.phone ? 'that it is a phone or tablet' : 'that it is a computer',
    `the version (${inject(OwnerService).me()?.app ?? '?'})`].join(', ');

  async send() {
    this.busy.set(true);
    this.failed.set(null);
    try {
      const answer = await fetch(`${this.config.baseUrl}/api/notes`, {
        method: 'POST', headers: {'Content-Type': 'application/json'}, credentials: 'omit',
        body: JSON.stringify({text: this.notes.draft, page: this.page, game: this.title, phone: this.phone}),
      }).catch(() => null);
      if (!answer?.ok) {
        this.failed.set((await answer?.json().catch(() => null))?.error ?? 'The note didn\'t arrive. Check your connection and try again.');
        return;
      }

      this.notes.draft = '';
      this.dialog.close();
      this.snackbar.open('Thank you! Your note was sent.', '', {duration: 3000});
    } finally {
      this.busy.set(false);
    }
  }
}
