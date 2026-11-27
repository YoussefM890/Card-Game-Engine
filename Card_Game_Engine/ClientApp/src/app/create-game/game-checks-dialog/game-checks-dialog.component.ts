import {Component, Inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogContent} from "@angular/material/dialog";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {GameChecksComponent} from "../../shared/components/game-checks/game-checks.component";
import {GameCheck} from "../../shared/services/game-check.service";

/** Shows the game checker's findings for the game being built. */
@Component({
  selector: 'app-game-checks-dialog',
  standalone: true,
  imports: [MatDialogContent, DialogHeaderComponent, GameChecksComponent],
  template: `
    <app-dialog-header icon="fact_check" title="Game Check"></app-dialog-header>
    <mat-dialog-content>
      <app-game-checks [checks]="data.checks"></app-game-checks>
    </mat-dialog-content>
  `,
})
export class GameChecksDialogComponent {
  constructor(@Inject(MAT_DIALOG_DATA) public data: { checks: GameCheck[] }) {
  }
}
