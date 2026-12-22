// Pure (no Angular): also read by tools/ai-context-check.mjs.

/** One fenced code block of a chat message: its language ("" when none), what it holds, and whether it was closed. */
export interface FencedBlock {
  lang: string;
  body: string;
  closed: boolean;
}

/**
 * The fenced code blocks of a message, read line by line as Markdown does: a fence line with a language
 * (```json, ```plan) always opens a block, and only a bare ``` closes one (or a line that ends with ```, as in
 * `}````). v0.46: an AI that broke a ```json block off and wrote it again further down left an open block; the
 * old pattern paired its fence with the next one and took the broken part (Opus, Old Maid "Offer" round 8).
 */
export function fencedBlocks(message: string): FencedBlock[] {
  const blocks: FencedBlock[] = [];
  let open: { lang: string; lines: string[] } | null = null;
  const close = (closed: boolean) => {
    blocks.push({lang: open!.lang, body: open!.lines.join('\n'), closed});
    open = null;
  };
  for (const line of message.split(/\r?\n/)) {
    const text = line.trim();
    const opener = /^```([A-Za-z][\w-]*)?\s*$/.exec(text);
    if (!open) {
      // (an AI also opens one at the end of a sentence: "Here it is: ```json")
      const late = opener ?? /```([A-Za-z][\w-]*)$/.exec(text);
      if (late) open = {lang: (late[1] ?? '').toLowerCase(), lines: []};
      continue;
    }
    if (opener?.[1]) {
      // A new block starts while one is still open: the open one was broken off
      close(false);
      open = {lang: opener[1].toLowerCase(), lines: []};
    } else if (/^```(?:$|\S*\s)/.test(text)) {
      close(true); // (also with words behind it on the same line)
    } else if (text.endsWith('```')) {
      open.lines.push(line.slice(0, line.lastIndexOf('```')));
      close(true);
    } else {
      open.lines.push(line);
    }
  }
  if (open) close(false);
  return blocks;
}

/** Finds the last ```json code block in a chat message, or null if there is none. */
export function extractJsonBlock(message: string): string | null {
  // A ```brief, ```plan or ```commands block is never the JSON, and a block broken off before its closing fence
  // is not one either.
  const blocks = fencedBlocks(message);
  for (let i = blocks.length - 1; i >= 0; i--) {
    const block = blocks[i];
    if (!block.closed || (block.lang !== '' && block.lang !== 'json')) continue;
    const body = block.body.trim();
    if (body.startsWith('{')) return body;
  }
  return null;
}
