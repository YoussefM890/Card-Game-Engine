/** What can be wrong with an answer, by the word the server keeps (AnswerThumbs.Reasons). */
export const REASONS: { id: string, name: string }[] = [
  {id: 'wrong', name: 'Wrong'},
  {id: 'misunderstood', name: 'Didn\'t understand me'},
  {id: 'notfound', name: 'Couldn\'t find it'},
];

/** Letters of a note, as the server takes it (AnswerThumbs.LongestNote). */
export const LONGEST_NOTE = 1000;

/** Whether an answer helped (null: nobody says so), and why it didn't. */
export interface Thumb {
  up: boolean | null;
  reasons: string[];
  note: string;
}

/** Tells the server. Null: it is kept; otherwise why it isn't. */
export type TellThumb = (thumb: Thumb & { chat: number, answer: number }) => Promise<string | null>;

const none = (up: boolean | null = null): Thumb => ({up, reasons: [], note: ''});

/**
 * v0.63: an answer of the AI that the server has saved, and the thumb somebody gives it. It lives with the answer, not with what draws
 * it, so it stands as it was left when the chat is opened again (after playing the game, for example).
 */
export class KeptAnswer {
  /** As it is shown: at once, before the server has it. */
  now = none();
  /** What the server has. */
  private kept = none();
  /** The reasons and the note as they are being written. */
  draft = {reasons: [] as string[], note: ''};
  /** The reasons and the note are open. */
  open = false;
  /** The reasons and the note are on their way. */
  sending = false;
  /** Why the last thing pressed isn't kept. */
  problem: string | null = null;
  private last: Promise<unknown> = Promise.resolve();

  /** @param chat The random number of the chat. @param answer The number the server gave this answer: only this page has it. */
  constructor(readonly chat: number, readonly answer: number) {}

  /** A thumb is pressed. Pressed again it is taken back. Down opens the reasons, and counts without them. */
  press(up: boolean, tell: TellThumb): Promise<boolean> {
    const thumb = none(this.now.up === up ? null : up);
    this.open = thumb.up === false;
    return this.say(thumb, tell);
  }

  pick(reason: string) {
    const {reasons} = this.draft;
    this.draft.reasons = reasons.includes(reason) ? reasons.filter(r => r !== reason) : [...reasons, reason];
  }

  /** Something is picked or written that the server doesn't have. */
  get isNew(): boolean {
    return this.draft.note.trim() !== this.now.note || this.draft.reasons.length !== this.now.reasons.length || this.draft.reasons.some(r => !this.now.reasons.includes(r));
  }

  /** Something was said besides the thumb. */
  get saysWhy(): boolean {
    return !!this.now.note || !!this.now.reasons.length;
  }

  async send(tell: TellThumb): Promise<boolean> {
    this.sending = true;
    const sent = await this.say({up: false, reasons: this.draft.reasons, note: this.draft.note.trim()}, tell);
    this.sending = false;
    if (sent) this.open = false;
    return sent;
  }

  /** One after the other, so the last thing pressed is what stays. What didn't arrive is shown as it was before. */
  private say(thumb: Thumb, tell: TellThumb): Promise<boolean> {
    this.now = thumb;
    this.problem = null;
    const sent = this.last.then(async () => {
      if (this.now !== thumb) return false; // (something else was pressed meanwhile)
      const why = await tell({chat: this.chat, answer: this.answer, ...thumb});
      if (why === null) this.kept = thumb;
      else if (this.now === thumb) {
        this.now = this.kept;
        this.problem = why;
        this.open &&= this.kept.up === false;
      }
      return why === null;
    });
    this.last = sent;
    return sent;
  }
}
