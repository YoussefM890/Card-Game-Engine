import {Injectable, signal} from '@angular/core';
import {BehaviorSubject} from 'rxjs';

/** Shown as "everything has played": nothing on the board is still catching up. */
export const ALL_STEPS = Number.MAX_SAFE_INTEGER;

/**
 * How far the board's animation has got, as the engine's step number (every action a rule runs is one step).
 * Things that belong to a step, such as the messages rules send, wait until the board reaches it, so a
 * "Player 1 wins the battle" toast appears after both cards were shown, not before.
 */
@Injectable({providedIn: 'root'})
export class AnimationClockService {
  private readonly reached = new BehaviorSubject<number>(ALL_STEPS);

  /** The last step the board has fully played (ALL_STEPS when nothing is animating). */
  readonly reachedStep$ = this.reached.asObservable();

  /**
   * v0.56: whether anything still moves on the table: an update being played, or a card that left on a tap and waits for the
   * server. The one place to ask (a turn's clock stands still meanwhile).
   */
  readonly moving = signal(false);

  get reachedStep(): number {
    return this.reached.value;
  }

  set(step: number) {
    if (step !== this.reached.value) this.reached.next(step);
  }
}
