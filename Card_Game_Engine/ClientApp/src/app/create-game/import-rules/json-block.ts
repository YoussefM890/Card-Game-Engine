// Pure (no Angular): also read by tools/ai-context-check.mjs.

/** Finds the last ```json code block in a chat message, or null if there is none. */
export function extractJsonBlock(message: string): string | null {
  // A ```brief block comes first in an AI reply: without it, its closing fence would be read as an opening one.
  // The same goes for a way to play's ```plan and ```commands blocks (v0.44).
  message = message.replace(/```(?:brief|plan|commands)[ \t]*\r?\n[\s\S]*?```/g, '');
  const blocks = [...message.matchAll(/```(?:json)?\s*\n([\s\S]*?)```/g)];
  for (let i = blocks.length - 1; i >= 0; i--) {
    const body = blocks[i][1].trim();
    if (body.startsWith('{')) return body;
  }
  return null;
}
