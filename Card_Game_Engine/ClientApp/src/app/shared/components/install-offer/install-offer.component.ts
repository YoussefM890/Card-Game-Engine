import {Component, inject} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {InstallService} from '../../services/install.service';

/**
 * v0.43: one quiet line on the end-of-game card offering to install CGE. It shows at most once in two weeks and
 * never after two "Not now" (InstallService.gameEnded decides); nothing is ever shown during play.
 */
@Component({
  selector: 'app-install-offer',
  imports: [MatIcon],
  template: `
    @if (installer.offerAfterGame()) {
      <div class="offer">
        <mat-icon>install_mobile</mat-icon>
        <span class="words">Play CGE like an app: its own icon, no browser bars.</span>
        <span class="buttons">
          <button (click)="installer.install()" class="yes" type="button">Install</button>
          <button (click)="installer.notNow()" class="no" type="button">Not now</button>
        </span>
      </div>
    }
  `,
  styles: `
    .offer {
      display: flex;
      align-items: center;
      flex-wrap: wrap;
      justify-content: center;
      gap: 6px 10px;
      margin-top: 14px;
      padding-top: 12px;
      border-top: 1px solid var(--border);
      color: var(--text-muted);
      font-size: 13px;
      text-align: left;
    }

    mat-icon {
      flex: none;
      width: 20px;
      height: 20px;
      font-size: 20px;
    }

    .words {
      flex: 1 1 180px;
    }

    .buttons {
      display: flex;
      gap: 6px;
    }

    button {
      min-height: 40px;
      padding: 0 14px;
      border-radius: 999px;
      border: 1px solid var(--border-strong);
      background: transparent;
      color: var(--text);
      font: inherit;
      font-weight: 600;
      white-space: nowrap;
      cursor: pointer;
    }

    .yes {
      border-color: var(--accent);
      color: var(--accent);
    }

    .no {
      border-color: transparent;
      color: var(--text-muted);
    }
  `,
})
export class InstallOfferComponent {
  readonly installer = inject(InstallService);
}
