import {extractJsonBlock} from "../import-rules/json-block";

/**
 * What one request to the AI carries (v0.44). The player sees the whole chat; the AI gets the least that still
 * says everything: before a game exists the chat so far (it is short), afterwards only what the user first
 * asked for, the game brief, the newest game and the new request. Older games and older fix requests are never sent again.
 * Pure functions: no Angular, no state (checked by tools/ai-context-check.mjs).
 */
export interface Turn {
  role: 'user' | 'assistant';
  content: string;
}

const BRIEF = /```brief[ \t]*\r?\n([\s\S]*?)```/g;
const PLAN = /```plan[ \t]*\r?\n([\s\S]*?)(?:```|$)/g;
const COMMANDS = /```commands[ \t]*\r?\n([\s\S]*?)```/g;
const GAME_START = /```(?:json)?\s*\n\s*\{/;

/** The newest game brief in a reply (a ```brief block), or null. */
export function extractBrief(text: string): string | null {
  const blocks = [...text.matchAll(BRIEF)];
  return blocks.length ? blocks[blocks.length - 1][1].trim() || null : null;
}

/**
 * A reply without the blocks the app shows as cards of their own (the brief, a way to play's plan and its
 * board commands), also one still being written.
 */
export function withoutBrief(text: string): string {
  return text.replace(/```(?:brief|plan|commands)[ \t]*\r?\n[\s\S]*?```/g, '')
    .replace(/```(?:brief|plan|commands)[ \t]*\r?\n[\s\S]*$/, '');
}

/** A reply that holds a game (its brief, the game or what changes in it), not an answer in words. */
export function holdsGame(text: string): boolean {
  return /```(?:brief|python|py)\b/.test(text) ||
    /```(?:json)?\s*\n\s*\{[\s\S]*?"(?:rules|players|startingDeck|changes|variantName)"\s*:/.test(text);
}

/**
 * v0.63: an answer that broke off. What the AI was writing for the app just then (a game, a question without its end) is nothing to
 * read; blocks of words stay as far as they are.
 */
export function withoutOpenBlock(text: string): string {
  const fences = [...text.matchAll(/```/g)];
  if (fences.length % 2 === 0) return text;
  const at = fences[fences.length - 1].index!;
  const open = text.slice(at);
  const isRead = /^```(?:say|about|play|settled|check|notes|brief|plan|commands)\b/.test(open) || /^```questions\b[\s\S]*?"question"\s*:\s*"(?:[^"\\]|\\.)*"/.test(open);
  return isRead ? text : text.slice(0, at).trimEnd();
}

/** The app runs on the maker's own computer, not on a hosted address. */
const ON_THIS_COMPUTER = typeof location !== 'undefined' && /^(localhost|127\.0\.0\.1|\[::1\])$/.test(location.hostname);

/**
 * The marked blocks of words in a reply: the heading the app gives each, and who sees it. This table is the one
 * place that says what a hosted app shows and what only the maker's own computer does (the AI is told about the
 * blocks in AiProxyService.PersonBlocks).
 */
const WORD_BLOCKS = {
  say: {heading: '', seenBy: 'everyone'},
  settled: {heading: '**Cases I settled myself**', seenBy: 'everyone'},
  check: {heading: '**The AI\'s own checks**', seenBy: 'this computer'},
  notes: {heading: '**The AI\'s notes**', seenBy: 'this computer'},
} as const;
export type WordBlock = keyof typeof WORD_BLOCKS;

/** The reply marks what the person reads. */
export function hasPersonBlock(text: string): boolean {
  return /```(?:say|about|play|settled|check|notes)\b/.test(text);
}

/** What the AI says about the game it made (v0.54): what it is, and the rules as it built them. They go with the game. */
export interface GameWords {
  about: string | null;
  rules: string | null;
}

/** The game's words in a reply (its ```about and ```play blocks, the newest of each, also one still being written). */
export function gameWordsIn(text: string): GameWords {
  const newest = (kind: string) => {
    const found = [...text.matchAll(new RegExp('```' + kind + '[ \\t]*\\r?\\n([\\s\\S]*?)(?:```|$)', 'g'))].map(m => m[1].trim());
    return found.filter(words => words && !/^\W*none\W*$/i.test(words)).pop() ?? null;
  };
  return {about: newest('about'), rules: newest('play')};
}

/** The game's words after several replies, newest first: a reply that only corrects something leaves them out. */
export function newestGameWords(replies: string[]): GameWords {
  const words = replies.map(gameWordsIn);
  return {about: words.find(w => w.about)?.about ?? null, rules: words.find(w => w.rules)?.rules ?? null};
}

/**
 * v0.54 (PO's idea): the words of a reply meant for the person: its marked blocks and nothing else, because a model
 * thinks out loud and goes over its checks however often it is told not to. One still being written shows as far as
 * it is. A reply without any mark (an older one, or a model that forgot) is read by its headings instead. What the game
 * is and how to play it are drawn on their own (gameWordsIn).
 */
export function wordsForPerson(text: string, only: WordBlock[] = ['say', 'settled'], local = ON_THIS_COMPUTER): string {
  if (!hasPersonBlock(text)) return only.includes('say') ? wordsByHeading(text) : settledByHeading(text);
  const kinds = (Object.keys(WORD_BLOCKS) as WordBlock[])
    .filter(kind => WORD_BLOCKS[kind].seenBy === 'everyone' ? only.includes(kind) : local);
  return kinds.flatMap(kind =>
    [...text.matchAll(new RegExp('```' + kind + '[ \\t]*\\r?\\n([\\s\\S]*?)(?:```|$)', 'g'))]
      .map(m => m[1].replace(PERSON_PARTS_LINE, '').trim()).filter(words => words && !/^\W*none\W*$/i.test(words))
      .map(words => WORD_BLOCKS[kind].heading ? `${WORD_BLOCKS[kind].heading}\n\n${words}` : words)).join('\n\n');
}

const PERSON_PARTS = /^[\s#*_>-]*(how to play|cases i settled myself)\b/i;
/** A heading the model wrote inside its block (the app writes its own). */
const PERSON_PARTS_LINE = /^\s*[#*_>\s-]*(how to play|cases i settled myself)[*_:\s]*(?:\r?\n|$)/i;
const PLAY_HEADS = /^[\s#*_>-]*(hand moves?|moves?|card moves?|buttons?|player actions?|on your turn|your turn)\b/i;
const LIST_LINE = /^\s*(?:[-*\u2022]|\d+[.)])\s+/;
const CHECK_MARK = /[\u2713\u2714\u2705\u2717\u2718\u274c\u2611]|\[[xX ]\]/;

function settledByHeading(text: string): string {
  const words = wordsByHeading(text);
  const at = words.search(/^.*cases i settled myself/im);
  return at >= 0 ? words.slice(at).trim() : '';
}

/** The backup: "How to play" and "Cases I settled myself" found by their headings, up to where the AI's own words begin. */
function wordsByHeading(text: string): string {
  const kept: string[] = [];
  let inside = false;
  let listed = false;
  for (const line of text.replace(/```[\s\S]*?(```|$)/g, '\n').split('\n')) {
    if (PERSON_PARTS.test(line)) {
      if (kept.length) kept.push('');
      kept.push(line);
      [inside, listed] = [true, false];
    } else if (!inside) {
      continue;
    } else if (!line.trim() || PLAY_HEADS.test(line)) {
      kept.push(line);
    } else if (CHECK_MARK.test(line)) {
      inside = false;
    } else if (LIST_LINE.test(line) || (listed && /^\s{2,}\S/.test(line))) {
      kept.push(line);
      listed = true;
    } else if (!/^\s*(#|\*\*[^*]+\*\*:?\s*$)/.test(line) && !/:\s*$/.test(line) && (!listed || /\btrust/i.test(line))) {
      kept.push(line); // a sentence before the list, or the one line about what is left to trust
    } else {
      inside = false;
    }
  }

  return kept.join('\n').replace(/\n{3,}/g, '\n\n').trim();
}

/**
 * The newest plan of a way to play in a reply (a ```plan block, also one still being written), or null. The AI
 * may write it again when it thinks better of it: the newest one counts.
 */
export function extractPlan(text: string): string | null {
  const blocks = [...text.matchAll(PLAN)];
  return blocks.length ? blocks[blocks.length - 1][1].trim() || null : null;
}

/**
 * One thing the AI asks the engine to do before it writes the rest: to the board (size, move, swap), or to a
 * named thing (v0.48: rename it everywhere it is used, or duplicate a variable or function).
 */
export interface BoardCommand {
  do: 'size' | 'move' | 'swap' | 'rename' | 'duplicate';
  width?: number;
  height?: number;
  cell?: number;
  toRow?: number;
  toColumn?: number;
  with?: number;
  /** rename and duplicate: what kind of thing (variable, function, table, column, choice, player, team). */
  kind?: string;
  from?: string;
  to?: string;
  /** A column's table, a choice's variable. */
  of?: string;
}

/** The commands that change names (v0.48), not the board. */
export const NAME_COMMANDS = ['rename', 'duplicate'];

/**
 * The board commands a reply ends with (a ```commands block holding a JSON list), or null when it has none.
 * A block that can't be read comes back as a string saying why.
 */
export function extractCommands(text: string): BoardCommand[] | string | null {
  const blocks = [...text.matchAll(COMMANDS)];
  if (!blocks.length) return null;
  try {
    const list = JSON.parse(blocks[blocks.length - 1][1].replace(/,(\s*[}\]])/g, '$1'));
    if (!Array.isArray(list)) return 'The commands block must hold a JSON list.';
    return list;
  } catch (e: any) {
    return `The commands block is not valid JSON: ${e?.message ?? e}`;
  }
}

/**
 * The cells a list of commands moves, as the engine's Move cells takes them: for each cell that moves, its
 * number on the new board. `cell` and `with` are numbers on the board as it is; `toRow` and `toColumn` (from 0)
 * are a place on the new board. A cell nobody moves keeps its row and column (the engine does that).
 * Throws an Error in plain words for a command that can't be read.
 */
export function movesOf(commands: BoardCommand[], width: number, height: number):
  { moves: Record<number, number>, width: number, height: number } {
  let [newWidth, newHeight] = [width, height];
  for (const c of commands) {
    if (c?.do !== 'size') continue;
    if (!Number.isInteger(c.width) || !Number.isInteger(c.height) || c.width! < 1 || c.height! < 1) {
      throw new Error('A "size" command needs "width" and "height" as whole numbers.');
    }
    [newWidth, newHeight] = [c.width!, c.height!];
  }
  const kept = (cell: number) => Math.floor(cell / width) * newWidth + cell % width;
  const onBoard = (cell: any) => Number.isInteger(cell) && cell >= 0 && cell < width * height;
  const moves: Record<number, number> = {};
  for (const c of commands) {
    if (c?.do === 'size' || NAME_COMMANDS.includes(c?.do)) continue;
    if (c?.do === 'move') {
      if (!onBoard(c.cell)) throw new Error(`"move": cell ${c.cell} is not on the board as it is (${width} wide, ${height} high).`);
      if (!Number.isInteger(c.toRow) || !Number.isInteger(c.toColumn) || c.toRow! < 0 || c.toColumn! < 0
        || c.toRow! >= newHeight || c.toColumn! >= newWidth) {
        throw new Error(`"move" of cell ${c.cell}: "toRow" ${c.toRow} and "toColumn" ${c.toColumn} are not a place on the ` +
          `new board (${newWidth} wide, ${newHeight} high; rows and columns count from 0).`);
      }
      moves[c.cell!] = c.toRow! * newWidth + c.toColumn!;
    } else if (c?.do === 'swap') {
      if (!onBoard(c.cell) || !onBoard(c.with)) throw new Error(`"swap": cells ${c.cell} and ${c.with} must both be on the board as it is.`);
      // (where each is now: a cell an earlier command moved is swapped from its new place)
      const [mine, theirs] = [moves[c.cell!] ?? kept(c.cell!), moves[c.with!] ?? kept(c.with!)];
      moves[c.cell!] = theirs;
      moves[c.with!] = mine;
    } else {
      throw new Error(`Unknown command "${(c as any)?.do}": the commands are "size", "move", "swap", "rename" and "duplicate".`);
    }
  }
  return {moves, width: newWidth, height: newHeight};
}

/** A finished reply whose game was started and never closed: the answer hit the model's length limit. */
export function wasCut(text: string): boolean {
  const rest = withoutBrief(text);
  const open = rest.search(GAME_START);
  return open >= 0 && rest.indexOf('```', open + 3) < 0;
}

/**
 * The name of the way to play a reply holds instead of the game itself (its game carries "variantName"), or null.
 * Such a reply never becomes the chat's current game: the app adds it to the game as a variant.
 */
export function variantNameIn(text: string): string | null {
  const json = extractJsonBlock(text);
  const found = json?.match(/"variantName"\s*:\s*"((?:[^"\\]|\\.)*)"/);
  if (!found) return null;
  try {
    return String(JSON.parse(`"${found[1]}"`)).trim() || 'Another way to play';
  } catch {
    return 'Another way to play';
  }
}

/**
 * Whether a reply's JSON holds only what changes in the game it was asked about ({"changes": {...}}), not a
 * whole game: a change to a game from the builder is written that way, and so is a way to play.
 */
export function changesOnly(text: string): boolean {
  return /^\{\s*"(?:changes|variantName|variantDescription)"\s*:/.test(extractJsonBlock(text) ?? '');
}

function hasGame(turn: Turn): boolean {
  if (turn.role !== 'assistant') return false;
  if (changesOnly(turn.content)) return false; // not a game: the app makes the game from it and sends that along
  return (!!extractJsonBlock(turn.content) && variantNameIn(turn.content) === null) || wasCut(turn.content);
}

/** The brief the AI last wrote, or null. */
export function briefOf(history: Turn[]): string | null {
  for (let i = history.length - 1; i >= 0; i--) {
    const brief = history[i].role === 'assistant' ? extractBrief(history[i].content) : null;
    if (brief) return brief;
  }
  return null;
}

/**
 * What the user said before the first game, in their own words. Always sent with the brief: a brief is short
 * and a detailed description (Chkobba's capture rules) loses rules in it, and these few lines cost little.
 */
export function askedFor(history: Turn[]): string {
  const firstGame = history.findIndex(hasGame);
  // Without a game in the chat (a game from the builder) the last turn is the request itself, sent on its own.
  return history.slice(0, firstGame < 0 ? history.length - 1 : firstGame)
    .filter(t => t.role === 'user').map(t => t.content.trim()).join('\n\n');
}

/** What a request is built from besides the chat. */
export interface RequestParts {
  /**
   * "Build again from the brief": what was wrong with the last try. The broken game is then left out, so the
   * model starts fresh instead of patching it.
   */
  mistakes?: string;
  /**
   * The current game when it is not the chat's newest: the game open in the builder (as JSON), which the chat
   * is about. Sent even when the chat holds no game yet.
   */
  game?: string;
  /** Put in front of the request: what kind of answer the app expects (a new way to play). */
  lead?: string;
  /** A way to play the AI wrote and is asked to correct (its JSON as written): it is not the current game. */
  variant?: string;
  /** A change to the game the AI wrote and is asked to correct (its JSON as written). */
  changes?: string;
  /** What the game is about in words, when there is no brief: the Library's description or the maker's own. */
  about?: string;
  /** v0.54: `game` is code (the AI answers in code), not JSON. */
  code?: boolean;
  /** v0.54: the AI's code that could not be used, to correct. */
  yours?: string;
  /** A way to play in the making: its plan and what the engine has done so far (a hidden round's request). */
  done?: string;
}

/** The newest game in the chat (its JSON as written), or null when there is none or it was cut. */
export function newestGame(history: Turn[]): string | null {
  for (let i = history.length - 1; i >= 0; i--) {
    if (hasGame(history[i])) return extractJsonBlock(history[i].content);
  }
  return null;
}

/**
 * The messages to send for the chat's last user message.
 * @param history The chat as the player sees it, ending with the new user message.
 */
export function requestFor(history: Turn[], with_: RequestParts = {}): Turn[] {
  if (!history.some(hasGame) && with_.game === undefined) return history;
  const request = history[history.length - 1].content.trim();
  const brief = briefOf(history);
  const game = with_.mistakes !== undefined ? null : with_.game ?? newestGame(history);
  const asked = askedFor(history);
  const parts: string[] = [];
  if (asked) parts.push(`# WHAT THE USER ASKED FOR\n\n${asked}`);
  if (brief) parts.push(`# GAME BRIEF\n\n${brief}`);
  else if (with_.about) parts.push(`# ABOUT THE GAME\n\n${with_.about}`);
  if (game) parts.push('# CURRENT GAME\n\n```' + (with_.code ? 'python' : 'json') + '\n' + game + '\n```');
  if (with_.done) parts.push(`# DONE SO FAR\n\n${with_.done}`);
  if (with_.variant) parts.push('# WAY TO PLAY TO CORRECT\n\n```json\n' + with_.variant + '\n```');
  if (with_.changes) parts.push('# YOUR CHANGES TO CORRECT\n\n```json\n' + with_.changes + '\n```');
  if (with_.yours) parts.push('# YOUR CODE TO CORRECT\n\n```python\n' + with_.yours + '\n```');
  if (with_.mistakes) parts.push(`# MISTAKES TO AVOID\n\nThe last try had these problems:\n${with_.mistakes}`);
  parts.push(`# REQUEST\n\n${with_.lead ? with_.lead + '\n\n' : ''}${request}`);
  return [{role: 'user', content: parts.join('\n\n')}];
}

/** Checker lines compared without their numbers (rule 12 or rule 9: the same mistake). */
export function sameFindings(before: string[], now: string[]): string[] {
  const plain = (s: string) => s.replace(/\d+/g, '#');
  const old = new Set(before.map(plain));
  return now.filter(line => old.has(plain(line)));
}
