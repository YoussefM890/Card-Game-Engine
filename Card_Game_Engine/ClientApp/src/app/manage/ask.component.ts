import {Component, inject} from '@angular/core';
import {MatButton} from '@angular/material/button';
import {MAT_DIALOG_DATA, MatDialog, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle} from '@angular/material/dialog';
import {firstValueFrom} from 'rxjs';

interface Question {
  title: string;
  text: string;
  /** What the button that does it says. */
  yes: string;
}

/** Asks before something that can't be undone. */
@Component({
  selector: 'app-ask',
  imports: [MatButton, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogTitle],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content><p>{{ data.text }}</p></mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cancel</button>
      <button [mat-dialog-close]="true" color="warn" mat-raised-button>{{ data.yes }}</button>
    </mat-dialog-actions>
  `,
  styles: `p { margin: 0; overflow-wrap: anywhere; }`,
})
export class AskComponent {
  readonly data = inject<Question>(MAT_DIALOG_DATA);

  static async ask(dialog: MatDialog, data: Question): Promise<boolean> {
    return !!await firstValueFrom(dialog.open(AskComponent, {data, width: '460px', maxWidth: '92vw'}).afterClosed());
  }
}
