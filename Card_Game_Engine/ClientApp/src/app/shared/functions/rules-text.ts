/** One line of a game's "How to play" text. */
export interface RulesLine {
  kind: 'head' | 'item' | 'line';
  text: string;
  /** An item under another item. */
  inner?: boolean;
}

/** The words the block may open with: the app writes its own title. */
const TITLE = /^[\s#*_>-]*how to play\b[\s*_:]*$/i;

/**
 * v0.54: a game's "How to play" text as the app shows it, written by the AI or by hand: a line, "- " or "1." for a
 * list, and a short heading ("**Your turn**", "# Your turn" or "Your turn:"). Bold words stay marked for
 * parseMessageText. Never HTML: the text of a game someone else made is shown to everyone who joins it.
 */
export function rulesLines(text: string | null | undefined): RulesLine[] {
  const lines = (text ?? '').split(/\r\n|\r|\n/);
  const first = lines.findIndex(l => l.trim());
  if (first >= 0 && TITLE.test(lines[first])) lines.splice(first, 1);
  return lines.filter(l => l.trim()).map(raw => {
    const line = raw.trim().replace(/`/g, '');
    const item = line.match(/^(?:[-*\u2022]|\d+[.)])\s+(.*)$/);
    if (item) return {kind: 'item', text: item[1], inner: /^(\t|\s{2,})/.test(raw)};
    const head = line.match(/^#{1,6}\s+(.*)$/)?.[1] ?? line.match(/^\*\*([^*]+)\*\*:?$/)?.[1]
      ?? (/^[^.!?]{1,32}:$/.test(line) ? line : null);
    if (head) return {kind: 'head', text: head.replace(/\*\*/g, '').replace(/:$/, '').trim()};
    return {kind: 'line', text: line};
  });
}
