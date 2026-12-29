import {Component, computed, inject, input} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {LibraryGame, LibraryService} from "../../services/library.service";

/** v0.61: which version of the app a Library game was last changed in, and whether it still works with this one (the server tried). */
@Component({
  selector: 'app-library-state',
  imports: [MatIcon],
  template: `
    @if (game().updated) {
      <span class="made" [title]="'Last updated in version ' + game().updated + (works() ? '. Works with this version of the app.' : '')">
        v{{ game().updated }}@if (works()) { <mat-icon aria-label="works with this version">check</mat-icon> }
      </span>
    }
    @if (problem(); as why) {
      <span class="broken" [title]="why"><mat-icon aria-hidden="true">warning_amber</mat-icon>May not work any more</span>
    }
  `,
  styles: `
    :host {
      display: contents;
    }

    span {
      display: inline-flex;
      align-items: center;
      gap: 3px;
      white-space: nowrap;
    }

    mat-icon {
      width: 14px;
      height: 14px;
      font-size: 14px;
    }

    .made mat-icon {
      color: var(--success);
    }

    .broken {
      font-weight: 600;
      color: var(--warning);
    }
  `,
})
export class LibraryStateComponent {
  readonly game = input.required<LibraryGame>();

  private readonly library = inject(LibraryService);
  readonly problem = computed(() => this.library.problems()?.[this.game().id] ?? '');
  readonly works = computed(() => this.library.problems() !== null && !this.problem());
}
