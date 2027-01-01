import {holdsGame, hasPersonBlock, withoutBrief, wordsForPerson} from '../../create-game/ai-chat/ai-context';
import {plainQuestions, questionsIn, questionsText} from '../../create-game/ai-chat/ai-questions';
import {REASONS} from '../../shared/components/answer-thumbs/kept-answer';

/** v0.62: an answer of the AI as its reader in the owner's list sees it: what the person was shown, in words. */
export interface ReadAnswer {
  /** Its words (empty: it only wrote a game, or something for the app). */
  words: string;
  /** The game it holds, as it wrote it. */
  game: string | null;
}

/** Every block with what it is called. */
const BLOCKS = /```(\w*)[ \t]*\r?\n([\s\S]*?)(?:```|$)/g;

/** @param game Whether the server took it for one with a game (a step before the build only talks about it). */
export function readAnswer(reply: string, game: boolean): ReadAnswer {
  const questions = questionsIn(reply);
  const blocks = game ? [...reply.matchAll(BLOCKS)].filter(m => ['', 'json', 'py', 'python'].includes(m[1])).map(m => m[2].trim()).filter(Boolean) : [];
  const words = questions ? questionsText(questions) : plainQuestions(reply)
    ?? (hasPersonBlock(reply) || holdsGame(reply) ? wordsForPerson(reply, ['say', 'settled'], false)
      : withoutBrief(reply).replace(/```[\s\S]*?(```|$)/g, ''));
  // (plain letters: other people's words are never drawn as a page here)
  return {words: words.replace(/\*\*|^#+\s+/gm, '').replace(/\n{3,}/g, '\n\n').trim(), game: blocks.length ? blocks.reduce((a, b) => b.length > a.length ? b : a) : null};
}

/** What a request was for (AiChatRequest.Phase), as the app does it. */
export const STEPS: Record<string, string> = {
  gathering: 'Talking', confirming: 'Talking', greeting: 'Talking', generating: 'Building the game', facts: 'Reading the rules', settle: 'Going through what could happen',
  review: 'Checking its own questions', board: 'Laying out the board',
};

const NAMES: Record<string, string> = {claude: 'Claude', gemini: 'Gemini'};

/** "Claude, claude-sonnet-5-5": which AI it was. */
export function aiName(provider: string, model: string | null): string {
  const name = NAMES[provider] ?? provider;
  return model ? `${name}, ${model}` : name;
}

/** "Not helpful: Wrong, Couldn't find it": what somebody said of an answer, without their note. */
export function thumbText(thumb: { up: boolean, reasons: string[] }): string {
  if (thumb.up) return 'Helpful';
  const why = thumb.reasons.map(id => REASONS.find(r => r.id === id)?.name ?? id).join(', ');
  return why ? `Not helpful: ${why}` : 'Not helpful';
}

/** "2 helpful, 1 not helpful"; '' when nobody said so of any answer. */
export function thumbsText({up, down}: { up: number, down: number }): string {
  return [up ? `${up} helpful` : '', down ? `${down} not helpful` : ''].filter(Boolean).join(', ');
}

export interface Tokens {
  in: number | null;
  out: number | null;
  cacheWritten: number | null;
  cacheRead: number | null;
}

/** "41,325 tokens read (41,000 from the cache), 15 written"; '' when its provider doesn't tell. */
export function tokensText(it: Tokens): string {
  if (it.in === null && it.out === null) return '';
  const n = (count: number) => count.toLocaleString('en');
  const read = (it.in ?? 0) + (it.cacheWritten ?? 0) + (it.cacheRead ?? 0);
  return `${n(read)} tokens read${it.cacheRead ? ` (${n(it.cacheRead)} from the cache)` : ''}, ${n(it.out ?? 0)} written`;
}
