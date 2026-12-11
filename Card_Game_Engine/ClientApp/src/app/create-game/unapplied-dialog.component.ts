import {Component, inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogModule} from '@angular/material/dialog';
import {MatButton} from '@angular/material/button';

export interface UnappliedDialogData {
  /** The page with edits that were not applied (its title). */
  page: string;
  /** What the person was about to do, to finish the sentence: "leave this page", "save and play". */
  action: string;
}

/** Asks what to do with edits that were not applied yet: apply them, drop them, or stay on the page. */
@Component({
  selector: 'app-unapplied-dialog',
  imports: [MatDialogModule, MatButton],
  template: `
    <h2 mat-dialog-title>Changes not applied yet</h2>
    <mat-dialog-content>
      <p>You changed {{ data.page }}, but did not press Apply. Apply them before you {{ data.action }}?</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button [mat-dialog-close]="'stay'" mat-button type="button">Stay here</button>
      <button [mat-dialog-close]="'drop'" mat-button type="button">Don't apply</button>
      <button [mat-dialog-close]="'apply'" cdkFocusInitial color="primary" mat-flat-button type="button">Apply</button>
    </mat-dialog-actions>
  `,
  styles: `p { margin: 0; }`,
})
export class UnappliedDialogComponent {
  readonly data = inject<UnappliedDialogData>(MAT_DIALOG_DATA);
}
