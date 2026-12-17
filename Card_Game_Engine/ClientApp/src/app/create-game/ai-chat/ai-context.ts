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
  if (game) parts.push('# CURRENT GAME\n\n```json\n' + game + '\n```');
  if (with_.done) parts.push(`# DONE SO FAR\n\n${with_.done}`);
  if (with_.variant) parts.push('# WAY TO PLAY TO CORRECT\n\n```json\n' + with_.variant + '\n```');
  if (with_.changes) parts.push('# YOUR CHANGES TO CORRECT\n\n```json\n' + with_.changes + '\n```');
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
