import {Component, computed, inject, signal} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {AppStateService} from '../services/app-state.service';

const CLOSED = 'cge.closedMessage';

/** v0.62: what the owner of the app says to everybody, over whatever page is open, until its reader closes it. */
@Component({
  selector: 'app-owner-message',
  imports: [MatIcon],
  template: `
    @if (shown(); as text) {
      <div class="box" role="status">
        <mat-icon aria-hidden="true">campaign</mat-icon>
        <span>{{ text }}</span>
        <button (click)="close()" type="button">OK</button>
      </div>
    }
  `,
  styles: `
    .box {
      position: fixed; top: calc(var(--safe-top) + 8px); left: 0; right: 0; z-index: 1900; margin-inline: auto; width: fit-content; max-width: min(560px, calc(100% - 16px));
      display: flex; align-items: center; gap: 10px; padding: 8px 8px 8px 16px; border: 1px solid var(--border-strong); border-radius: 16px;
      background: var(--surface-2); color: var(--text); font-size: 14.5px; box-shadow: var(--shadow-xl);
    }
    mat-icon { flex: none; color: var(--accent); }
    span { overflow-wrap: anywhere; min-width: 0; }
    button {
      flex: none; min-width: 52px; height: 38px; border: 0; border-radius: 999px; background: var(--accent); color: var(--accent-contrast); font: inherit; font-weight: 700; cursor: pointer;
    }
    @media (pointer: coarse) { button { height: 44px; } }
  `,
})
export class OwnerMessageComponent {
  private app = inject(AppStateService);
  private readonly closed = signal(read());
  readonly shown = computed(() => {
    const {message, messageId} = this.app.state();
    return message && messageId !== this.closed() ? message : null;
  });

  close() {
    const id = this.app.state().messageId;
    this.closed.set(id);
    try { sessionStorage.setItem(CLOSED, `${id}`); } catch { /* storage blocked: closed until the page is loaded again */ }
  }
}

function read(): number {
  try { return Number(sessionStorage.getItem(CLOSED) ?? 0); } catch { return 0; }
}
