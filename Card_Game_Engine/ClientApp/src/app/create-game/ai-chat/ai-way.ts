import {extractJsonBlock} from "../import-rules/json-block";
import {BoardCommand, NAME_COMMANDS, RequestParts, changesOnly, extractCommands, extractPlan, movesOf, variantNameIn} from "./ai-context";
import {spellOutCells} from "./ai-deck";
import {innerRulesOf} from '../../_reusable-components/rule/namespace/rule-items';

/**
 * What the AI writes about a game from the builder (v0.44): only what changes, never the game again. A change
 * to the game ({"changes"}) is laid over it and becomes the game; a way to play ({"variantName", "changes"})
 * is saved beside it. For a way to play the AI never sends a second full game: it sends a plan, then, when
 * the board changes, commands the engine runs (the builder's Move cells), then only what differs. Between those
 * the app talks to the AI in hidden rounds: the chat shows one request and one answer, and each round's request
 * is a fresh one with the game as it now is, never the piled-up conversation.
 * Pure: no Angular, no state of its own (the gauntlet runs this very code, .planning/gauntlet/open-game-run.mjs).
 */

/** How many times the AI may send board commands for one way to play before the app stops asking. */
export const MAX_ROUNDS = 4;
/** How many times the app sends what it found (checker errors, bots that don't get through) back by itself. */
export const MAX_FIXES = 2;

export const WAY_LEAD = 'This asks for another way to play the current game (a variant), not for a change to the game itself. ' +
  'Follow "Another way to play" in your instructions: the plan first, board commands if the board changes, then the changes.';

export const WAY_FIX_LEAD = 'Correct the way to play below (not the current game) and send it again, whole, with "variantName".';
/** How a request to fix a way to play ends (the checker's findings come before it). */
export const WAY_FIX_ENDING = 'Please fix them (ignore any that are intended) and send the way to play again, whole: ' +
  'the ```json block with "variantName" and its "changes" against CURRENT GAME.';

export const CHANGE_FIX_LEAD = 'Correct the changes below (YOUR CHANGES TO CORRECT; CURRENT GAME is the game before them) ' +
  'and send them again, whole.';
/** How a request to fix a changed game ends. */
export const CHANGE_FIX_ENDING = 'Please fix them (ignore any that are intended for this game) and send only what changes, ' +
  'as "changes" against CURRENT GAME.';

/** What the app made of a way to play, or of a change to the game, once the AI was done. */
export interface WayResult {
  /** way: saved beside the game. change: the game itself, changed. */
  kind: 'way' | 'change';
  name: string;
  description: string;
  /** The variant's full game, as the builder would hold it (null: it could not be made, see problems). */
  full: any | null;
  /** What it changes in the game itself, as it is saved (null with problems). */
  changes: any | null;
  /** The game itself with the ids the changes name its parts by. */
  game: any | null;
  /** The changes in words, one line per part of the game. */
  lines: string[];
  problems: string[];
  warnings: string[];
  /** Counted by the app, never taken from the AI's words: "5 players (the game: 2) · board 7×5 (6×4)". */
  facts: string;
}

/** One way to play in the making: what the AI was given, what the engine did since, what came out. */
export interface WayWork {
  /** The game itself: what the way to play is saved against (with ids; no pictures, no variants). */
  base: any;
  /** The game the AI works on as it is now: the game itself or the variant that was open, after its commands. */
  start: any;
  /** Where each cell of the game itself is in `start` (null: nowhere else). */
  places: Record<number, number> | null;
  /** `start` as it was when the request was sent, and where its cells are since the AI's commands. */
  origin?: any;
  moved?: Record<number, number> | null;
  /** In words, when the game has no brief. */
  about?: string;
  /** The names of the ways to play the game already has. */
  others?: any[];
  /** The player pressed "Add a way to play" (otherwise the AI decided the request is one). */
  asked: boolean;
  rounds: number;
  /** The app sends what it finds wrong back to the AI by itself (at most MAX_FIXES times). */
  autoFix?: boolean;
  fixes: number;
  /** The last list of commands the engine ran (as JSON). */
  ran?: string;
  /**
   * v0.48: what the AI's commands renamed, in order. A change to the game is laid over the builder's game after
   * the same renames ran there, so the game's other ways to play follow them too.
   */
  renames?: { kind: string, from: string, to: string, of?: string | null }[];
  /** What the engine did, in the order it did it. */
  steps: string[];
  /** The AI's newest plan (it may write the plan again in a later round). */
  plan: string | null;
  /**
   * board: the engine runs commands. changes: the AI writes on. checking: the app lays them over the game and
   * proves the result. fixing: the AI corrects what the app found.
   */
  stage: 'writing' | 'board' | 'changes' | 'checking' | 'fixing' | 'done' | 'stopped';
  /** Why it stopped before a result. */
  note?: string;
  result?: WayResult;
  /** The AI's answer `result` was made from (a later answer that can't be used never replaces it). */
  answer?: string;
}

/** What this needs from the app around it. */
export interface WayEngine {
  /** The server's API: `post('cells/move', {...})`. Throws when the server can't be reached. */
  post(path: string, body: any): Promise<any>;
  /** A game as it is sent to the AI. */
  forAi(game: any): string;
  /** A whole game as the AI wrote it (JSON text), read like any game of the chat. */
  read(json: string): any;
  /** A full game object the way the builder holds it, ready to compare. */
  asBuilt(game: any): any;
  /** Changes in words. */
  describe(changes: any): string[];
  /**
   * What the checker finds in a game, and, when it finds no error and bots did not get through their games,
   * what those games showed (empty: they did). Without it nothing is sent back by itself.
   */
  prove?(game: any): Promise<{ errors: string[], warnings: string[], bots: string[], tests?: string[], tips?: string[] }>;
}

/**
 * v0.46: the reply stops at questions for the user (after a plan or without one): the words after its last code
 * block hold a question and nothing was built. The user's answer goes on with the same way to play.
 */
export function endsAsking(text: string, work: WayWork | null): boolean {
  if (work && (work.result || work.rounds || work.stage === 'done')) return false;
  const tail = text.slice(text.lastIndexOf('```') + 3);
  return /\?\s*(\*\*)?\s*$/m.test(tail) && !/```json/.test(tail);
}

export function newWork(from: Pick<WayWork, 'base' | 'start' | 'places' | 'about' | 'others' | 'asked' | 'autoFix'>): WayWork {
  return {...from, origin: from.start, moved: null, rounds: 0, fixes: 0, steps: [], plan: null, stage: 'writing'};
}

/**
 * The game with an id on every rule, permission line and test (the server gives them): a way to play written
 * as changes names the parts it changes by their id. Ids the game has stay as they are.
 */
export async function withIds(engine: WayEngine, game: any): Promise<any> {
  try {
    return (await engine.post('variants/diff', {game, other: game, cells: {}}))?.game ?? game;
  } catch {
    return game;
  }
}

/**
 * The AI's answer is in. Returns what the next hidden request carries when the AI sent board commands (they
 * were run), 'done' when a finished way to play was made into `work.result`, and null when there is nothing
 * to do: the answer is words or a changed game, or the work was stopped (`work.note` says why).
 * `changed` is called whenever `work.stage` moves.
 */
export async function afterAnswer(work: WayWork, text: string, engine: WayEngine, changed: () => void = () => {}):
  Promise<RequestParts | 'done' | null> {
  if (work.stage === 'done') return null;
  work.plan = extractPlan(text) ?? work.plan;
  // Board commands come first, also when the changes came in the same reply: those were written before the
  // board changed, so the AI is asked for them again. The same list sent twice was run once: it is not run again.
  let commands = extractCommands(text);
  if (Array.isArray(commands) && (commands.length === 0 || JSON.stringify(commands) === work.ran)) commands = null;
  const early = commands !== null && (variantNameIn(text) !== null || changesOnly(text));
  if (commands !== null) {
    if (work.rounds >= MAX_ROUNDS) {
      work.stage = 'stopped';
      work.note = `The AI kept changing the board and never wrote the rest (${MAX_ROUNDS} rounds). A bigger model usually gets there.`;
      changed();
      return null;
    }
    work.rounds++;
    work.stage = 'board';
    changed();
    // Board commands belong to a way to play; renames and copies alone may come before a change to the game
    const way = work.asked || variantNameIn(text) !== null || (Array.isArray(commands) && commands.some(c => !NAME_COMMANDS.includes(c?.do)));
    let done = await runCommands(work, commands, engine);
    if (early) done += '\nThe changes you sent together with the commands were not used: they were written before the game changed.';
    work.stage = 'changes';
    changed();
    return {
      game: engine.forAi({...work.start, variants: work.others}), lead: way ? WAY_LEAD : undefined, about: work.about,
      done: (work.plan ? `Your plan:\n${work.plan}\n\n` : '') + done,
    };
  }
  // Words, or a whole game: neither a way to play nor a change written as changes. v0.46 (PO): when a way to play
  // was asked for, a whole game is accepted too (rewriting can be easier than changing): the app works out the
  // changes itself, so the way to play is still saved as what differs from the game
  const whole = work.asked && !changesOnly(text) && !!extractJsonBlock(text);
  if (!changesOnly(text) && !whole) {
    if (work.fixes > 0 && work.result) {
      // The AI's correction is no correction: what it wrote before stays
      work.steps.push('The AI sent no corrected version: this is the one before.');
      work.stage = 'done';
      changed();
      return 'done';
    }
    return null;
  }
  const before = work.fixes > 0 ? work.result : undefined;
  work.stage = 'checking';
  changed();
  const built = await build(text, work, engine);
  if (before?.full && !built.full) {
    // A correction that can't be read or laid (a slip in its JSON, mostly): asked once more while a fix is left
    const why = built.problems[0] ?? 'it could not be read';
    if (work.autoFix && work.fixes < MAX_FIXES) {
      work.fixes++;
      work.stage = 'fixing';
      changed();
      const way = built.kind === 'way';
      const written = extractJsonBlock(text) ?? '';
      return {
        game: engine.forAi({...work.start, variants: work.others}), about: work.about,
        lead: way ? WAY_FIX_LEAD : CHANGE_FIX_LEAD, ...(way ? {variant: written} : {changes: written}),
        done: `Your corrected version could not be used: ${why}\nSend it again, whole, as one valid \`\`\`json block ` +
          '(check every comma, quote and bracket).',
      };
    }
    work.steps.push(`The corrected version could not be used (${why}): this is the one before.`);
  } else {
    work.result = built;
    work.answer = text;
    const fix = await fixRound(work, text, engine);
    if (fix) {
      work.stage = 'fixing';
      changed();
      return fix;
    }
  }
  work.stage = 'done';
  changed();
  return 'done';
}

/**
 * What was just made is proved, as the chat's card does it: laid over the game, the checker, then bot games.
 * When it could not be laid, the checker finds an error the game did not have, or bots don't get through, that
 * goes back to the AI in one more hidden round (null: nothing to send back, or it was sent back often enough).
 * A new warning starts a round too (v0.46, PO): the AI may answer that it is meant. Tips alone never do.
 */
async function fixRound(work: WayWork, text: string, engine: WayEngine): Promise<RequestParts | null> {
  const result = work.result!;
  if (!work.autoFix || !engine.prove || work.fixes >= MAX_FIXES) return null;
  const found: string[] = [];
  let what = '';
  if (!result.full) {
    found.push(...result.problems);
    what = 'it could not be laid over the game';
  } else {
    let mine: Awaited<ReturnType<NonNullable<WayEngine['prove']>>>, base: typeof mine;
    try {
      // (a way to play is held against the game itself; a change against the game as it was)
      // One after the other: the server plays one run of bot games at a time
      base = await engine.prove(result.kind === 'way' ? work.base : work.origin ?? work.start);
      mine = await engine.prove(result.full);
    } catch {
      return null;
    }
    const plain = (s: string) => s.replace(/\d+/g, '#');
    const known = new Set([...base.errors, ...base.warnings, ...(base.tips ?? [])].map(plain));
    const errors = mine.errors.filter(e => !known.has(plain(e)));
    // Bots that don't finish the game itself either are not this change's fault
    const bots = base.bots.length ? [] : mine.bots;
    // The game's own tests: one the game itself passes and this breaks (a hand left out of a count, say)
    const failing = new Set((base.tests ?? []).map(plain));
    bots.push(...(mine.tests ?? []).filter(t => !failing.has(plain(t))));
    const warnings = mine.warnings.filter(w => !known.has(plain(w)));
    if (!errors.length && !bots.length && !warnings.length) return null;
    found.push(...errors.map(e => `Error: ${e}`), ...warnings.map(w => `Warning: ${w}`), ...bots,
      // (tips never start a round; when one runs, the new ones go along, as with "Ask the AI to fix these")
      ...(mine.tips ?? []).filter(t => !known.has(plain(t))).map(t => `Tip: ${t}`));
    what = [errors.length ? `${errors.length} ${errors.length === 1 ? 'error' : 'errors'}` : '',
      warnings.length ? `${warnings.length} ${warnings.length === 1 ? 'warning' : 'warnings'}` : '', bots.length ? 'bot games showed a problem' : '']
      .filter(Boolean).join(', ');
  }
  if (!found.length) return null;
  work.fixes++;
  const way = result.kind === 'way';
  const written = extractJsonBlock(text) ?? '';
  return {
    game: engine.forAi({...work.start, variants: work.others}), about: work.about,
    lead: way ? WAY_FIX_LEAD : CHANGE_FIX_LEAD, ...(way ? {variant: written} : {changes: written}),
    done: (work.plan ? `Your plan:\n${work.plan}\n\n` : '') +
      (work.steps.length ? `What happened so far:\n- ${work.steps.join('\n- ')}\n\n` : '') +
      `The app laid what you wrote over CURRENT GAME, ran the checker on the result and let bots play it. It found:\n- ${found.join('\n- ')}\n\n` +
      (way ? WAY_FIX_ENDING : CHANGE_FIX_ENDING),
  };
}

/** What the AI's rename and duplicate commands did to a game (nothing is kept until every command ran). */
interface NamesRun {
  game: any;
  told: string[];
  renames: NonNullable<WayWork['renames']>;
  steps: string[];
}

/** Runs the AI's rename and duplicate commands (v0.48), in order, on a game. Returns what they did, or what stopped them. */
async function runNameCommands(game: any, commands: BoardCommand[], engine: WayEngine): Promise<NamesRun | { failed: string }> {
  const run: NamesRun = {game, told: [], renames: [], steps: []};
  for (const c of commands) {
    const what = `"${c.do}" of ${c.kind ?? '?'} "${c.from ?? '?'}"`;
    if (typeof c.kind !== 'string' || typeof c.from !== 'string' || typeof c.to !== 'string') {
      return {failed: `${what}: a "${c.do}" command needs "kind", "from" and "to" (and "of" for a column or a choice).`};
    }
    let done: any;
    try {
      done = await engine.post(c.do === 'rename' ? 'names/rename' : 'names/duplicate',
        {game: run.game, kind: c.kind, from: c.from, to: c.to, of: c.of ?? null});
    } catch (e: any) {
      return {failed: `${what}: ${e?.message ?? e}`};
    }
    if (!done?.game) return {failed: `${what}: ${(done?.problems ?? []).join(' ') || 'the engine could not do it.'}`};
    run.game = done.game;
    if (c.do === 'rename') {
      run.renames.push({kind: c.kind, from: c.from, to: c.to, of: c.of ?? null});
      run.steps.push(`Renamed ${c.kind} "${c.from}" to "${c.to}"`);
      run.told.push(`The ${c.kind} "${c.from}" is now "${c.to}": every place that used it says "${c.to}" already.`);
    } else {
      run.steps.push(`Copied ${c.kind} "${c.from}" as "${c.to}"`);
      run.told.push(`"${c.to}" is a copy of the ${c.kind} "${c.from}" (nothing uses it yet).`);
    }
    for (const line of done.unsure ?? []) run.told.push(`Look at this, the engine was not sure: ${line}`);
  }
  return run;
}

/**
 * Runs one list of commands on the game the AI works on: names first (rename, duplicate), then the board. All of
 * them run or none (the game stays as it was). Returns what to tell the AI.
 */
async function runCommands(work: WayWork, commands: BoardCommand[] | string, engine: WayEngine): Promise<string> {
  const failed = (why: string) => `Your commands were NOT run, the game is as it was: ${why}\nSend corrected commands, ` +
    'or the changes if the game can stay as it is.';
  if (typeof commands === 'string') return failed(commands);
  const named = commands.filter(c => NAME_COMMANDS.includes(c?.do));
  const board = commands.filter(c => !NAME_COMMANDS.includes(c?.do));
  let asked: ReturnType<typeof movesOf> | null = null;
  try {
    if (board.length) asked = movesOf(board, work.start.width, work.start.height); // one that can't be read stops all
  } catch (e: any) {
    return failed(e?.message ?? String(e));
  }
  let names: NamesRun = {game: work.start, told: [], renames: [], steps: []};
  if (named.length) {
    const ran = await runNameCommands(work.start, named, engine);
    if ('failed' in ran) return failed(ran.failed);
    names = ran;
  }
  const lines = names.told.length ? `\n- ${names.told.join('\n- ')}` : '';
  let moved: any = null;
  if (asked) {
    try {
      moved = await engine.post('cells/move', {game: names.game, moves: asked.moves, width: asked.width, height: asked.height});
    } catch (e: any) {
      return failed(e?.message ?? String(e));
    }
    if (!moved?.game || moved.problems?.length) {
      const problems: string[] = moved?.problems ?? [];
      const more = problems.length > 5 ? ` (and ${problems.length - 5} more like these)` : '';
      // A smaller board can't cut cells the rules use, and the rules can't change before the board: say the way out
      const smaller = asked.width < work.start.width || asked.height < work.start.height
        ? ' A board can only get smaller over cells that no rule, button, permission or test names. To drop a seat or a ' +
          'pile, keep the board as it is and write its cells as unused in the changes ("grid": {"48": {"unused": true}}).'
        : '';
      return failed((problems.slice(0, 5).join(' ') || 'the engine could not move the cells.') + more + smaller);
    }
  }

  // Everything ran: it is kept
  work.ran = JSON.stringify(commands);
  work.renames = [...(work.renames ?? []), ...names.renames];
  work.steps.push(...names.steps);
  const now = '\nNow send the rest: the ```json block with "changes" (and "variantName" for a way to play), written ' +
    'against CURRENT GAME as it is now.';
  if (!asked) {
    work.start = engine.asBuilt(names.game);
    return `The engine ran your commands. CURRENT GAME above is the result:${lines}\nDo not change those places again.` + now;
  }
  work.places = compose(work.places, moved.places ?? {});
  work.moved = compose(work.moved ?? null, moved.places ?? {});
  work.start = engine.asBuilt(moved.game);
  const count = Object.keys(asked.moves).length;
  work.steps.push(`Board ${asked.width}×${asked.height}` + (count ? `, ${count} ${count === 1 ? 'cell' : 'cells'} moved` : ''));
  const unsure: string[] = moved.unsure ?? [];
  // What a bigger board or a moved cell leaves behind: the AI marks what the game still does not use
  const plain: number[] = moved.plain ?? [];
  return `The engine ran your commands.${lines}\nThe board is now ${asked.width} wide and ${asked.height} high (cells 0 to ${asked.width * asked.height - 1})` +
    (count ? ` and ${count} ${count === 1 ? 'cell was' : 'cells were'} moved` : '') + '. CURRENT GAME above is the result: every rule, ' +
    'button, permission and test that named a moved cell already names its new number, so do not change those again.' +
    (unsure.length ? `\nLook at these, the engine was not sure about them:\n- ${unsure.join('\n- ')}` : '') +
    (plain.length ? `\n${plain.length === 1 ? 'Cell' : 'Cells'} ${plain.join(', ')} ${plain.length === 1 ? 'is a plain cell' : 'are plain cells'} ` +
      'now (no label, nothing names them): in "changes" give every one you use its label and "visibility", and write ' +
      `every one the game still does not use as unused ("grid": {"${plain[0]}": {"unused": true}}).` : '') +
    now;
}

/** The AI's finished way to play becomes a variant of the game itself. */
async function build(text: string, work: WayWork, engine: WayEngine): Promise<WayResult> {
  const result: WayResult = {kind: variantNameIn(text) !== null || work.asked ? 'way' : 'change', name: variantNameIn(text) || 'Another way to play',
    description: '', full: null, changes: null, game: null, lines: [], problems: [], warnings: [], facts: ''};
  const what = result.kind === 'way' ? 'The way to play' : 'The change';
  const json = extractJsonBlock(text) ?? '';
  let places = work.places;
  try {
    let data: any;
    try {
      data = parse(json);
    } catch (e: any) {
      throw new Error(`${what} can't be read: ${e?.message ?? e}`);
    }
    result.name = String(data.variantName ?? '').trim() || result.name;
    result.description = String(data.variantDescription ?? '').trim();
    result.kind = data.variantName != null || work.asked ? 'way' : 'change';
    if (data.variantName == null && data.name && work.asked) result.name = String(data.name).trim() || result.name;
    if (data.changes && typeof data.changes === 'object' && !Array.isArray(data.changes)) {
      // Only what differs: laid over the game it was written for. Cells go by number there, never as a range
      const changes = {...data.changes};
      if (changes.grid && typeof changes.grid === 'object') changes.grid = spellOutCells(changes.grid);
      if (Array.isArray(changes.rules)) changes.rules = rulesInPlace(changes.rules, work.start.rules ?? []);
      const laid = await engine.post('variants/resolve', {
        game: {...work.start, variants: [{id: 'way', name: 'way', changes}]}, variant: 'way',
      });
      if (!laid?.game) throw new Error((laid?.problems ?? []).join(' ') || 'The changes could not be laid over the game.');
      result.warnings.push(...(laid.warnings ?? []));
      if (laid.places) places = compose(places, laid.places);
      const full = {...laid.game};
      for (const key of ['variants', 'variantsLabel', 'baseName']) delete full[key];
      result.full = engine.asBuilt(full);
      if (result.kind === 'change') {
        // The game itself, changed: there is nothing to save beside it. What changed is counted by the app
        const diff = await engine.post('variants/diff', {game: work.origin ?? work.start, other: result.full, cells: work.moved ?? {}});
        result.lines = diff?.changes ? engine.describe(diff.changes) : [...work.steps];
        if (diff?.changes && result.lines.length === 0) result.problems.push('It changes nothing.');
        return result;
      }
    } else {
      // The whole game instead of its changes: read like any game
      const full = engine.read(json);
      for (const key of ['variantName', 'variantDescription', 'pictures', 'otherWaysToPlay']) delete full[key];
      result.full = full;
    }
  } catch (e: any) {
    result.problems.push(e?.message ?? String(e));
    return result;
  }

  const [b, f] = [work.base, result.full];
  const versus = (mine: any, theirs: any) => mine === theirs ? `${mine}` : `${mine} (the game: ${theirs})`;
  const facts = [
    `${versus(f.players?.length ?? 0, b.players?.length ?? 0)} players`,
    `board ${versus(`${f.width}×${f.height}`, `${b.width}×${b.height}`)}`,
    `${versus(f.startingDeck?.length ?? 0, b.startingDeck?.length ?? 0)} cards`,
  ];
  result.facts = facts.join(' · ') + (facts.some(fact => fact.includes('(the game:')) ? '' : ', all as in the game');

  try {
    const diff = await engine.post('variants/diff', {game: work.base, other: result.full, cells: places ?? {}});
    if (!diff?.changes) throw new Error((diff?.problems ?? []).join(' ') || 'The differences could not be worked out.');
    result.changes = diff.changes;
    result.game = diff.game;
    result.lines = engine.describe(diff.changes);
    if (result.lines.length === 0) result.problems.push('It changes nothing: it is the game itself.');
  } catch (e: any) {
    result.problems.push(e?.message ?? String(e));
  }
  return result;
}

/**
 * Changed rules, each where the game has it. A rule's id is its own in the whole game, inner rules included, so
 * `{"id": 6, ...}` says which rule is meant wherever it is written: an inner rule written on its own (a model
 * does that) goes inside its parents, as the saved form wants it. Without this it would be taken for a new rule.
 * A rule the game does not have is new: it stays whole under the rule it was written in.
 */
export function rulesInPlace(changes: any[], rules: any[]): any[] {
  const parentsOf = new Map<number, number[]>();
  const walk = (list: any[], parents: number[]) => {
    for (const rule of list ?? []) {
      const id = Number(rule?.id);
      if (!Number.isFinite(id) || parentsOf.has(id)) continue;
      parentsOf.set(id, parents);
      // v0.52: a game's inner rules are in its list (a variant's changes still nest them under "rules")
      walk([...innerRulesOf(rule.actions), ...(Array.isArray(rule.rules) ? rule.rules : [])], [...parents, id]);
    }
  };
  walk(rules, []);
  const root: any[] = [];
  const place = (entry: any, writtenIn: number[]) => {
    const id = Number(entry?.id);
    const known = entry && typeof entry === 'object' && Number.isFinite(id) && parentsOf.has(id);
    const parents = known ? parentsOf.get(id)! : writtenIn;
    let list = root;
    for (const parent of parents) {
      let node = list.find(e => Number(e?.id) === parent);
      if (!node) list.push(node = {id: parent});
      list = node.rules ??= [];
    }
    if (!known) {
      list.push(entry);
      return;
    }
    const {rules: inner, ...own} = entry;
    const node = list.find(e => Number(e?.id) === id);
    if (node) Object.assign(node, own); else list.push(own);
    for (const child of Array.isArray(inner) ? inner : []) place(child, [...parents, id]);
  };
  for (const entry of changes) place(entry, []);
  return root;
}

/** JSON as an AI writes it: a trailing comma is forgiven. */
function parse(json: string): any {
  if (!json.trim()) throw new Error('there is no JSON in the reply.');
  try {
    return JSON.parse(json);
  } catch (e) {
    try {
      return JSON.parse(json.replace(/,(\s*[}\]])/g, '$1'));
    } catch {
      throw e;
    }
  }
}

/** Where cells are after two moves in a row: `first` (a to b), then `then` (b to c). */
export function compose(first: Record<number, number> | null, then: Record<number, number>): Record<number, number> {
  if (!first) return {...then};
  const out: Record<number, number> = {};
  const targets = new Set<number>();
  for (const [from, to] of Object.entries(first)) {
    out[Number(from)] = then[to] ?? to;
    targets.add(to);
  }
  // A cell the first move never named starts where it is
  for (const [from, to] of Object.entries(then)) if (!targets.has(Number(from)) && !(from in out)) out[Number(from)] = to;
  return out;
}

/**
 * The game's own tests that bot games broke, as lines (Test page: Always, Never, At the end; a test whose
 * formula can't be worked out counts too). "Sometimes" tests are left out: a short run may just not get there.
 */
export function failedTests(report: any): string[] {
  return (report?.tests ?? []).filter((t: any) => t.error || (!t.passed && [0, 1, 3].includes(t.kind)))
    .map((t: any) => t.error ? `The game's own test "${t.name}" can't be worked out: ${t.error} (${t.formula})`
      : `The game's own test "${t.name}" failed in ${t.games} of ${report.games} bot games: ${t.formula}`);
}

/**
 * What a run of bot games shows about a game they could not get through, for the AI that has to fix it: what
 * went wrong, which rules never ran and which buttons were never pressed, how one game went on at its end, its
 * variables and cards then and, for a game that got stuck, what each seat could do then.
 */
export function whyBotsFailed(report: any): string[] {
  const lines: string[] = [];
  const count = (n: number, what: string) => n ? [`${n} ${what}`] : [];
  const how = [...count(report.stuck ?? 0, 'got stuck (nobody could do anything)'), ...count(report.crashed ?? 0, 'crashed'),
    ...count(report.hitMoveCap ?? 0, 'were still going after 2000 moves')];
  if (how.length) lines.push(`Of the games that did not end: ${how.join(', ')}.`);
  for (const problem of (report.problems ?? []).slice(0, 5)) lines.push(`${problem.text} (${problem.games} of ${report.games} games)`);
  const rules: any[] = report.rules ?? [];
  const never = rules.filter(r => r.fired === 0);
  if (never.length && never.length < rules.length) {
    lines.push('Rules that never ran in any game: ' + never.slice(0, 12).map(r => `${r.path} (${r.description})`).join('; ') +
      (never.length > 12 ? `; and ${never.length - 12} more` : '') + '.');
  } else if (never.length) {
    lines.push('No rule ran in any game.');
  }
  const unpressed = (report.buttons ?? []).filter((b: any) => b.count === 0).map((b: any) => b.text);
  if (unpressed.length) lines.push(`Buttons never pressed: ${[...new Set(unpressed)].slice(0, 8).join(', ')}.`);
  // The end of one game, a line said once however often it came
  // (of a game that got stuck when there is one: only that one says what each seat could do)
  const example = (report.examples ?? []).find((e: any) => e?.seats?.length) ?? report.examples?.[0];
  const log: string[] = example?.log ?? [];
  const last: string[] = [];
  for (const line of log.map(l => l.trim().replace(/^\d+\s+/, '')).reverse()) {
    if (!last.includes(line)) last.unshift(line);
    if (last.length === 6) break;
  }
  if (last.length) lines.push(`How one of those games went on at its end: ${last.join(' / ')}`);
  // A stuck game: how it stood when nobody could do anything (the engine's own words)
  if (example?.seats?.length) lines.push(`When that game stopped, each player could do this: ${example.seats.join(' | ')}`);
  // v0.46: also for a game still going at the move cap (Opus, Old Maid "Offer" round 9 saw only its moves): the
  // variables, and where the cards were
  if (example) {
    const values: string[] = example.variables ?? [];
    if (values.length) lines.push(`Its variables then: ${values.slice(0, 30).join(', ')}${values.length > 30 ? ', ...' : ''}`);
    const cells: string[] = example.cells ?? [];
    if (cells.length) lines.push(`Cards in each cell then: ${cells.join(', ')}`);
  }
  return lines;
}
