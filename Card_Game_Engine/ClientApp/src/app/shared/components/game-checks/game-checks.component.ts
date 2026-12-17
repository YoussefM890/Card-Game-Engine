import {Component, computed, input, output} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {CheckSeverityEnum, GameCheck} from "../../services/game-check.service";

/**
 * A compact list of game-checker findings: errors, warnings, then tips. v0.49, with `actions` (the builder's
 * Checks page): "Go to" on a finding that says where it is, "It's right" on a "made for you" warning and one
 * "Approve all (n)" above them.
 */
@Component({
  selector: 'app-game-checks',
  imports: [MatIcon],
  template: `
    @if (checks().length === 0) {
      <div class="check ok"><mat-icon>check_circle</mat-icon><span>No problems found.</span></div>
    }
    @if (actions() && approvable() > 1) {
      <div class="approve-all">
        <span>{{ approvable() }} things were made for you where their names were typed.</span>
        <button (click)="approveAll.emit()" class="check-btn strong" type="button">Approve all ({{ approvable() }})</button>
      </div>
    }
    @for (check of checks(); track $index) {
      <div class="check" [class.error]="check.severity === severities.Error"
           [class.warning]="check.severity === severities.Warning" [class.tip]="check.severity === severities.Tip">
        <mat-icon>{{ icon(check) }}</mat-icon>
        <span class="message">{{ check.message }}</span>
        @if (actions() && check.at) {
          <span class="check-actions">
            @if (check.fix === 'approve') {
              <button (click)="approve.emit(check.at)" class="check-btn" type="button"
                      title="It is what I meant: no longer marked made for you">It's right</button>
            }
            <button (click)="goTo.emit(check.at)" class="check-btn" type="button" title="Show it (Back comes here)">Go to</button>
          </span>
        }
      </div>
    }
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 4px; }
    .check { display: flex; align-items: flex-start; gap: 6px; font-size: 13px; line-height: 1.35; }
    .check mat-icon { font-size: 17px; width: 17px; height: 17px; flex-shrink: 0; margin-top: 1px; }
    .message { flex: 1; min-width: 0; }
    .error mat-icon { color: #e53935; }
    .warning mat-icon { color: #fb8c00; }
    .tip mat-icon, .ok mat-icon { color: #43a047; }
    .tip { opacity: 0.8; }
    .check-actions { display: inline-flex; flex-wrap: wrap; justify-content: flex-end; gap: 4px; flex: none; }
    .check-btn {
      min-height: 26px; padding: 2px 10px; border: 1px solid var(--border, #555); border-radius: 999px;
      background: transparent; color: var(--accent, inherit); font: inherit; font-size: 12px; cursor: pointer; white-space: nowrap;
    }
    .check-btn.strong { border-color: var(--accent, #f0c96a); }
    .approve-all {
      display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 6px 12px;
      margin-bottom: 6px; padding: 6px 10px; border: 1px dashed var(--accent, #f0c96a); border-radius: 10px; font-size: 13px;
    }
    @media (pointer: coarse) {
      .check-btn { min-height: 40px; padding: 4px 14px; }
    }
    /* A phone upright: the buttons go under the words */
    @media (max-width: 520px) {
      .check { flex-wrap: wrap; }
      .check-actions { width: 100%; padding-left: 23px; justify-content: flex-start; }
    }
  `],
})
export class GameChecksComponent {
  readonly checks = input<GameCheck[]>([]);
  /** v0.49: show Go to, It's right and Approve all (the builder's Checks page). */
  readonly actions = input(false);
  readonly goTo = output<string>();
  readonly approve = output<string>();
  readonly approveAll = output<void>();
  readonly severities = CheckSeverityEnum;

  /** The "made for you" warnings. */
  readonly approvable = computed(() => this.checks().filter(c => c.fix === 'approve').length);

  icon(check: GameCheck): string {
    return check.severity === CheckSeverityEnum.Error ? 'error'
      : check.severity === CheckSeverityEnum.Warning ? 'warning' : 'lightbulb';
  }
}
