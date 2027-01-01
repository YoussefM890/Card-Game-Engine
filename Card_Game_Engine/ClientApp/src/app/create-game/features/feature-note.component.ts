import {Component, inject} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {BuilderFeaturesService} from './builder-features.service';

/** v0.63: over the page a feature was just switched on for: what it is and where to find it. It goes with the page, or closed. */
@Component({
  selector: 'app-feature-note',
  imports: [MatIcon],
  template: `
    @if (features.shown(); as shown) {
      @if (shown.isNew) {
        @let feature = shown.feature;
      <div [attr.data-guide]="'features.' + feature.name" class="note" role="status">
        <mat-icon aria-hidden="true">{{ feature.icon }}</mat-icon>
        <p><b>{{ feature.name }}: switched on.</b> {{ feature.how }}</p>
        <button (click)="features.shown.set(null)" aria-label="Close this note" type="button"><mat-icon>close</mat-icon></button>
      </div>
      }
    }
  `,
  styles: `
    .note {
      display: flex; align-items: flex-start; gap: 10px; max-width: 900px; margin-bottom: 14px; padding: 10px 8px 10px 14px;
      border: 1px solid var(--accent); border-radius: var(--radius-md); background: var(--accent-soft);
    }
    .note > mat-icon { flex: none; margin-top: 4px; color: var(--accent); }
    p { flex: 1; min-width: 0; margin: 0; padding-top: 5px; line-height: 1.45; }
    button {
      display: grid; place-items: center; flex: none; width: 32px; height: 32px; padding: 0; border: 0; border-radius: 50%;
      background: transparent; color: inherit; cursor: pointer;
    }
    button:hover, button:focus-visible { background: var(--surface-2); }
    @media (pointer: coarse) { button { width: 40px; height: 40px; } }
  `,
})
export class FeatureNoteComponent {
  readonly features = inject(BuilderFeaturesService);
}
