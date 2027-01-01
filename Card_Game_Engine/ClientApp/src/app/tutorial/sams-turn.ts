import {ME, SAM, State, Step} from './chapter';
import {isAwake} from './chapters/usable';
import {Course} from './course';
import {isHere} from './walk';

/** Sam thinks this long before he plays, shorter when he goes on, and looks again after this when nothing came of it (ms); so often he tries what doesn't work. */
const THINKS = 1300, GOES_ON = 800, ASKS_AGAIN = 3000, TRIES = 2;

type Move = NonNullable<ReturnType<NonNullable<Step['samMoves']>>>;
/** What he does: he presses one of his buttons, or moves a card by hand. */
export type Play = { button: number } | { move: Move };

/**
 * v0.63: Sam at the table: when he plays, and when he gives up because his button doesn't work (a wrong Usable, a rule that is gone).
 * As long as the game is busy nothing he can't do is a failure; and giving up is taken back when a new game begins, or when it works
 * again. It knows nothing of the page: the tutorial component asks it several times a second, and so do the tests, with a clock of
 * their own. (Mia plays the same way: `player` says whose turn this is.)
 */
export class SamsTurn {
  /** When his turn came, and how often it didn't work then. */
  private since = 0;
  private fails = 0;
  /** His button slept when he looked last. */
  private slept = false;
  private game: number | null = null;

  constructor(private readonly course: Course, readonly player = SAM) {}

  /** A step begins. */
  begins() {
    this.since = this.fails = 0;
    this.slept = false;
  }

  /** What he does now; null: nothing, or not yet. */
  takes(now: State, time: number): Play | null {
    const {table} = now, play = this.playOf(now);
    if (table.game !== this.game) {
      this.game = table.game;
      this.triesAgain();
    }
    if (!play) {
      this.since = 0;
      return null;
    }
    this.since ||= time + THINKS;
    if (table.busy) return null;
    // (he never presses a button that sleeps)
    const sleeps = 'button' in play && !isAwake(now, play.button, this.player);
    if (this.slept && !sleeps) {
      this.triesAgain();
      this.since = Math.min(this.since, time + GOES_ON);
    }
    this.slept = sleeps;
    if (time < this.since) return null;
    this.since = time + ASKS_AGAIN;
    if (!sleeps) return play;
    this.failed(now);
    return null;
  }

  /** It didn't work. (Not his fault when the game was over by then, or the cards began to move.) */
  failed(now: State) {
    if (!now.table.busy && ++this.fails >= TRIES) this.course.helpless = true;
  }

  worked(time: number) {
    this.triesAgain();
    if (this.since) this.since = time + GOES_ON;
  }

  private triesAgain() {
    this.fails = 0;
    this.course.helpless = false;
  }

  private playOf(now: State): Play | null {
    const {step} = this.course;
    if (!now.table.started || now.table.seat !== ME || !isHere(step, now)) return null;
    if (this.player !== SAM) {
      const button = step.miaPlays?.(now) ?? null;
      return button === null ? null : {button};
    }
    const button = step.samPlays?.(now) ?? null, move = button === null ? step.samMoves?.(now) : null;
    return button !== null ? {button} : move ? {move} : null;
  }
}
