import {Component, computed, inject} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {SignalRService} from "../../shared/services/signalr.service";
import {LevelChoiceComponent} from "../level-choice/level-choice.component";

/**
 * v0.58, the host's settings for the lobby's seats: whether players choose their own (the game's setting to begin with; the
 * host has the last word), and how well the bots play (all of them; each by itself at its seat).
 */
@Component({
  selector: 'app-seat-settings',
  imports: [LevelChoiceComponent],
  template: `
    <label class="seats-open">
      <span class="seats-open-text">
        <span class="seats-open-name">Players may choose their own seat</span>
        <span class="seats-open-note">Also a seat that a bot has</span>
      </span>
      <input #box (change)="setOpen(box.checked)" [checked]="open()" role="switch" type="checkbox">
      <span aria-hidden="true" class="switch"></span>
    </label>
    @if (panel(); as panel) {
      <div class="bots-play">
        <span>{{ differ() ? 'Set all bots to' : 'Bots play' }}</span>
        <app-level-choice (picked)="setLevel($event)" [levels]="panel.levels" [value]="differ() ? null : panel.newLevel" label="How well all bots play"></app-level-choice>
      </div>
    }
  `,
  styleUrl: './seat-settings.component.scss',
})
export class SeatSettingsComponent {
  private signalr = inject(SignalRService);
  private room = toSignal(this.signalr.roomState$, {initialValue: null});
  /** The levels bots can have and the one new bots get. */
  protected readonly panel = toSignal(this.signalr.botPanel$, {initialValue: null});
  protected readonly open = computed(() => !!this.room()?.seatsOpen);

  /** Some bot has a level of its own. */
  protected readonly differ = computed(() => !!this.panel()?.bots.some(bot => bot.level !== this.panel()!.newLevel));

  /** Every bot at the table, and the ones still to come. */
  setLevel(level: string) {
    this.signalr.setBotLevel(null, level);
  }

  setOpen(open: boolean) {
    this.signalr.setSeatsOpen(open);
  }
}
