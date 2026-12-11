/** One piece of a message line: plain, or bold (written between two pairs of stars). */
export interface TextPart {
  text: string;
  bold: boolean;
}

/** A line is a list of parts. */
export type TextLine = TextPart[];

/**
 * The little formatting every message style understands (v0.42), and nothing else (never HTML):
 * a new line starts a new line (so do the two characters backslash and n, as typed in the builder's field),
 * and words between two pairs of stars are bold. A star pair that is not closed stays as typed.
 */
export function parseMessageText(text: string | null | undefined): TextLine[] {
  if (!text) return [];
  return text.split(/\r\n|\r|\n|\\n/).map(line => {
    const parts: TextPart[] = [];
    let last = 0;
    for (const m of line.matchAll(/\*\*(.+?)\*\*/g)) {
      if (m.index > last) parts.push({text: line.slice(last, m.index), bold: false});
      parts.push({text: m[1], bold: true});
      last = m.index + m[0].length;
    }
    if (last < line.length || parts.length === 0) parts.push({text: line.slice(last), bold: false});
    return parts;
  });
}

/** The text without its marks (for lengths and labels). */
export function plainMessageText(text: string | null | undefined): string {
  return parseMessageText(text).map(line => line.map(p => p.text).join('')).join('\n');
}
