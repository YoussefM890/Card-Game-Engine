import {computed, inject, Injectable} from '@angular/core';
import {MatDialog} from '@angular/material/dialog';
import {AppStateService} from '../../services/app-state.service';

/** v0.62: "Send a note" to the one who makes the app, while the owner takes notes (a switch on their page; the server holds to it too). */
@Injectable({providedIn: 'root'})
export class SendNoteService {
  private dialog = inject(MatDialog);
  private app = inject(AppStateService);
  readonly offered = computed(() => this.app.state().notes);
  /** What was written and not sent: there again the next time. */
  draft = '';

  async open() {
    const {SendNoteComponent} = await import('./send-note.component');
    this.dialog.open(SendNoteComponent, {width: '520px', maxWidth: 'calc(100vw - 16px)'});
  }
}
