import {Component, computed, inject, input} from '@angular/core';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {MatIcon} from '@angular/material/icon';
import {NameUsesService} from '../../services/name-uses.service';

/**
 * "Used in 4" beside a variable, function, table, column, choice, player, side or button (v0.48). Opening it
 * lists each place in words; picking one goes there. A thing nothing uses says so, quietly.
 */
@Component({
  selector: 'app-used-in',
  imports: [MatMenu, MatMenuItem, MatMenuTrigger, MatIcon],
  template: `
    @if (places().length) {
      <button type="button" class="used-in" [matMenuTriggerFor]="menu" (click)="$event.stopPropagation()"
              [attr.aria-label]="label() + ': where'">
        <mat-icon>link</mat-icon>{{ label() }}
      </button>
      <mat-menu #menu="matMenu" class="used-in-menu" xPosition="before">
        <div class="used-in-head" (click)="$event.stopPropagation()">Where it is used (pick one to go there)</div>
        @for (place of places(); track place.pointer) {
          <button mat-menu-item type="button" (click)="uses.goTo(place, thing()?.at)">
            <mat-icon>arrow_forward</mat-icon><span>{{ place.where }}</span>
          </button>
        }
      </mat-menu>
    } @else if (known()) {
      <span class="used-in unused">not used</span>
    }
  `,
  styles: `
    :host { display: inline-flex; flex: 0 0 auto; }
    .used-in {
      display: inline-flex; align-items: center; gap: 3px; padding: 2px 8px; min-height: 24px;
      border: 1px solid var(--mat-sys-outline-variant, rgba(127, 127, 127, .4)); border-radius: 12px;
      background: transparent; color: inherit; font: inherit; font-size: 12px; line-height: 1.2; white-space: nowrap;
      cursor: pointer;
    }
    button.used-in:hover, button.used-in:focus-visible { background: rgba(127, 127, 127, .12); }
    /* Small to look at, a 40 px target to tap: the touch area reaches past the chip */
    button.used-in { position: relative; }
    @media (pointer: coarse) { button.used-in::before { content: ''; position: absolute; inset: -9px -4px; } }
    .used-in mat-icon { width: 14px; height: 14px; font-size: 14px; }
    .unused { opacity: .6; cursor: default; border-style: dashed; }
    .used-in-head { padding: 8px 16px 4px; font-size: 12px; opacity: .75; }
  `,
})
export class UsedInComponent {
  readonly uses = inject(NameUsesService);
  readonly kind = input.required<string>();
  /** The name it had when the page opened (a rename on the page is applied later). */
  readonly name = input<string | null | undefined>();
  readonly of = input<string | null | undefined>();
  readonly thingId = input<number | null | undefined>();

  readonly thing = computed(() =>
    this.uses.find({kind: this.kind(), name: this.name(), of: this.of(), id: this.thingId()}));
  readonly places = computed(() => this.thing()?.places ?? []);
  /** Known to the server (a thing added on the page and not applied yet is not). */
  readonly known = computed(() => !!this.thing());
  readonly label = computed(() => `used in ${this.places().length}`);
}
