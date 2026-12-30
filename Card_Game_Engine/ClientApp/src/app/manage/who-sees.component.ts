import {Component, input, output} from '@angular/core';
import {MatIcon} from '@angular/material/icon';

/** Whether everyone sees a Library game, or only its owner. */
@Component({
  selector: 'app-who-sees',
  imports: [MatIcon],
  template: `
    <div class="who" role="radiogroup" aria-label="Who sees this game">
      <button (click)="pick(true)" [attr.aria-checked]="everyone()" [class.on]="everyone()" [disabled]="disabled()" class="all" role="radio" type="button">
        <mat-icon aria-hidden="true">public</mat-icon>Everyone
      </button>
      <button (click)="pick(false)" [attr.aria-checked]="!everyone()" [class.on]="!everyone()" [disabled]="disabled()" role="radio" type="button">
        <mat-icon aria-hidden="true">lock</mat-icon>Only me
      </button>
    </div>
  `,
  styles: `
    .who {
      display: inline-flex;
      padding: 3px;
      border: 1px solid var(--border-strong);
      border-radius: 999px;
      background: var(--surface-0);
    }

    button {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      min-height: 30px;
      padding: 0 12px;
      border: none;
      border-radius: 999px;
      background: none;
      color: var(--text-muted);
      font: inherit;
      font-size: 13px;
      font-weight: 600;
      white-space: nowrap;
      cursor: pointer;
    }

    button:disabled {
      cursor: default;
    }

    .on {
      background: var(--surface-3);
      color: var(--text);
    }

    .on.all {
      background: var(--accent-soft);
      color: var(--accent);
    }

    mat-icon {
      width: 16px;
      height: 16px;
      font-size: 16px;
    }

    @media (pointer: coarse) {
      button {
        min-height: 40px;
      }
    }
  `,
})
export class WhoSeesComponent {
  readonly everyone = input.required<boolean>();
  readonly disabled = input(false);
  readonly picked = output<boolean>();

  pick(everyone: boolean) {
    if (everyone !== this.everyone()) this.picked.emit(everyone);
  }
}
