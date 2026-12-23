/**
 * Watches how fast the changes on the cards are drawn, and makes them lighter where a device can't keep up: first they
 * are drawn half as often, then only the amounts and the floating numbers are seen. What costs is how many effects play
 * together, not how many cards there are, so nobody sets this: a game looks its best wherever it runs.
 */
export type Pace = 'all' | 'half' | 'light';
const PACES: Pace[] = ['all', 'half', 'light'];

/** A picture that takes longer than this is late, and one that takes less has time to spare (in milliseconds). */
const LATE = 26, SPARE = 19;
/** This many pictures are looked at before anything changes: a single slow one happens to every device. */
const LATE_PICTURES = 10, SPARE_PICTURES = 120;
/** A really slow device doesn't have to wait for all of them: a few that took this long together say enough. */
const LATE_AT_LEAST = 3, LATE_TIME = 400;
/** One picture that took longer than this isn't slow drawing: the tab was hidden, or a game was loading. Two in a row are. */
const AWAY = 250;
/** A browser that saves power draws 30 pictures a second at best: slower than this is the device itself, and lighter is right. */
const SAVING_POWER = 45, SURE_PICTURES = 30;

export class SpeedWatch {
  private at = 0;
  private usual = 0;
  private seen = 0;
  private time = 0;
  private away = false;
  private spare = 0;
  /** How long there must be time to spare before more is drawn again: twice as long each time that was too much after all. */
  private patience = 1;
  private triedMore = false;
  /** How long a picture took when it was first made lighter. */
  private before = 0;
  /** Making it lighter didn't help: a browser that saves power draws 30 pictures a second whatever there is to draw. */
  private useless = false;

  get pace(): Pace {
    return PACES[this.at];
  }

  /** Something starts to play after a rest. */
  start() {
    this.usual = 0;
    this.seen = 0;
    this.time = 0;
  }

  /** A picture was drawn, this long after the one before it (drawn half as often: for each of the two there could have been). */
  picture(ms: number) {
    if (this.useless) return;
    const before = this.away;
    this.away = ms > AWAY;
    if (this.away && !before) return;
    // One slow picture (a hand is dealt, the board is drawn anew) hardly counts; a row of them does
    this.usual = this.seen ? this.usual + (Math.min(ms, this.usual * 3) - this.usual) * 0.2 : ms;
    this.seen++;
    this.time += ms;
    if (this.seen < LATE_PICTURES && (this.seen < LATE_AT_LEAST || this.time < LATE_TIME)) return;
    if (this.usual > LATE) this.lighter(); else if (this.at && this.usual < SPARE && ++this.spare >= SPARE_PICTURES * this.patience) this.go(-1);
  }

  private lighter() {
    if (this.at === PACES.length - 1) {
      if (this.before > SAVING_POWER || this.seen < SURE_PICTURES || this.usual <= this.before * 0.85) return;
      this.useless = true;
      this.at = 0;
      return;
    }
    if (!this.at) this.before = this.usual;
    if (this.triedMore) this.patience = Math.min(16, this.patience * 2);
    this.go(1);
  }

  private go(by: number) {
    this.at += by;
    this.triedMore = by < 0;
    this.spare = 0;
    this.start();
  }
}
