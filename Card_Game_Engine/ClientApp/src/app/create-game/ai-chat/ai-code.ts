/*
 * v0.54: Create with AI writes code. The engine reads it into the same game file the builder makes, so nothing else
 * changes for the person. Chosen over JSON on 2026-12-22 because it is faster and shorter on every model tried.
 * An answer in JSON is still read; asking for JSON stays possible as the way back.
 */
import {pythonBlock} from "./ai-way";

export type AiFormat = 'json' | 'code';

let chosen: () => AiFormat = () => 'code';

/** What the AI is asked to write. */
export function aiFormat(): AiFormat {
  return chosen();
}

/** Another way to choose the form (a switch for testing). */
export function chooseFormat(how: () => AiFormat) {
  chosen = how;
}

/** The replies asked for in code (an answer is read as code only when it was asked for in code). */
const codeReplies = new WeakSet<object>();

export function markCode(reply: object) {
  codeReplies.add(reply);
}

/** The AI was asked for code and wrote its game in JSON anyway: it is read as JSON. */
export function unmarkCode(reply: object) {
  codeReplies.delete(reply);
}

export function isCodeReply(reply: object): boolean {
  return codeReplies.has(reply);
}

/** The code of a finished reply asked for in code (null: none, not a code reply, or one that stopped halfway). */
export function codeOf(reply: { content: string, streaming?: boolean, error?: string, cut?: string }): string | null {
  return isCodeReply(reply) && !reply.streaming && !reply.error && !reply.cut ? pythonBlock(reply.content) : null;
}

/** A brand-new game written in code, as the engine read it (the game file as JSON), by reply. */
export const codeGames = new WeakMap<object, string>();
