import {Component, inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle} from '@angular/material/dialog';
import {MatButton} from '@angular/material/button';

/** Asks before leaving a room: one slip next to the other buttons would end the table for everyone. */
@Component({
  selector: 'app-leave-dialog',
  imports: [MatDialogTitle, MatDialogContent, MatDialogActions, MatDialogClose, MatButton],
  template: `
    <h2 mat-dialog-title>Leave the room?</h2>
    <mat-dialog-content>
      @if (data.isHost) {
        <p>You are the host: the room closes for everyone at the table.</p>
      } @else if (data.seatKept) {
        <p>Your seat is kept: join again with the invite link and play on. Until then a bot may play it.</p>
      } @else {
        <p>You can join again with the invite link.</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button [mat-dialog-close]="false" cdkFocusInitial class="action" mat-stroked-button>Stay</button>
      <button [mat-dialog-close]="true" class="action leave" mat-flat-button>Leave</button>
    </mat-dialog-actions>
  `,
  styles: [`
    p {
      margin: 0;
      color: var(--text);
    }

    .action {
      min-height: 44px;
      min-width: 88px;
    }

    .leave {
      --mdc-filled-button-container-color: var(--danger);
      --mdc-filled-button-label-text-color: var(--surface-0);
      --mat-button-filled-container-color: var(--danger);
      --mat-button-filled-label-text-color: var(--surface-0);
      --mat-button-filled-disabled-container-color: var(--danger);
      background: var(--danger);
      color: var(--surface-0);
    }
  `]
})
export class LeaveDialogComponent {
  /** seatKept (v0.58): they play in a running game, and find their seat again when they come back. */
  data = inject<{ isHost: boolean, seatKept: boolean }>(MAT_DIALOG_DATA);
}
