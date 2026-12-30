import {Component, signal} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {GAME_IS_SAVED} from '../shared/keep-words';

const READ = 'cge.gamesNoteRead';

/** v0.62: over the builder until it was read once in this browser: games are kept on the server too. (It stays on /what-we-keep.) */
@Component({
  selector: 'app-games-note',
  imports: [MatIcon],
  template: `
    @if (!read()) {
      <p role="note">
        <mat-icon aria-hidden="true">info</mat-icon>
        <span>{{ words }} <a href="what-we-keep" target="_blank">What we keep</a></span>
        <button (click)="done()" type="button">OK</button>
      </p>
    }
  `,
  styles: `
    p {
      display: flex; align-items: center; gap: 10px; margin: 0; padding: 6px 16px; border-bottom: 1px solid var(--border);
      background: var(--surface-1); color: var(--text-muted); font-size: 13.5px; line-height: 1.4;
    }
    mat-icon { flex: none; color: var(--accent); }
    span { flex: 0 1 auto; min-width: 0; }
    a { color: inherit; font-weight: 600; white-space: nowrap; }
    button {
      flex: none; min-width: 52px; height: 32px; border: 1px solid var(--border-strong); border-radius: 999px; background: var(--surface-2); color: var(--text);
      font: inherit; font-weight: 700; cursor: pointer;
    }
    @media (pointer: coarse) { button { height: 44px; } }
    @media (max-width: 559px), (max-height: 500px) { p { padding: 6px 12px; font-size: 12.5px; } mat-icon { display: none; } }
  `,
})
export class GamesNoteComponent {
  readonly words = GAME_IS_SAVED;
  readonly read = signal(wasRead());

  done() {
    this.read.set(true);
    try { localStorage.setItem(READ, '1'); } catch { /* storage blocked: said again the next time */ }
  }
}

function wasRead(): boolean {
  try { return !!localStorage.getItem(READ); } catch { return false; }
}
