import {normalizeFiles} from '../../shared/files/file-rules';
import {keepPartsOf} from '../../shared/files/kept-parts';
import {normalizeEffects} from '../../shared/effects/own-effects';
import {isNothingPicked} from '../../shared/functions/picked-value';
import {goalLines, goalToSave} from "../what-counts/what-counts";
import {normalizeBoard} from "../../shared/functions/board-size";
import {Appearance} from "../../shared/services/theme.service";
import {normalizeCardColumns} from "../namespace/classes/card-columns";
import {normalizePictures} from "../namespace/classes/card-pictures";
import {canBeBehind} from "../../_reusable-components/card/card-visuals";
import {normalizeCardShows} from "../../shared/card-values/settings";
import {normalizePermissions} from "../namespace/classes/move-permission";
import {PerspectiveEnum} from "../namespace/enums/perspective.enum";
import {FormArray, FormBuilder, FormControl, FormGroup} from "@angular/forms";
import {Subject} from "rxjs";
import {gridEntriesInOrder, overlayCell} from "../ai-chat/ai-deck";
import {itemKind, upgradeRule, withoutRuleIds} from "../../_reusable-components/rule/namespace/rule-items";
import {normalizeAnimations} from "../../shared/card-moves/animations";
import {writtenKey} from "../../shared/functions/keys";

/**
 * Shared by the Import dialog and the AI chat: turns game-setup JSON text into the
 * create-game form.
 */

/**
 * Parses game JSON leniently: strips // and /* *\/ comments and trailing commas (both common
 * in AI output).
 */
export function readGameJson(text: string): any {
  return JSON.parse(removeTrailingCommas(stripJsonComments(text.trim())));
}

/**
 * `readGameJson`, as a game the builder can take: every list is there and the short ways to write one are made whole.
 * Throws an Error with a readable message if the text isn't usable.
 */
export function parseGameJson(text: string, board?: { width: number, height: number }): any {
  let data: any;
  try {
    data = readGameJson(text);
  } catch (e: any) {
    throw new Error(`The game JSON is not valid: ${e?.message ?? e}`);
  }
  if (!data || typeof data !== 'object' || Array.isArray(data)) {
    throw new Error('The game JSON must be an object with rules, players, grid, etc.');
  }
  // A deck file (the Deck page's Decks gallery writes them) holds only cards: importing it as a game would
  // wipe the board and the rules.
  if (data.cgeDeck) {
    throw new Error('This is a deck, not a game: it only holds cards. To use it, open the Deck page, click Decks, ' +
      'then Upload a deck.');
  }
  for (const key of ['rules', 'players', 'startingDeck', 'manualTriggers']) {
    data[key] ??= [];
    if (!Array.isArray(data[key])) throw new Error(`"${key}" must be a list.`);
  }
  data.grid ??= {};
  // v0.54: a game written for a board the person accepted is told to leave its size out
  if (board) [data.width, data.height] = [board.width, board.height];
  if (typeof data.width !== 'number' || typeof data.height !== 'number') {
    throw new Error('"width" and "height" must be numbers.');
  }
  data.grid = expandGrid(data.grid);
  data.rules.forEach(expandRuleParameters);
  data.rules.forEach(upgradeRule); // v0.52: one list
  return data;
}

/**
 * The short ways to write a game (they keep AI replies small): a grid key may name several cells ("110-118",
 * "11,22,33", "1-3,7") that share one entry, and "id", "visibleTo" and "visibleToTeams" may be left out. With
 * "merged": true a range is one cell over the rectangle between its two corners (saved as "mergeTo").
 * The result is the full form, one entry per cell.
 */
function expandGrid(grid: any): any {
  if (!grid || typeof grid !== 'object' || Array.isArray(grid)) throw new Error('"grid" must be an object.');
  const full: any = {};
  const put = (id: number, entry: any) => {
    const cell = overlayCell(full[id], entry);
    full[id] = {...cell, id, visibleTo: cell?.visibleTo ?? [], visibleToTeams: cell?.visibleToTeams ?? []};
  };
  for (const [key, entry] of gridEntriesInOrder(grid)) {
    if (entry?.merged === true) {
      // "60-72": {"merged": true}: one cell (60) drawn over the rectangle from corner 60 to corner 72.
      const range = key.trim().match(/^(\d+)\s*-\s*(\d+)$/);
      if (!range) throw new Error(`Grid key "${key}": a merged cell needs a range of two corners, like "60-72".`);
      const {merged, ...rest} = entry;
      put(Number(range[1]), {...rest, mergeTo: Number(range[2])});
      continue;
    }
    for (const id of cellList(key)) put(id, entry);
  }
  return full;
}


/** "110-118" / "11,22,33" / "1-3,7" / "12" → the cell numbers. */
function cellList(key: string): number[] {
  const cells: number[] = [];
  for (const part of key.split(',').map(p => p.trim()).filter(p => p)) {
    const range = part.match(/^(\d+)\s*-\s*(\d+)$/);
    if (range) {
      const [from, to] = [Number(range[1]), Number(range[2])];
      if (to < from || to - from > 10000) throw new Error(`Grid key "${key}": "${part}" is not a range of cells.`);
      for (let c = from; c <= to; c++) cells.push(c);
    } else if (/^\d+$/.test(part)) {
      cells.push(Number(part));
    } else {
      throw new Error(`Grid key "${key}": "${part}" is not a cell number or a range like 110-118.`);
    }
  }
  return cells;
}

/** Parameters may be written as {"12": "4", "9": "Spades"} (parameter id → value) instead of a list. */
function expandRuleParameters(rule: any) {
  if (!rule || typeof rule !== 'object') return;
  const expand = (item: any) => {
    const p = item?.parameters;
    if (p && typeof p === 'object' && !Array.isArray(p)) {
      item.parameters = Object.entries(p).map(([id, value]) => ({id: Number(id), value: value == null ? value : String(value)}));
    }
  };
  (rule.triggers ?? []).forEach(expand);
  // v0.52: the list holds steps, inner rules and blocks
  const items = (list: any[]) => (Array.isArray(list) ? list : []).forEach(item => {
    const kind = itemKind(item);
    if (kind === 'rule') expandRuleParameters(item.rule);
    else if (kind === 'block') items(item.actions);
    else expand(item);
  });
  items(rule.actions);
  (rule.rules ?? []).forEach(expandRuleParameters);
}

export {extractJsonBlock} from './json-block';

/**
 * v0.49: a game file without the rule steps and triggers nobody has chosen yet (`{"id": null, "parameters": []}`,
 * what "Add a step" starts with). The builder keeps such a step on screen while it is being set up; what is
 * saved, played, exported or sent to the AI leaves it out, so a game file never holds one (the engine could not
 * read it before v0.49). Walks the whole file, ways to play and inner rules too. Copies only what changes. v0.52: a
 * "for each row" block's empty where is left out too. v0.57: so is a step's color, icon or sound with nothing picked (its
 * default).
 */
export function withoutEmptySteps<T>(game: T): T {
  const unchosen = (step: any) => !!step && typeof step === 'object' && !Array.isArray(step) && 'id' in step
    && (step.id === null || step.id === undefined || step.id === '') && (step.parameters == null || Array.isArray(step.parameters));
  const walk = (node: any): any => {
    if (Array.isArray(node)) {
      const out = node.map(walk);
      return out.some((item, i) => item !== node[i]) ? out : node;
    }
    if (!node || typeof node !== 'object') return node;
    let out = node;
    for (const [key, value] of Object.entries(node)) {
      let next = walk(value);
      if ((key === 'triggers' || key === 'actions') && Array.isArray(next) && next.some(unchosen)) next = next.filter(step => !unchosen(step));
      if (key === 'parameters' && Array.isArray(next) && next.some(isNothingPicked)) next = next.filter(setting => !isNothingPicked(setting));
      if (next !== value) {
        if (out === node) out = {...node};
        out[key] = next;
      }
    }
    // v0.52: a "for each row" block with no where (or no row name) is written without it
    if (Array.isArray(out.actions) && !out.rule && (out.where === '' || out.as === '')) {
      out = Object.fromEntries(Object.entries(out).filter(([key, value]) => !((key === 'where' || key === 'as') && value === '')));
    }
    return out;
  };
  return walk(game);
}

/** Replaces the contents of the create-game form with the given game data. */
/** Tells whoever follows the builder's game (the variants service) that another game was put in the builder. */
export const gameLoaded = new Subject<void>();

/**
 * @param sameGame The game in the builder, changed (by the AI, by moving cells): its variants stay as they are
 *                 and nobody is told that another game was loaded.
 */
export function applyGameToForm(form: FormGroup, fb: FormBuilder, data: any, sameGame = false) {
  // Clear existing form arrays without emitting events
  const playersArray = form.get('players') as FormArray;
  const rulesArray = form.get('rules') as FormArray;
  const startingDeckArray = form.get('startingDeck') as FormArray;
  const manualTriggersArray = form.get('manualTriggers') as FormArray;

  playersArray.clear({emitEvent: false});
  rulesArray.clear({emitEvent: false});
  startingDeckArray.clear({emitEvent: false});
  manualTriggersArray.clear({emitEvent: false});

  // Push new values without emitting events
  data.players.forEach(player => playersArray.push(createPlayerFormGroup(fb, player), {emitEvent: false}));
  // v0.52: read into one list (a copy: the caller's game is left as it is)
  data.rules.forEach(rule => rulesArray.push(createRuleFormGroup(fb, upgradeRule(JSON.parse(JSON.stringify(rule ?? {})))), {emitEvent: false}));
  data.startingDeck.forEach(card => startingDeckArray.push(createCardFormGroup(fb, card), {emitEvent: false}));
  data.manualTriggers.forEach(trigger => manualTriggersArray.push(createManualTriggerFormGroup(fb, trigger, Array.isArray(data.variables) ? data.variables : []), {emitEvent: false}));

  // Set new values for simple form controls
  form.get('width').setValue(data.width);
  form.get('startingPosition').setValue(Number.isInteger(data.startingPosition) ? data.startingPosition : 0);
  form.get('height').setValue(data.height);
  form.setControl('grid', fb.control(data.grid));
  // What the game uses is added on top by the builder and the server, so a missing list is fine. v0.63: a changed version
  // of the same game keeps what its maker switched on (an AI's answer doesn't know of it)
  const modules: string[] = Array.isArray(data.modules) ? data.modules : [];
  form.get('modules').setValue(sameGame ? [...new Set([...(form.get('modules').value ?? []), ...modules])] : modules);
  form.get('teams').setValue(Array.isArray(data.teams) ? data.teams.filter(t => !t?.solo) : []);
  form.get('cardColumns').setValue(normalizeCardColumns(data.cardColumns));
  form.get('pictures').setValue(normalizePictures(data.pictures));
  // v0.57: the game's own files; an AI's version of the game that says nothing of them leaves them as they are
  if (!sameGame || data.files) form.get('files')?.setValue(normalizeFiles(data.files));
  // v0.59: its own effects (what an AI leaves out stays as it is)
  if (!sameGame || data.effects) form.get('effects')?.setValue(normalizeEffects(data.effects));
  // v0.55: a changed version from the AI that says nothing of the values on the cards leaves them as they are
  if (!sameGame || Array.isArray(data.cardShows)) form.get('cardShows')?.setValue(normalizeCardShows(data.cardShows));
  form.get('variables').setValue(Array.isArray(data.variables)
    ? data.variables.map(v => normalizeVariable(v, data.players))
    : []);

  form.get('permissions').setValue(normalizePermissions(data.permissions));
  form.get('name').setValue(typeof data.name === 'string' ? data.name : '');
  // A changed version of the same game (from the AI) rarely repeats the description: it keeps the one it has
  if (!sameGame || typeof data.description === 'string') {
    form.get('description')?.setValue(typeof data.description === 'string' ? data.description : '');
  }
  if (!sameGame || typeof data.howToPlay === 'string') {
    form.get('howToPlay')?.setValue(typeof data.howToPlay === 'string' ? data.howToPlay : '');
  }
  form.get('appearance').setValue(normalizeAppearance(data.appearance));
  form.get('board')?.setValue(normalizeBoard(data.board));
  form.get('allowUndo').setValue(data.allowUndo === true);
  // v0.58: who may sit where, and what counts for bots that think ahead
  form.get('playersChooseSeats')?.setValue(data.playersChooseSeats === true);
  form.get('botGoal')?.setValue(goalToSave(goalLines(data.botGoal)));
  // v0.53: the warnings marked as safe travel with the game
  form.get('safeChecks')?.setValue(Array.isArray(data.safeChecks) ? data.safeChecks.filter((m: any) => typeof m === 'string') : []);
  form.get('tests').setValue(Array.isArray(data.tests) ? data.tests.filter(t => typeof t?.formula === 'string') : []);
  // v0.45: the game's tables are kept exactly as written (none = no field, so a game without tables is unchanged)
  setTables(form, fb, data.tables);
  // v0.47: the game's own functions, kept the same way (none = no field)
  setFunctions(form, fb, data.functions);
  // v0.60: the game's timers, kept the same way
  setTimers(form, fb, data.timers);
  // v0.61: what this version doesn't know of the file waits beside the form, for the next save
  keepPartsOf(form, data, sameGame);
  // v0.43: the game's variants travel with it (each holds only what differs from the game)
  if (!sameGame) {
    form.get('variants')?.setValue(Array.isArray(data.variants) ? data.variants.filter(v => v && typeof v.id === 'string' && v.id) : []);
    form.get('variantsLabel')?.setValue(typeof data.variantsLabel === 'string' ? data.variantsLabel : '');
    form.get('baseName')?.setValue(typeof data.baseName === 'string' ? data.baseName : '');
  }

  // Emit a single event after all updates are complete
  playersArray.updateValueAndValidity({emitEvent: true});
  rulesArray.updateValueAndValidity({emitEvent: true});
  startingDeckArray.updateValueAndValidity({emitEvent: true});
  manualTriggersArray.updateValueAndValidity({emitEvent: true});
  if (!sameGame) gameLoaded.next();
}

/** The game's own functions (v0.47) live in one control that exists only while the game has functions. */
export function setFunctions(form: FormGroup, fb: FormBuilder, functions: any) {
  const has = Array.isArray(functions) && functions.length > 0;
  const control = form.get('functions');
  if (has) {
    const copy = JSON.parse(JSON.stringify(functions));
    // Before v0.47's end a function wrote its answer's type; the engine works it out now, so it is not kept
    for (const fn of copy) if (fn && typeof fn === 'object') delete fn.answer;
    if (control) control.setValue(copy); else form.addControl('functions', fb.control(copy));
  } else if (control) {
    form.removeControl('functions');
  }
}

/** v0.60: the game's timers live in one control that exists only while the game has timers. */
export function setTimers(form: FormGroup, fb: FormBuilder, timers: any) {
  const has = Array.isArray(timers) && timers.length > 0;
  const control = form.get('timers');
  if (has) {
    const copy = JSON.parse(JSON.stringify(timers));
    if (control) control.setValue(copy); else form.addControl('timers', fb.control(copy));
  } else if (control) {
    form.removeControl('timers');
  }
}

/** The game's tables live in one control that exists only while the game has tables. */
export function setTables(form: FormGroup, fb: FormBuilder, tables: any) {
  const has = Array.isArray(tables) && tables.length > 0;
  const control = form.get('tables');
  if (has) {
    const copy = JSON.parse(JSON.stringify(tables));
    if (control) control.setValue(copy); else form.addControl('tables', fb.control(copy));
  } else if (control) {
    form.removeControl('tables');
  }
}

/**
 * A game as the builder holds it once loaded (v0.44): every list there, variables, permissions and buttons in
 * their full form. What the checker, bots and the variants comparison get for a game the AI wrote, so a short
 * way of writing is never taken for a difference. Cells keep only what they say (no null or false fields), the
 * same for a game from the builder and one from the AI.
 */
export function gameAsBuilt(fb: FormBuilder, data: any): any {
  const form = fb.group({
    rules: fb.array([]), width: 1, height: 1, startingDeck: fb.array([]), cardColumns: [null], pictures: [null], files: [null], effects: [null], cardShows: [null],
    startingPosition: 0, grid: {}, manualTriggers: fb.array([]), players: fb.array([]), modules: [null],
    teams: [[]], variables: [[]], permissions: [null], name: [''], appearance: [{}], board: [null],
    allowUndo: [false], playersChooseSeats: [false], botGoal: [''], tests: [[]], description: [''], safeChecks: [[]],
  });
  if (typeof data.howToPlay === 'string') (form as FormGroup).addControl('howToPlay', fb.control(''));
  applyGameToForm(form, fb, data, true);
  return tidyCells(form.value);
}

/**
 * A game that can be compared with another one part by part: cells carry only what they say (a missing field
 * and a null or false one are the same) and a rule's parameters are in the order of their ids (the engine reads
 * them by id, so the order says nothing). A cell the game doesn't use says only that (v0.44): nobody sees cards
 * there, so who would see them is left out, in saved files and in what the AI gets.
 */
const NOT_FOR_UNUSED = ['visibility', 'visibleTo', 'visibleToTeams'];

export function tidyCells<T extends { grid?: any, rules?: any[] }>(game: T): T {
  const grid: any = {};
  for (const [key, cell] of Object.entries<any>(game.grid ?? {})) {
    const says = Object.entries(cell ?? {}).filter(([, value]) => value != null && value !== false);
    grid[key] = Object.fromEntries(cell?.unused ? says.filter(([name]) => !NOT_FOR_UNUSED.includes(name)) : says);
  }
  const step = (item: any) => Array.isArray(item?.parameters)
    ? {...item, parameters: [...item.parameters].sort((a, b) => Number(a?.id) - Number(b?.id))} : item;
  const item = (i: any): any => {
    switch (itemKind(i)) {
      case 'rule': return {...i, rule: rule(i.rule)};
      case 'block': return {...i, actions: i.actions.map(item)};
      default: return step(i);
    }
  };
  const rule = (r: any): any => ({
    ...r,
    ...(Array.isArray(r?.triggers) ? {triggers: r.triggers.map(step)} : {}),
    ...(Array.isArray(r?.actions) ? {actions: r.actions.map(item)} : {}),
    ...(Array.isArray(r?.rules) ? {rules: r.rules.map(rule)} : {}),
  });
  return {...game, grid, ...(Array.isArray(game.rules) ? {rules: game.rules.map(rule)} : {})};
}

function createParameterFormGroup(fb: FormBuilder, parameter: any): FormGroup {
  return fb.group({
    id: parameter.id,
    value: [parameter.value]
  });
}

/**
 * "each": the name of a table whose rows a rule, step, button, permission line or test runs once for. Kept as
 * written, and only when there is one, so a part without it comes out as before.
 */
export function eachField(part: any): { each?: string } {
  return typeof part?.each === 'string' && part.each.trim() ? {each: part.each} : {};
}

function createActionFormGroup(fb: FormBuilder, action: any): FormGroup {
  return fb.group({
    id: action.id,
    ...eachField(action),
    parameters: fb.array((action.parameters ?? []).map(param => createParameterFormGroup(fb, param)))
  });
}

function createTriggerFormGroup(fb: FormBuilder, trigger: any): FormGroup {
  return fb.group({
    id: trigger.id,
    parameters: fb.array((trigger.parameters ?? []).map(param => createParameterFormGroup(fb, param)))
  });
}

/**
 * A rule's form (v0.52: read into one list first, see upgradeRule): its "actions" FormArray holds its items in
 * order, each one form group: a step, `{rule: <rule form>}` or a block `{each, where, actions: [...]}`.
 * "otherwise" is a control only while it is on, so a rule without it comes out as before.
 */
export function createRuleFormGroup(fb: FormBuilder, rule: any): FormGroup {
  upgradeRule(rule);
  return fb.group({
    // v0.43: a rule keeps its id (a variant names the rule it changes by it); a rule made here gets one when needed
    ...(Number.isInteger(rule.id) ? {id: rule.id} : {}),
    description: rule.description ?? '',
    finishFirst: !!rule.finishFirst,
    ...(rule.otherwise === true ? {otherwise: true} : {}),
    ...eachField(rule),
    ...(typeof rule.as === 'string' && rule.as.trim() ? {as: rule.as.trim()} : {}),
    triggers: fb.array((rule.triggers ?? []).map(trigger => createTriggerFormGroup(fb, trigger))),
    actions: fb.array((rule.actions ?? []).map(item => createItemFormGroup(fb, item))),
  });
}

/** One item of a rule's list (v0.52): a step, an inner rule or a "for each row" block. */
export function createItemFormGroup(fb: FormBuilder, item: any): FormGroup {
  switch (itemKind(item)) {
    case 'rule':
      return fb.group({rule: createRuleFormGroup(fb, item.rule)});
    case 'block':
      if (item.atOnce === true && item.each == null && typeof item.where === 'string' && item.where.trim())
        // it has no rows to pick from: a condition on it is an inner rule's around it (the Condition trigger), as code writes it (an if)
        return createItemFormGroup(fb, {rule: {
          triggers: [{id: 8, parameters: [{id: 13, value: item.where.trim()}]}], actions: [{...item, where: null}],
        }});
      if (item.atOnce === true && item.each == null) // v0.56: a plain "at the same time" part has no table
        return fb.group({atOnce: true, actions: fb.array((item.actions ?? []).map((inner: any) => createItemFormGroup(fb, inner)))});
      return fb.group({
        ...(item.atOnce === true ? {atOnce: true} : {}),
        each: item.each ?? '',
        as: typeof item.as === 'string' ? item.as.trim() : '',
        where: typeof item.where === 'string' ? item.where : '',
        actions: fb.array((item.actions ?? []).map((inner: any) => createItemFormGroup(fb, inner))),
      });
    default:
      return createActionFormGroup(fb, item);
  }
}

/** A copy of a rule (or an inner rule) as a new form, for Duplicate: the same, but no rule keeps its id. */
export function copyRuleFormGroup(fb: FormBuilder, rule: any): FormGroup {
  return createRuleFormGroup(fb, withoutRuleIds(rule));
}

/** A copy of one item of a list (a step, an inner rule, a block), for Duplicate. */
export function copyItemFormGroup(fb: FormBuilder, item: any): FormGroup {
  return createItemFormGroup(fb, withoutRuleIds({actions: [item]}).actions[0]);
}

/**
 * A deck card is one control (like the cards the builder adds), with its own name and picture if it has them and
 * any card values typed by hand.
 */
function createCardFormGroup(fb: FormBuilder, card: any): FormControl {
  const values = card.values && typeof card.values === 'object' && Object.keys(card.values).length
    ? Object.fromEntries(Object.entries(card.values).map(([id, value]) => [id, String(value)]))
    : undefined;
  const out: any = {value: card.value, suit: card.suit};
  if (typeof card.name === 'string' && card.name.trim()) out.name = card.name.trim();
  if (typeof card.face === 'string' && card.face.trim()) out.face = card.face.trim();
  if (canBeBehind(card.behind)) out.behind = card.behind;
  if (typeof card.showName === 'boolean') out.showName = card.showName;
  if (values) out.values = values;
  return fb.control(out);
}

function createManualTriggerFormGroup(fb: FormBuilder, trigger: any, variables: any[]): FormGroup {
  return fb.group({
    id: trigger.id,
    name: trigger.name,
    description: trigger.description,
    // (a list entry may be text such as "me.Hand": kept as written)
    visibleTo: fb.array(trigger.visibleTo || []),
    ...eachField(trigger),
    availableWhen: trigger.availableWhen ?? '',
    shownWhen: trigger.shownWhen ?? '',
    whenUnavailable: trigger.whenUnavailable ?? 0,
    botsPress: trigger.botsPress ?? 0,
    // v0.49: made at once for a missing name, until someone approves it (only when set, so a file stays as it was)
    ...(trigger.madeForYou === true ? {madeForYou: true} : {}),
    // Player-action fields only when the game has them, so a plain button stays as it was
    ...Object.fromEntries(Object.entries(compactActionFields(trigger, variables)).map(([key, value]) => [key, fb.control(value)])),
  });
}

/**
 * The player-action fields of a manual trigger (v0.38), smallest form: a field at its default is left out, so a
 * plain button saves exactly as before and AI replies stay short. Used when a game is read and when the Player
 * actions page applies. variables: the game's variables, so a Cell pick drops its counts.
 */
export function compactActionFields(trigger: any, variables: any[] = []): any {
  const out: any = {};
  const startsWith = Number(trigger?.startsWith) || 0;
  if (startsWith) out.startsWith = startsWith;
  const keys = compactKeys(trigger?.keys);
  if (keys.length) out.keys = keys;
  if (keys.length && trigger?.hideKeys === true) out.hideKeys = true;
  const picks = (Array.isArray(trigger?.picks) ? trigger.picks : []).map((p: any) => compactPick(p, variables));
  if (picks.length) out.picks = picks;
  const readyWhen = String(trigger?.readyWhen ?? '').trim();
  if (readyWhen) out.readyWhen = readyWhen;
  if (trigger?.alwaysConfirm === true) out.alwaysConfirm = true;
  return out;
}

/**
 * v0.62: an action's keys, each once, with the cells it taps only when it names some (numbers, or text such as "me.Hand"). A key
 * alone, without its {"key": ...}, is one too.
 */
export function compactKeys(keys: any): any[] {
  const out: any[] = [];
  for (const entry of [keys ?? []].flat()) {
    const key = writtenKey(typeof entry === 'object' ? entry?.key : entry);
    if (!key || out.some(k => k.key === key)) continue;
    const taps = [entry?.taps ?? []].flat().map((cell: any) => typeof cell === 'string' && /^\s*\d+\s*$/.test(cell) ? Number(cell) : cell)
      .filter((cell: any, i: number, all: any[]) => (Number.isInteger(cell) || (typeof cell === 'string' && cell.trim())) && all.indexOf(cell) === i);
    out.push({key, ...(taps.length ? {taps} : {})});
  }
  return out;
}

/**
 * One pick without its defaults (any cell, any card, exactly one, no prompt, shown to the player). Its variable is
 * always kept; a pick from an older game (with "what" and no variable) comes out without one, and the Player
 * actions page asks for its name.
 */
export function compactPick(pick: any, variables: any[] = []): any {
  const out: any = {};
  const variable = pick?.variable === null || pick?.variable === undefined || pick?.variable === ''
    ? NaN : Number(pick.variable);
  if (Number.isInteger(variable)) out.variable = variable;
  const isCell = (variables ?? []).some((v: any) => Number(v?.id) === variable && Number(v?.type) === 6);
  // A source may be text such as "me.Hand" (kept as written, in place); anything else must be a whole number
  const from = (Array.isArray(pick?.from) ? pick.from : [])
    .map((f: any) => typeof f === 'string' && f.trim() && isNaN(Number(f)) ? f : Number(f)).filter((f: any) => typeof f === 'string' || Number.isInteger(f));
  if (from.length) out.from = from;
  const which = String(pick?.which ?? '').trim();
  if (which) out.which = which;
  // How many only matters for cards: a cell pick is always one cell
  if (!isCell) {
    const count = (value: any) => value === null || value === undefined || value === '' || isNaN(Number(value))
      ? 1 : Math.max(0, Math.round(Number(value)));
    const min = count(pick?.min), max = count(pick?.max);
    if (min !== 1) out.min = min;
    if (max !== 1) out.max = max;
  }
  const prompt = String(pick?.prompt ?? '').trim();
  if (prompt) out.prompt = prompt;
  const reason = String(pick?.reason ?? '').trim();
  if (reason) out.reason = reason; // v0.56
  if (pick?.glow === false) out.glow = false;
  return out;
}

function createPlayerFormGroup(fb: FormBuilder, player: any): FormGroup {
  return fb.group({
    id: player.id,
    role: player.role,
    description: player.description,
    // (a file that leaves it out means the bottom seat, as the engine reads it; null would not load there)
    perspective: player.perspective ?? PerspectiveEnum.Bottom,
    teamId: player.teamId ?? null,
    // v0.49: kept only while set (approving it takes it out of the file)
    ...(player.madeForYou === true ? {madeForYou: true} : {}),
  });
}

/**
 * Fills in the optional parts of a variable definition (options, visibility) and turns a starting value
 * given by name (a choice name, a player role) into the id the builder's dropdowns use.
 */
function normalizeVariable(v: any, players: any[]): any {
  const options: any[] = Array.isArray(v.options) ? v.options : [];
  const byName = (list: any[], name: string, key: string) =>
    list.find(x => String(x.id) === name || String(x[key]).toLowerCase() === name.toLowerCase());
  let initialValue = v.initialValue == null ? null : String(v.initialValue).trim();
  if (initialValue) {
    // (A card variable's value is a text or a formula about the card, kept as written.)
    if (v.type === 2 && v.scope !== 3) initialValue = String(byName(options, initialValue, 'name')?.id ?? initialValue);
    if (v.type === 3) initialValue = String(byName(players, initialValue, 'role')?.id ?? initialValue);
    if (v.type === 4) {
      const parts = initialValue.split(',').map(p => p.trim()), found = parts.map(p => byName(players, p, 'role'));
      // (v0.61: a formula keeps its commas and names: list(North, South).random(1). "North (dealer), South" are players)
      if (!initialValue.includes('(') || found.every(p => p)) initialValue = parts.map((p, i) => String(found[i]?.id ?? p)).join(',');
    }
  }
  return {
    ...v,
    initialValue,
    options,
    exceptions: v.scope === 3 ? (Array.isArray(v.exceptions) ? v.exceptions : []) : undefined,
    visibility: {
      // A card variable is shown to everyone (when they point at a card) or to nobody.
      audiences: v.scope === 3 ? ((v.visibility?.audiences ?? [0]).includes(0) ? [0] : []) : v.visibility?.audiences ?? [0],
      playerIds: v.visibility?.playerIds ?? [],
      teamIds: v.visibility?.teamIds ?? [],
    },
  };
}

/** Removes // line comments and /* block comments *\/ that are outside of strings. */
function stripJsonComments(text: string): string {
  let out = '';
  let inString = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    const next = text[i + 1];
    if (inString) {
      out += c;
      if (c === '\\') {
        out += next ?? '';
        i++;
      } else if (c === '"') {
        inString = false;
      }
    } else if (c === '"') {
      inString = true;
      out += c;
    } else if (c === '/' && next === '/') {
      while (i < text.length && text[i] !== '\n') i++;
      out += '\n';
    } else if (c === '/' && next === '*') {
      i += 2;
      while (i < text.length && !(text[i] === '*' && text[i + 1] === '/')) i++;
      i++;
    } else {
      out += c;
    }
  }
  return out;
}

/** Removes commas that directly precede } or ] (outside of strings). */
function removeTrailingCommas(text: string): string {
  let out = '';
  let inString = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (inString) {
      out += c;
      if (c === '\\') {
        out += text[i + 1] ?? '';
        i++;
      } else if (c === '"') {
        inString = false;
      }
      continue;
    }
    if (c === '"') {
      inString = true;
    } else if (c === ',') {
      let j = i + 1;
      while (j < text.length && /\s/.test(text[j])) j++;
      if (text[j] === '}' || text[j] === ']') continue;
    }
    out += c;
  }
  return out;
}

/** Keeps only the appearance fields CGE knows, as strings; anything else is dropped. */
function normalizeAppearance(value: any): Appearance {
  const pick = (v: any) => (typeof v === 'string' && v.trim() ? v.trim() : null);
  if (!value || typeof value !== 'object') return {};
  const look: Appearance = {
    theme: pick(value.theme), table: pick(value.table), cardBack: pick(value.cardBack),
    cardFace: pick(value.cardFace), animationSpeed: pick(value.animationSpeed),
  };
  // v0.57: only what is set, so a game that sets none of it is written as before
  if (Number.isFinite(value.tableShade)) look.tableShade = Math.min(90, Math.max(0, Math.round(value.tableShade)));
  if (pick(value.music)) look.music = pick(value.music);
  if (value.cardZoom === false) look.cardZoom = false;
  const sounds = Object.entries(value.sounds && typeof value.sounds === 'object' ? value.sounds : {}).filter(([, sound]) => pick(sound));
  if (sounds.length) look.sounds = Object.fromEntries(sounds.map(([event, sound]) => [event, pick(sound)!]));
  const animations = normalizeAnimations(value.animations);
  if (animations) look.animations = animations;
  return look;
}
