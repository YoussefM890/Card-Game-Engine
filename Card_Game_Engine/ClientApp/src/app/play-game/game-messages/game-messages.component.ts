import {Component, DestroyRef, NgZone, OnInit, inject} from '@angular/core';
import {takeUntilDestroyed} from "@angular/core/rxjs-interop";
import {MatIcon} from "@angular/material/icon";
import {MatButton, MatIconButton} from "@angular/material/button";
import {SignalRService} from "../../shared/services/signalr.service";
import {GameMessage, MessageStyleEnum} from "../../shared/models/classes/game-message";
import {AnimationClockService} from "../namespace/animation-clock.service";
import {SoundService} from "../../shared/services/sound.service";

/** How long a toast stays before fading away. */
const TOAST_MS = 4000;

/**
 * Shows the messages rules send to this player over the board: toasts (top right, fade by themselves), one
 * banner (top of the board, until replaced or closed) and one big title (centred, until closed).
 */
@Component({
  selector: 'app-game-messages',
  imports: [MatIcon, MatIconButton, MatButton],
  templateUrl: './game-messages.component.html',
  styleUrl: './game-messages.component.scss'
})
export class GameMessagesComponent implements OnInit {
  private signalrService = inject(SignalRService);
  private destroyRef = inject(DestroyRef);
  private zone = inject(NgZone);
  private clock = inject(AnimationClockService);
  private sound = inject(SoundService);

  toasts: GameMessage[] = [];
  banner: GameMessage | null = null;
  title: GameMessage | null = null;

  /** Messages whose step the board hasn't played yet. */
  private waiting: GameMessage[] = [];

  ngOnInit() {
    // SignalR callbacks can arrive outside Angular's zone; handle each message inside it so the view updates.
    this.signalrService.gameMessage$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(message => this.zone.run(() => this.receive(message)));
    // As the board's animation moves on, show the messages it has reached.
    this.clock.reachedStep$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(step => this.zone.run(() => this.release(step)));
  }

  private receive(message: GameMessage) {
    if ((message.step ?? 0) <= this.clock.reachedStep) this.show(message);
    else this.waiting.push(message);
  }

  private release(step: number) {
    const ready = this.waiting.filter(m => (m.step ?? 0) <= step);
    if (ready.length === 0) return;
    this.waiting = this.waiting.filter(m => !ready.includes(m));
    ready.forEach(m => this.show(m));
  }

  private show(message: GameMessage) {
    this.sound.play('message');
    switch (message.style) {
      case MessageStyleEnum.Title:
        this.title = message;
        break;
      case MessageStyleEnum.Banner:
        this.banner = message;
        break;
      default:
        this.toasts = [...this.toasts, message];
        setTimeout(() => this.toasts = this.toasts.filter(t => t !== message), TOAST_MS);
    }
  }

  closeBanner() {
    this.banner = null;
  }

  closeTitle() {
    this.title = null;
  }
}
