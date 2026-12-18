import {Injectable, signal} from '@angular/core';

/**
 * The cells the creator is pointing at in the rule editor (a Positions value, or the cells a formula names):
 * the small board on the Rules page lights them up.
 */
@Injectable({providedIn: 'root'})
export class BoardHighlightService {
  /** Cell ids to light up (empty = none). */
  readonly cells = signal<ReadonlySet<number>>(new Set());
  /** v0.50: the table columns the value reads (columnKey), lit in the tables under the board. */
  readonly columns = signal<ReadonlySet<string>>(new Set());
  /** v0.50: the "For each row of" table of the part being written (marked "this part's rows" under the board). */
  readonly partTable = signal<string | null>(null);
  private owner: unknown = null;

  show(owner: unknown, cells: Set<number>, columns: Set<string> = new Set(), partTable: string | null = null) {
    this.owner = owner;
    if (this.partTable() !== partTable) this.partTable.set(partTable);
    const lit = this.columns();
    if (lit.size !== columns.size || [...columns].some(c => !lit.has(c))) this.columns.set(columns);
    const now = this.cells();
    if (now.size === cells.size && [...cells].every(c => now.has(c))) return;
    this.cells.set(cells);
  }

  /** Only the value that lit the cells turns them off (a field left after another one was entered doesn't). */
  hide(owner: unknown) {
    if (this.owner !== owner) return;
    this.owner = null;
    if (this.cells().size) this.cells.set(new Set());
    if (this.columns().size) this.columns.set(new Set());
    if (this.partTable() !== null) this.partTable.set(null);
  }
}
