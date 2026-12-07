import {Injectable, signal} from '@angular/core';

/**
 * The cells the creator is pointing at in the rule editor (a Positions value, or the cells a formula names):
 * the small board on the Rules page lights them up.
 */
@Injectable({providedIn: 'root'})
export class BoardHighlightService {
  /** Cell ids to light up (empty = none). */
  readonly cells = signal<ReadonlySet<number>>(new Set());
  private owner: unknown = null;

  show(owner: unknown, cells: Set<number>) {
    this.owner = owner;
    const now = this.cells();
    if (now.size === cells.size && [...cells].every(c => now.has(c))) return;
    this.cells.set(cells);
  }

  /** Only the value that lit the cells turns them off (a field left after another one was entered doesn't). */
  hide(owner: unknown) {
    if (this.owner !== owner) return;
    this.owner = null;
    if (this.cells().size) this.cells.set(new Set());
  }
}
