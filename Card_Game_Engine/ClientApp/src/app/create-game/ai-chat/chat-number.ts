/**
 * v0.62: the number a chat with the AI is saved under, when the owner of the app has chats saved: a random one for each new chat, which
 * says nothing else. It counts only when the page has said that the chat is saved since before its first message: once that wasn't so
 * (it was switched off for a while, or the chat began with "Use your own AI"), nothing of this chat is saved any more.
 */
export class ChatNumber {
  private id = 0;
  private noted = false;

  /** A new chat. */
  anew() {
    [this.id, this.noted] = [0, false];
  }

  /** Whether this chat is saved, now or when it begins: as long as this is so, the page says it. */
  saves(on: boolean): boolean {
    return on && (this.id === 0 || this.noted);
  }

  /** The switch stands so now, or this message goes elsewhere. */
  sees(on: boolean) {
    if (!on) this.noted = false;
  }

  /** A message goes out: the chat has begun. */
  begins(on: boolean): { id: number, noted: boolean } {
    if (this.id === 0) [this.id, this.noted] = [randomNumber(), on];
    this.sees(on);
    return {id: this.id, noted: this.noted};
  }

  /** The number of the saved chat; null when there is none. */
  get saved(): number | null {
    return this.id && this.noted ? this.id : null;
  }
}

/** Between 1 and 2^53. */
function randomNumber(): number {
  const [high, low] = crypto.getRandomValues(new Uint32Array(2));
  return (high & 0x1fffff) * 2 ** 32 + low || 1;
}
