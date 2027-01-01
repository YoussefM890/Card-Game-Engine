import {Component, inject, input, output} from '@angular/core';
import {FormControl, FormGroup} from '@angular/forms';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {SignalRService} from '../../shared/services/signalr.service';
import {cellText} from '../../create-game/namespace/classes/game-table';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {GoToNameDirective} from '../../shared/directives/go-to-name.directive';
import {NamedThing} from '../../shared/services/game-variants.service';
import {MissingNameService} from '../../shared/services/missing-name.service';
import {BuilderFeaturesService} from '../../create-game/features/builder-features.service';

/** The value of the list's last row, "+ New table…" (never a table's name: names can't hold this character). */
const NEW_TABLE = '\u0001new-table';

/**
 * "For each row of <table>" (v0.45) on a rule, a step, a player action, a permission line or a test: written once,
 * run once per row of the table. Shows nothing while the game has no table or "Repeating in rules" is off (and the part
 * names none).
 * Give it the part's form (`group`: it keeps the part's "each" control) or the name itself (`value`).
 */
@Component({
  selector: 'app-each-row',
  imports: [MatIcon, MatTooltip, GoToNameDirective],
  template: `
    @if (note()) {
      @if (current) {
        <p class="each-note">
          <mat-icon>table_rows</mat-icon>
          @if (rows.length) {
            <span>Written once, this runs <strong>{{ rows.length }} times</strong>, once for each row of {{ current }}:
              <strong>{{ rows.join(', ') }}</strong>.
              {{ rowName }}. and a column's name, like <code>{{ rowName }}.{{ sample }}</code>, means that row's {{ sample }}.</span>
          } @else if (known) {
            <span>The table {{ current }} has no rows yet, so this never runs.</span>
          } @else {
            <span>There is no table named {{ current }}, so this never runs.</span>
          }
        </p>
      }
    } @else if (names.length && features.isOn('repeat') || current || bare()) {
      <label [class.on]="!!current" [class.quiet]="quiet() && !current" class="each-row" [appGoToName]="tableThing"
             matTooltip="Repeat this for every row of a table. Written once, it works as if you had written it once per row (once per seat), each time with that row's hand, spot and so on.">
        <mat-icon>table_rows</mat-icon>
        <select (change)="choose($any($event.target))" aria-label="For each row of a table">
          <option [selected]="!current" value="">{{ once() }}</option>
          @for (name of names; track name) {
            <option [selected]="same(name)" [value]="name">{{ bare() ? '' : 'For each row of ' }}{{ name }}{{ count(name) ? ' (' + count(name) + (bare() ? ' rows)' : ' times)') : '' }}</option>
          }
          @if (current && !known) {
            <option [value]="current" selected>{{ bare() ? '' : 'For each row of ' }}{{ current }} (no such table)</option>
          }
          <option [value]="newTable">+ New table…</option>
        </select>
        @if (tableThing; as thing) {
          <!-- Go to the table (a middle click or Ctrl+click on the box too); Back returns here -->
          <button (click)="goTo($event, thing)" [attr.aria-label]="'Go to the table ' + thing.name"
                  [matTooltip]="'Go to the table ' + thing.name + ' (or a middle click / Ctrl+click on the box)'"
                  class="each-go" type="button"><mat-icon>north_east</mat-icon></button>
        }
      </label>
    }
  `,
  styles: `
    :host {
      display: contents;
    }

    .each-note {
      display: flex;
      align-items: flex-start;
      gap: 6px;
      margin: 6px 0 2px;
      padding: 6px 10px;
      border-left: 2px solid var(--accent);
      color: var(--text-muted);
      font-size: 13px;

      mat-icon {
        flex: none;
        width: 16px;
        height: 16px;
        margin-top: 2px;
        color: var(--accent);
        font-size: 16px;
      }

      strong, code {
        color: var(--text);
      }
    }

    .each-go {
      display: inline-grid;
      place-items: center;
      width: 22px;
      height: 22px;
      padding: 0;
      border: 0;
      border-radius: 4px;
      background: transparent;
      color: inherit;
      cursor: pointer;

      &:hover, &:focus-visible { background: rgba(127, 127, 127, .15); }

      mat-icon { width: 14px; height: 14px; font-size: 14px; }
    }

    @media (pointer: coarse) {
      .each-go { width: 32px; height: 32px; }
    }

    .each-row {
      display: inline-flex;
      align-items: center;
      gap: 2px;
      flex: none;
      max-width: 100%;
      padding: 0 2px 0 6px;
      border: 1px solid var(--border);
      border-radius: var(--radius-sm, 6px);
      color: var(--text-muted);
      font-size: 12px;

      mat-icon {
        flex: none;
        width: 16px;
        height: 16px;
        font-size: 16px;
      }

      select {
        min-width: 0;
        padding: 2px 0;
        border: 0;
        background: transparent;
        color: inherit;
        font: inherit;
        cursor: pointer;
        outline: none;
      }

      option {
        background: var(--surface-1, #222);
        color: var(--text);
      }

      &.on {
        border-color: var(--accent);
        color: var(--accent);
      }

      // Not used here and little room: only the picture shows, and tapping it opens the list
      &.quiet {
        position: relative;
        padding: 3px 5px;

        select {
          position: absolute;
          inset: 0;
          width: 100%;
          opacity: 0;
        }
      }
    }
  `,
})
export class EachRowComponent {
  private signalr = inject(SignalRService);
  private uses = inject(NameUsesService);
  private missingNames = inject(MissingNameService);
  readonly features = inject(BuilderFeaturesService);
  readonly newTable = NEW_TABLE;

  /**
   * A table picked, or v0.49's "+ New table…": the small form (as for a name typed in a formula), and the new
   * table is picked once it is made.
   */
  choose(select: HTMLSelectElement) {
    if (select.value !== NEW_TABLE) {
      this.pick(select.value);
      return;
    }
    select.value = this.known ? this.names.find(n => this.same(n)) ?? '' : this.current;
    this.missingNames.openNew('table', select.closest('label') ?? select, {}, created => this.pick(created.item.name));
  }

  /** The chosen table as the game knows it (v0.48): where its ↗ and a middle click go. */
  get tableThing(): NamedThing | undefined {
    return this.current && this.known ? this.uses.find({kind: 'table', name: this.current}) : undefined;
  }

  goTo(event: Event, thing: NamedThing) {
    event.preventDefault();
    event.stopPropagation();
    const from = (event.target as HTMLElement).closest('[data-focus]')?.getAttribute('data-focus') ?? undefined;
    this.uses.goToDefinition(thing, from?.startsWith('/') ? from : undefined);
  }

  /** The part's form: its "each" control is made, set and removed here. */
  readonly group = input<FormGroup | null>(null);
  /** Without a form: the table's name, and what to do when another is chosen. */
  readonly value = input<string | null | undefined>(undefined);
  readonly valueChange = output<string | undefined>();
  /** Little room (a folded rule, a step, a test): while no table is chosen only the picture shows. */
  readonly quiet = input(false);
  /** What the first choice says: the part is not run for each row. */
  readonly once = input('Runs once');

  /** Instead of the choice, say in words what the chosen table makes of this part (nothing while none is chosen). */
  readonly note = input(false);
  /**
   * v0.52, a "for each row" block's head, which says "For each row of" itself: the choice lists the tables by name
   * only, and shows even while the game has no table (it offers + New table…).
   */
  readonly bare = input(false);

  private get tables(): any[] {
    const tables = this.signalr.createGameForm?.get('tables')?.value;
    return Array.isArray(tables) ? tables : [];
  }

  /** The names of the game's tables. */
  get names(): string[] {
    return this.tables.map((t: any) => String(t?.name ?? '').trim()).filter(n => n);
  }

  private table(name: string): any {
    return this.tables.find((t: any) => String(t?.name ?? '').trim().toLowerCase() === name.trim().toLowerCase());
  }

  count(name: string): number {
    return this.table(name)?.rows?.length ?? 0;
  }

  /** The chosen table's rows as people call them: their key, else "row 2". */
  get rows(): string[] {
    const table = this.table(this.current);
    const key = String(table?.key ?? '').trim().toLowerCase();
    return (table?.rows ?? []).map((row: any, i: number) => {
      const found = key ? Object.keys(row ?? {}).find(k => k.trim().toLowerCase() === key) : undefined;
      const value = found === undefined ? '' : cellText(row[found]);
      return value || `row ${i + 1}`;
    });
  }

  /** A column of the chosen table to show as an example (not its key). */
  get sample(): string {
    const table = this.table(this.current);
    const key = String(table?.key ?? '').trim().toLowerCase();
    const columns: string[] = (table?.columns ?? []).map((c: any) => String(c?.name ?? '').trim()).filter((n: string) => n);
    return columns.find(n => n.toLowerCase() !== key) ?? columns[0] ?? 'Hand';
  }

  /** v0.53: what the part calls its row ("as"), "row" when it names none, so the note shows the name in use. */
  get rowName(): string {
    const named = this.group()?.get('as')?.value;
    return typeof named === 'string' && named.trim() ? named.trim() : 'row';
  }

  get current(): string {
    const group = this.group();
    const value = group ? group.get('each')?.value : this.value();
    return typeof value === 'string' ? value.trim() : '';
  }

  same(name: string): boolean {
    return name.toLowerCase() === this.current.toLowerCase();
  }

  get known(): boolean {
    return this.names.some(name => this.same(name));
  }

  pick(name: string) {
    const group = this.group();
    if (group) {
      if (!name) group.removeControl('each');
      else if (group.get('each')) group.get('each')!.setValue(name);
      else group.addControl('each', new FormControl(name));
      group.markAsDirty();
    }
    this.valueChange.emit(name || undefined);
  }
}
