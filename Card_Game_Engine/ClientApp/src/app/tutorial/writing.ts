/**
 * v0.63: how fast Sam writes what he says. The whole line is on the page from its first letter on, so nothing jumps and a screen
 * reader has it once and whole; what isn't written yet is only without a colour (writes.directive.ts).
 */
/** One letter (ms), and the longest line: nobody has to wait for him. */
const LETTER = 22, LONGEST = 2500;

export const writingTime = (text: string) => Math.min(LONGEST, LETTER * text.trim().length);

/** Where the new part of a line begins, after the line that stood there: what both begin with isn't said again. */
export const newFrom = (line: string, before: string) =>
  `${before} `.startsWith(`${line} `) ? line.length : before && line.startsWith(`${before} `) ? before.length + 1 : 0;

/** Called out, not written: it is there at once. */
export const isCall = (text: string) => /^hey\b/i.test(text.trim());

/** Where in the texts of a line the next letter comes: in which of them, and after how many of its letters. Null: all is written. */
export function nextLetter(texts: readonly string[], share: number): { text: number, at: number } | null {
  let left = Math.floor(share * texts.reduce((sum, text) => sum + text.length, 0));
  for (let text = 0; text < texts.length; text++) {
    if (left < texts[text].length) return {text, at: left};
    left -= texts[text].length;
  }
  return null;
}
