import {Component, Input} from '@angular/core';
import {MatIcon} from "@angular/material/icon";
import {CheckSeverityEnum, GameCheck} from "../../services/game-check.service";

/** A compact list of game-checker findings: errors, warnings, then tips. */
@Component({
  selector: 'app-game-checks',
  standalone: true,
  imports: [MatIcon],
  template: `
    @if (checks.length === 0) {
      <div class="check ok"><mat-icon>check_circle</mat-icon><span>No problems found.</span></div>
    }
    @for (check of checks; track $index) {
      <div class="check" [class.error]="check.severity === severities.Error"
           [class.warning]="check.severity === severities.Warning" [class.tip]="check.severity === severities.Tip">
        <mat-icon>{{ icon(check) }}</mat-icon>
        <span>{{ check.message }}</span>
      </div>
    }
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 4px; }
    .check { display: flex; align-items: flex-start; gap: 6px; font-size: 13px; line-height: 1.35; }
    .check mat-icon { font-size: 17px; width: 17px; height: 17px; flex-shrink: 0; margin-top: 1px; }
    .error mat-icon { color: #e53935; }
    .warning mat-icon { color: #fb8c00; }
    .tip mat-icon, .ok mat-icon { color: #43a047; }
    .tip { opacity: 0.8; }
  `],
})
export class GameChecksComponent {
  @Input() checks: GameCheck[] = [];
  readonly severities = CheckSeverityEnum;

  icon(check: GameCheck): string {
    return check.severity === CheckSeverityEnum.Error ? 'error'
      : check.severity === CheckSeverityEnum.Warning ? 'warning' : 'lightbulb';
  }
}
