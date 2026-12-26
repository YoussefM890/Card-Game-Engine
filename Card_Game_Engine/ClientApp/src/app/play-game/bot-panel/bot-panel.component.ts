import {Component, input, inject} from '@angular/core';
import {AsyncPipe} from "@angular/common";
import {FormsModule} from "@angular/forms";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {MatOption, MatSelect} from "@angular/material/select";
import {MatFormField, MatLabel, MatSuffix} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatTooltip} from "@angular/material/tooltip";
import {SignalRService} from "../../shared/services/signalr.service";
import {Game} from "../namespace/classes/game";
import {BotModeEnum, BotPanel, BotState} from "../namespace/classes/moves";
import {LevelChoiceComponent} from "../level-choice/level-choice.component";
import {Observable} from "rxjs";

/**
 * The room owner's bot panel: add bots to seats, choose how well each plays (v0.58), see what it means to do, and let
 * it act by itself after a delay (Auto), by approval (Manual) or not at all (Paused). The bots of a room stop after a
 * number of moves without any person, which the host sets here.
 */
@Component({
  selector: 'app-bot-panel',
  imports: [
    AsyncPipe, FormsModule, MatButton, MatIconButton, MatIcon, MatSelect, MatOption, MatFormField, MatLabel,
    MatInput, MatSuffix, MatTooltip, LevelChoiceComponent,
  ],
  templateUrl: './bot-panel.component.html',
  styleUrl: './bot-panel.component.scss'
})
export class BotPanelComponent {
  private signalr = inject(SignalRService);

  readonly game = input<Game | null>(null);

  readonly modes = BotModeEnum;
  readonly modeOptions = [
    {value: BotModeEnum.Manual, display: 'Manual', description: 'Acts only when you approve'},
    {value: BotModeEnum.Auto, display: 'Auto', description: 'Acts by itself after the delay'},
    {value: BotModeEnum.Paused, display: 'Paused', description: 'Does nothing'},
  ];
  readonly panel$: Observable<BotPanel | null>;

  /** The seat picked in "Add a bot". */
  seatToAdd: number | null = null;

  constructor() {
    this.panel$ = this.signalr.botPanel$;
  }

  /** Seats no bot plays yet (a person may sit there too: they then see the seat and the bot plays it). */
  get freeSeats(): { id: number, role: string }[] {
    const game = this.game();
    if (!game?.players) return [];
    const taken = new Set<number>(game.botPlayerIds ?? []);
    return game.players.filter(p => !taken.has(p.id));
  }

  addBot() {
    if (this.seatToAdd === null) return;
    this.signalr.addBot(this.seatToAdd);
    this.seatToAdd = null;
  }

  /** The bot whose mode and delay are open. */
  more: number | null = null;

  toggleMore(bot: BotState) {
    this.more = this.more === bot.playerId ? null : bot.playerId;
  }

  setLevel(bot: BotState, level: string) {
    this.signalr.setBotLevel(bot.playerId, level);
  }

  /** Some bot here is meant to think ahead (any level above the weakest). */
  thinks(panel: BotPanel): boolean {
    return panel.bots.some(b => b.level !== panel.levels[0]?.key);
  }

  says(bot: BotState, stopped: boolean): string {
    if (stopped && !bot.ready) return 'Waits for you';
    if (bot.thinking) return 'Is thinking…';
    if (bot.intention) return `Next: ${bot.intention}`;
    if (bot.ready) return 'Has chosen what to do';
    return bot.mode === BotModeEnum.Paused ? 'Paused' : 'Nothing to do (waits)';
  }

  goOn() {
    this.signalr.continueBots();
  }

  setLimit(value: string, panel: BotPanel) {
    const moves = Math.round(Number(value));
    this.signalr.setBotMoveLimit(moves >= 10 ? moves : panel.autoMoveCap);
  }

  setNever(never: boolean) {
    this.signalr.setBotMoveLimit(never ? null : 1000);
  }

  removeBot(bot: BotState) {
    this.signalr.removeBot(bot.playerId);
  }

  setMode(bot: BotState, mode: BotModeEnum) {
    this.signalr.setBotMode(bot.playerId, mode, bot.delaySeconds);
  }

  setDelay(bot: BotState, value: string) {
    const delay = Number(value);
    if (!isNaN(delay) && delay > 0) this.signalr.setBotMode(bot.playerId, bot.mode, delay);
  }

  /** Wheel or arrow key on the delay box: a step that fits the value (0.1 s under 1 s, up to 5 s steps above 15 s),
   *  shown at once and sent when the scrolling stops. */
  nudgeDelay(bot: BotState, input: HTMLInputElement, direction: 1 | -1, event: Event) {
    event.preventDefault();
    const current = Number(input.value) || bot.delaySeconds;
    // Going down from a boundary uses the smaller step, so 1 -> 0.9 and 5 -> 4.75.
    const at = direction > 0 ? current : current - 0.001;
    const step = at < 1 ? 0.1 : at < 5 ? 0.25 : at < 15 ? 1 : 5;
    const next = Math.min(60, Math.max(0.2, Math.round((current + direction * step) / step) * step));
    input.value = String(Math.round(next * 100) / 100);
    clearTimeout(this.delayTimers.get(bot.playerId));
    this.delayTimers.set(bot.playerId, setTimeout(() => this.setDelay(bot, input.value), 400));
  }

  private delayTimers = new Map<number, ReturnType<typeof setTimeout>>();

  approve(bot: BotState) {
    this.signalr.approveBotIntention(bot.playerId);
  }

  reroll() {
    this.signalr.rerollBotIntentions();
  }
}
