import {Component, inject, input} from '@angular/core';
import {MissingNameService} from '../../services/missing-name.service';

/**
 * v0.49: "made for you" beside a thing the builder made at once for a missing name, until someone approves it
 * (changing it on its page, "It's right" here or on the Checks page). `approve`: with an "It's right" button
 * (in a list's one-line summary, which is a button itself, the chip alone).
 */
@Component({
  selector: 'app-made-for-you',
  template: `
    @if (shown()) {
      <span class="made-chip" title="Made for you where its name was typed: check it is what you meant">made for you</span>
      @if (approve()) {
        <button (click)="ok($event)" class="made-ok" type="button"
                title="It is what I meant: no longer marked made for you">It's right</button>
      }
    }
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      flex: none;
    }

    :host:empty {
      display: none;
    }

    .made-chip {
      padding: 1px 8px;
      border: 1px dashed var(--accent, #f0c96a);
      border-radius: 999px;
      color: var(--accent, #f0c96a);
      font-size: 11px;
      font-weight: 600;
      line-height: 18px;
      white-space: nowrap;
    }

    .made-ok {
      min-height: 28px;
      padding: 2px 10px;
      border: 1px solid var(--accent, #f0c96a);
      border-radius: 999px;
      background: transparent;
      color: var(--accent, #f0c96a);
      font: inherit;
      font-size: 12px;
      cursor: pointer;
      white-space: nowrap;
    }

    @media (pointer: coarse) {
      .made-ok {
        min-height: 40px;
        padding: 4px 14px;
      }
    }
  `,
})
export class MadeForYouComponent {
  private names = inject(MissingNameService);

  readonly kind = input.required<string>();
  /** The thing as its page holds it (its id or name finds it in the game). */
  readonly item = input<any>(null);
  /** A choice's variable, a column's table. */
  readonly of = input<string | null>(null);
  readonly approve = input(false);

  shown(): boolean {
    return this.names.isMadeForYou(this.kind(), this.item(), this.of());
  }

  ok(event: Event) {
    event.preventDefault();
    event.stopPropagation();
    this.names.approveThing(this.kind(), this.item(), this.of());
  }
}
