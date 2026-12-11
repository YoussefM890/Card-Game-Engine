import {Component, inject} from '@angular/core';
import {FormsModule} from "@angular/forms";
import {MAT_DIALOG_DATA, MatDialogActions, MatDialogClose, MatDialogContent, MatDialogRef, MatDialogTitle} from "@angular/material/dialog";
import {MatButton} from "@angular/material/button";
import {MatFormField, MatLabel} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";

export interface EntryDialogData {
  mode: 'rename' | 'delete';
  name: string;
}

/** A small dialog for a saved game: a new name (result: the name) or "delete this game?" (result: true). */
@Component({
  selector: 'app-entry-dialog',
  imports: [FormsModule, MatDialogTitle, MatDialogContent, MatDialogActions, MatDialogClose, MatButton, MatFormField, MatLabel, MatInput],
  template: `
    @if (data.mode === 'rename') {
      <h2 mat-dialog-title>Rename this game</h2>
      <mat-dialog-content>
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="field">
          <mat-label>Name</mat-label>
          <input (keydown.enter)="save()" [(ngModel)]="name" matInput maxlength="80" autofocus>
        </mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button mat-dialog-close>Cancel</button>
        <button (click)="save()" [disabled]="!name.trim()" color="accent" mat-raised-button>Rename</button>
      </mat-dialog-actions>
    } @else {
      <h2 mat-dialog-title>Delete "{{ data.name }}"?</h2>
      <mat-dialog-content>
        <p>It is removed from My games and this can't be undone. Download it first to keep a copy.</p>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button mat-dialog-close>Cancel</button>
        <button [mat-dialog-close]="true" color="warn" mat-raised-button>Delete</button>
      </mat-dialog-actions>
    }
  `,
  styles: [`.field { width: min(420px, 100%); margin-top: 4px; } p { margin: 0; overflow-wrap: anywhere; }`]
})
export class EntryDialogComponent {
  readonly data = inject<EntryDialogData>(MAT_DIALOG_DATA);
  private ref = inject(MatDialogRef<EntryDialogComponent>);
  name = this.data.name;

  save() {
    if (this.name.trim()) this.ref.close(this.name.trim());
  }
}
