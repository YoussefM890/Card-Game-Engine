import {Component} from '@angular/core';
import {MatDialogClose, MatDialogContent, MatDialogTitle} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';

/**
 * v0.43: how to put CGE on an iPhone or iPad, where the browser has no install box of its own to open
 * (InstallService.install opens this instead).
 */
@Component({
  selector: 'app-install-how-to',
  imports: [MatDialogTitle, MatDialogContent, MatDialogClose, MatIcon],
  template: `
    <h2 mat-dialog-title>Install CGE on this device</h2>
    <mat-dialog-content>
      <ol class="steps">
        <li>Tap <mat-icon aria-label="Share">ios_share</mat-icon> <b>Share</b> in your browser's bar.</li>
        <li>Choose <b>Add to Home Screen</b>.</li>
        <li>Tap <b>Add</b>. CGE gets its own icon and opens without the browser's bars.</li>
      </ol>
      <p class="hint">Not in the list? Open this page in Safari first.</p>
      <button class="close" mat-dialog-close type="button">Got it</button>
    </mat-dialog-content>
  `,
  styles: `
    .steps {
      margin: 0;
      padding-left: 22px;
      line-height: 1.6;
      color: var(--text);
    }

    li + li {
      margin-top: 6px;
    }

    mat-icon {
      width: 18px;
      height: 18px;
      font-size: 18px;
      vertical-align: -3px;
    }

    .hint {
      margin: 12px 0 0;
      color: var(--text-muted);
      font-size: 13px;
    }

    .close {
      display: block;
      margin: 16px 0 4px auto;
      height: 40px;
      padding: 0 18px;
      border: 0;
      border-radius: 999px;
      background: var(--accent);
      color: var(--accent-contrast);
      font: inherit;
      font-weight: 600;
      cursor: pointer;
    }
  `,
})
export class InstallHowToComponent {
}
