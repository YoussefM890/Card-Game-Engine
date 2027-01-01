import {Component, computed, inject} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialogContent} from "@angular/material/dialog";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {GameChecksComponent} from "../../shared/components/game-checks/game-checks.component";
import {CheckSeverityEnum, GameCheck} from "../../shared/services/game-check.service";
import {NameUsesService} from "../../shared/services/name-uses.service";
import {MissingNameService} from "../../shared/services/missing-name.service";
import {HandedOutService} from "../../shared/places/handed-out.service";

/**
 * Shows the game checker's findings for the game being built. v0.49: a finding that says where it is has "Go to"
 * (the v0.48 jump: Back comes here), and a thing made for you is approved here, one by one or all at once.
 */
@Component({
  selector: 'app-game-checks-dialog',
  imports: [MatDialogContent, DialogHeaderComponent, GameChecksComponent],
  template: `
    <app-dialog-header icon="fact_check" title="Game Check"></app-dialog-header>
    <mat-dialog-content>
      <app-game-checks (approve)="approve($event)" (approveAll)="approve()" (goTo)="goTo($event)" [actions]="true"
                       (markSafe)="names.host?.markSafe($event.message, $event.safe)"
                       [checks]="checks()" [game]="names.host?.game()" [grouped]="true"></app-game-checks>
    </mat-dialog-content>
  `,
})
export class GameChecksDialogComponent {
  data = inject<{ checks: GameCheck[] }>(MAT_DIALOG_DATA);
  private uses = inject(NameUsesService);
  protected names = inject(MissingNameService);
  private handedOut = inject(HandedOutService);
  /** (In the tutorial the tips come after the mistakes.) */
  protected readonly checks = computed(() => this.handedOut.has('checks.tips') ? this.data.checks : this.data.checks.filter(check => check.severity !== CheckSeverityEnum.Tip));

  goTo(pointer: string) {
    this.uses.goTo$.next({pointer});
  }

  /** "It's right" (one place) or "Approve all" (none): the checks are asked again. */
  approve(pointer?: string) {
    this.names.host?.approveAt(pointer);
  }
}
