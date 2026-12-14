import {Injectable, signal} from '@angular/core';

const STORAGE = 'cge-variables-hidden';

/**
 * v0.44: which of a game's shared variables this player chose not to see while playing. Display only and the
 * player's own: kept in this browser per game (by the game's name), for the side panel and the copy on the table.
 * Nothing is hidden for good: the Variables panel keeps a "N hidden" line that shows them again.
 */
@Injectable({providedIn: 'root'})
export class VariableChoiceService {
  /** Game name -> the labels of the variables the player hid. */
  private readonly hidden = signal<Record<string, string[]>>(this.read());

  isHidden(game: string | null | undefined, label: string): boolean {
    return (this.hidden()[game ?? ''] ?? []).includes(label);
  }

  toggle(game: string | null | undefined, label: string) {
    const key = game ?? '';
    const now = this.hidden()[key] ?? [];
    const next = now.includes(label) ? now.filter(l => l !== label) : [...now, label];
    const all = {...this.hidden()};
    if (next.length) all[key] = next; else delete all[key];
    this.hidden.set(all);
    try {
      localStorage.setItem(STORAGE, JSON.stringify(all));
    } catch {
      // A full or blocked storage: the choice still holds until the page is closed.
    }
  }

  private read(): Record<string, string[]> {
    try {
      const saved = JSON.parse(localStorage.getItem(STORAGE) ?? '{}');
      return saved && typeof saved === 'object' ? saved : {};
    } catch {
      return {};
    }
  }
}
