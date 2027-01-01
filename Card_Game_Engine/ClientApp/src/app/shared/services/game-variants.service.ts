import {Injectable, inject, signal} from '@angular/core';
import {FormArray, FormBuilder, FormControl, FormGroup} from '@angular/forms';
import {applyGameToForm, gameLoaded, parseGameJson, withoutEmptySteps} from '../../create-game/import-rules/game-json';
import {changesKept, keepParts, keptParts, withKeptParts} from '../files/kept-parts';
import {ConfigService} from './config.service';
import {everyRule} from '../../_reusable-components/rule/namespace/rule-items';

/** One other way to play a game: its changes hold only what differs from the game (the server works them out). */
export interface GameVariant {
  id: string;
  name: string;
  description?: string | null;
  changes?: any;
}

/** The variant that is open: the game it belongs to, and where each cell of that is in it. */
export interface OpenWay {
  id: string;
  base: any;
  places: Record<number, number> | null;
}

/** What moving cells gave (POST api/cells/move). */
export interface CellMoveResult {
  game: any | null;
  problems: string[];
  unsure: string[];
  places: Record<number, number>;
}

/** One change to the board on the Board page (v0.54, Engine/Cells/BoardEdit.cs says what each means). */
export interface BoardChange {
  kind: 'move' | 'replace' | 'resize' | 'merge' | 'split' | 'insertRow' | 'insertColumn' | 'removeRow' | 'removeColumn';
  cell?: number;
  to?: number;
  first?: number;
  last?: number;
}

/** What such a change gave: also a line for the person, the cell to have picked, and the cell it changed places with. */
export interface BoardEditResult extends CellMoveResult {
  said: string;
  selected: number | null;
  took: number | null;
}

/** One place a named thing is used (v0.48): in words, and where it is in the game file (a JSON pointer). */
export interface NamePlace {
  where: string;
  pointer: string;
}

/**
 * A named thing of the game (POST api/names/uses): kind is variable, function, table, column, choice, player,
 * team, button or cell; of is a column's table or a choice's variable.
 */
export interface NamedThing {
  kind: string;
  name: string;
  of?: string | null;
  id?: number | null;
  places: NamePlace[];
  /** Where it is defined in the game file ("/variables/3"): where "go to definition" goes. */
  at?: string;
}

/** A rename: the thing of that kind named from takes the name to (of: a column's table, a choice's variable). */
export interface NameChange {
  kind: string;
  from: string;
  to: string;
  of?: string | null;
}

/** What a rename or a duplicate gave (game null: nothing was changed, problems say why). */
export interface NameChangeResult {
  game: any | null;
  problems: string[];
  unsure: string[];
  changed: number;
}

/**
 * Renames one after the other that never land on a name still in use (v0.49 review). Swapping two names (Bid to
 * Bet, Bet to Bid) or a chain (Bid to Bet, Bet to Wager) in one Apply was refused at its first step ("there is
 * already a variable named Bet") while the page still took the new names, so the formulas silently named the
 * other thing. Where renames of one kind meet, each first takes a passing name, then its new one. Uncounted: the
 * passing steps (each place is counted once, at its last step).
 */
export function renameSteps(changes: NameChange[]): { steps: (NameChange & { uncounted?: boolean })[], temps: Map<string, string> } {
  const key = (c: NameChange) => `${c.kind}|${(c.of ?? '').trim().toLowerCase()}`;
  const low = (s: string) => (s ?? '').trim().toLowerCase();
  const groups = new Map<string, NameChange[]>();
  for (const c of changes) groups.set(key(c), [...(groups.get(key(c)) ?? []), c]);
  const steps: (NameChange & { uncounted?: boolean })[] = [];
  const temps = new Map<string, string>();
  const done = new Set<string>();
  let n = 0;
  for (const c of changes) {
    const k = key(c);
    if (done.has(k)) continue;
    done.add(k);
    const group = groups.get(k)!;
    const meets = group.some(a => group.some(b => a !== b && low(a.to) === low(b.from)));
    if (!meets) {
      steps.push(...group);
      continue;
    }
    // One word of letters only, so it is a legal name for every kind (a function's too)
    const passing = group.map(g => ({g, temp: `${g.from.replace(/[^\p{L}\p{N}_]/gu, '')}zzrenaming${++n}`}));
    for (const {g, temp} of passing) steps.push({...g, to: temp, uncounted: true});
    for (const {g, temp} of passing) {
      steps.push({...g, from: temp});
      temps.set(temp, g.to);
    }
  }
  return {steps, temps};
}

const VARIANT_KEYS = ['variants', 'variantsLabel', 'baseName'];

function without(game: any, keys: string[]): any {
  const copy = {...game};
  for (const key of keys) delete copy[key];
  return copy;
}

/**
 * Game variants in the builder (v0.43). The builder always edits one full game: the game itself, or the game one
 * variant plays. A variant is saved as its differences from the game, which only the server works out
 * (api/variants): opening a variant asks for its full game, leaving it asks for the differences.
 *
 * The form always carries the file's variants, their label and the game's own name among them. While a variant is
 * open, `base` keeps the game itself and `places` says where each of its cells is now, so a variant on another
 * board saves which cells moved and repeats none of the game's rules.
 */
@Injectable({providedIn: 'root'})
export class GameVariantsService {
  private config = inject(ConfigService);
  private fb = inject(FormBuilder);

  /** The variant open in the builder ('' = the game itself). */
  readonly editing = signal('');
  /** What the server said when the open variant was laid over the game (the game changed where it does too...). */
  readonly warnings = signal<string[]>([]);
  /** Why the last thing asked could not be done. */
  readonly problems = signal<string[]>([]);
  readonly busy = signal(false);

  /** The game itself, while a variant is open. */
  private base: any = null;
  /** Where each cell of the game is in the open variant (null: not known, the variant spells its board out). */
  private places: Record<number, number> | null = null;
  private loading = false;
  /**
   * The variant the room plays, when that changed since the builder last looked (null: nothing to follow). The
   * host picks it in the lobby; back in the builder the same variant opens (`followRoom`).
   */
  readonly roomVariant = signal<string | null>(null);
  private roomPlayed = '';

  constructor() {
    // Another game was put in the builder: it starts at the game itself
    gameLoaded.subscribe(() => {
      if (this.loading) return;
      this.roomVariant.set(null);
      this.editing.set('');
      this.warnings.set([]);
      this.problems.set([]);
      this.base = null;
      this.places = null;
    });
  }

  /** The room plays this variant ('' = the game itself). `again`: say so even if it is the one already known. */
  roomPlays(id: string, again = false) {
    if (this.awaited !== null && id !== this.awaited) return;
    if (id === this.roomPlayed && !again) return;
    this.roomPlayed = id;
    this.roomVariant.set(id);
  }

  /**
   * v0.63: a game is on its way to the room, which plays the game itself until this variant is picked there (null: it is).
   * What the room plays until then is nobody's choice, so the builder doesn't follow it.
   */
  awaited: string | null = null;

  /** Opens the variant the room switched to, if the game in the builder has it. True when another one opened. */
  async followRoom(form: FormGroup): Promise<boolean> {
    const id = this.roomVariant();
    if (id === null || this.busy()) return false;
    // Not this game's (or its file is still on its way after a reload): keep it until the game is loaded
    if (id !== '' && !this.list(form).some(v => v.id === id)) return false;
    this.roomVariant.set(null);
    return id !== this.editing() && this.open(form, id);
  }

  /**
   * While a variant is open: the game itself and where each of its cells is in the variant (v0.44: the AI is
   * given the open variant to start from, and what it writes is saved against the game itself). Null otherwise.
   */
  opened(): { base: any, places: Record<number, number> | null } | null {
    return this.editing() !== '' && this.base ? {base: this.base, places: this.places} : null;
  }

  /** v0.63: the full game of a variant of this file (null: it can't be made). */
  async gameOf(file: any, id: string): Promise<any | null> {
    return (await this.post('variants/resolve', {game: file, variant: id}))?.game ?? null;
  }

  /** v0.63: what is beside the game on screen while a variant is open, to come back to just that (`cameBack`). */
  openWay(): OpenWay | null {
    return this.editing() !== '' && this.base ? {id: this.editing(), base: this.base, places: this.places} : null;
  }

  /** The builder's form holds the full game of this variant again (null: the game itself), as it was when `openWay` was asked. */
  cameBack(way: OpenWay | null) {
    this.base = way?.base ?? null;
    this.places = way?.places ?? null;
    this.editing.set(way?.id ?? '');
  }

  list(form: FormGroup): GameVariant[] {
    return form.get('variants')?.value ?? [];
  }

  /** The game on screen as one game (no variants): what the checker, Simulate and moving cells work on. */
  shown(form: FormGroup): any {
    return without(form.value, VARIANT_KEYS);
  }

  /**
   * The whole file, for Save & play, export, My games and the Library: the game itself with every variant as its
   * differences, and what its file holds that this version doesn't know. Null when the open variant's differences
   * could not be worked out (see `problems`).
   */
  async file(form: FormGroup): Promise<any | null> {
    // v0.49: a step or trigger still being set up (nothing chosen yet) stays on screen but is never saved or sent
    const file = await this.fileAsIs(form);
    return file && withKeptParts(form, withoutEmptySteps(file));
  }

  /**
   * The whole file as the builder holds it, steps being set up included: for the round trips that load the game
   * back into the builder (opening a way to play, moving cells, renames), so a half-made step stays on screen.
   */
  private async fileAsIs(form: FormGroup): Promise<any | null> {
    const variants = this.list(form);
    if (variants.length === 0) return without(form.value, VARIANT_KEYS);
    this.stampIds(form);
    const shown = form.value;
    if (this.editing() === '') return shown;

    const result = await this.post('variants/diff', {
      game: this.base, other: without(shown, VARIANT_KEYS), cells: this.places ?? {},
    });
    if (!result?.changes) {
      this.problems.set(result?.problems?.length ? result.problems : ['The variant could not be saved. Is the server reachable?']);
      return null;
    }
    const updated = variants.map(v => v.id === this.editing() ? {...v, changes: changesKept(form, v.changes, result.changes)} : v);
    form.get('variants')!.setValue(updated, {emitEvent: false});
    this.base = result.game;
    this.problems.set([]);
    return {...result.game, variants: updated, variantsLabel: shown.variantsLabel, baseName: shown.baseName};
  }

  /** Opens the game itself ('') or one of its variants in the builder; the one that was open is saved first. */
  async open(form: FormGroup, id: string): Promise<boolean> {
    if (id === this.editing() || this.busy()) return false;
    this.busy.set(true);
    try {
      const file = await this.fileAsIs(form);
      if (!file) return false;
      let game = file;
      let warnings: string[] = [];
      let places: Record<number, number> | null = null;
      if (id !== '') {
        const result = await this.post('variants/resolve', {game: file, variant: id});
        if (!result?.game) {
          this.problems.set(result?.problems?.length ? result.problems : ['The variant could not be opened.']);
          return false;
        }
        game = {...result.game, variants: file.variants, variantsLabel: file.variantsLabel, baseName: file.baseName};
        warnings = result.warnings ?? [];
        places = result.places ?? null;
      }
      this.load(form, game);
      this.base = id === '' ? null : without(file, VARIANT_KEYS);
      this.places = places;
      this.editing.set(id);
      this.warnings.set(warnings);
      this.problems.set([]);
      return true;
    } finally {
      this.busy.set(false);
    }
  }

  /** A new variant, starting as a copy of what is on screen, opened at once. */
  async add(form: FormGroup, name: string): Promise<boolean> {
    name = name.trim();
    if (!name) return false;
    const variants = this.list(form);
    const slug = name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'variant';
    let id = slug;
    for (let n = 2; variants.some(v => v.id === id); n++) id = `${slug}-${n}`;

    // What is on screen becomes the new variant: its differences from the game (none, when the game is on screen)
    let changes: any = {};
    if (this.editing() !== '') {
      const file = await this.fileAsIs(form);
      if (!file) return false;
      changes = structuredClone(this.list(form).find(v => v.id === this.editing())?.changes ?? {});
    }
    form.get('variants')!.setValue([...this.list(form), {id, name, changes}]);
    return this.open(form, id);
  }

  rename(form: FormGroup, id: string, name: string, description?: string) {
    form.get('variants')!.setValue(this.list(form).map(v => v.id === id
      ? {...v, name: name.trim() || v.name, description: description?.trim() || undefined}
      : v));
  }

  /** Takes a variant out. The open one: the builder goes back to the game itself, without saving the variant. */
  remove(form: FormGroup, id: string) {
    if (id === this.editing()) this.leaveWithoutSaving(form);
    form.get('variants')!.setValue(this.list(form).filter(v => v.id !== id));
  }

  /**
   * Drops what the open variant changes: all of it, or one part ("rules", "players", "board"...). The variant
   * is shown again as the game gives it.
   */
  async backToTheGames(form: FormGroup, part?: string): Promise<boolean> {
    const id = this.editing();
    if (id === '') return false;
    const file = await this.fileAsIs(form);
    if (!file) return false;
    const variants = (file.variants as GameVariant[]).map(v => {
      if (v.id !== id) return v;
      const changes = part ? without(v.changes ?? {}, [part, part + 'Order', ...(part === 'grid' ? ['cells', 'width', 'height'] : [])]) : {};
      return {...v, changes};
    });
    this.leaveWithoutSaving(form);
    form.get('variants')!.setValue(variants);
    return this.open(form, id);
  }

  /** The open variant becomes a game of its own: what is on screen, with no variants and no tie to the game. */
  makeIndependent(form: FormGroup) {
    const variant = this.list(form).find(v => v.id === this.editing());
    if (!variant) return;
    const game = this.shown(form);
    const name = (game.name ?? '').trim();
    this.load(form, {...game, name: name ? `${name} (${variant.name})` : variant.name, variants: []});
    this.editing.set('');
    this.base = null;
    this.places = null;
    this.warnings.set([]);
  }

  /** What the open variant changes, in words, one line per part of the game. Null when it can't be worked out. */
  async whatDiffers(form: FormGroup): Promise<{ part: string, text: string }[] | null> {
    const id = this.editing();
    const file = await this.fileAsIs(form);
    if (!file || id === '') return null;
    return describeChanges((file.variants as GameVariant[]).find(v => v.id === id)?.changes ?? {});
  }

  /**
   * Moves cells of the game on screen, or gives the board a new size (cells keep their row and column): every
   * rule, button, permission line and test that names a moved cell follows. The server does it (api/cells/move).
   */
  async moveCells(form: FormGroup, moves: Record<number, number>, width?: number, height?: number): Promise<CellMoveResult | null> {
    return this.changeCells(form, 'cells/move', {moves, width, height});
  }

  /** One change a person makes on the Board page (POST api/cells/edit): what names a cell follows, as in a move. */
  async editBoard(form: FormGroup, change: BoardChange): Promise<BoardEditResult | null> {
    return this.changeCells<BoardEditResult>(form, 'cells/edit', {change});
  }

  private async changeCells<T extends CellMoveResult>(form: FormGroup, path: string, what: object): Promise<T | null> {
    // The game itself with variants: the whole file goes, so the server keeps every variant right (one on the
    // game's own board gets the same move, one on a board of its own stays as it was)
    const whole = this.editing() === '' && this.list(form).length > 0;
    const game = whole ? await this.fileAsIs(form) : this.shown(form);
    const result: T | null = await this.post(path, {game, ...what});
    if (!result?.game) return result;
    this.load(form, result.game, true);
    if (whole && Array.isArray(result.game.variants)) form.get('variants')!.setValue(result.game.variants);
    // Follow the cells of the game itself through the move
    if (this.places) {
      const next: Record<number, number> = {};
      for (const [cell, now] of Object.entries(this.places)) {
        const then = result.places?.[now];
        if (then !== undefined) next[Number(cell)] = then;
      }
      this.places = next;
    }
    return result;
  }

  /** Where the open way to play has each cell of the game now (null: no way is open). */
  placesNow(): Record<number, number> | null {
    return this.places && {...this.places};
  }

  /** The game as it was before a move, or after it (Undo and Redo on the Board page). */
  restore(form: FormGroup, game: any, places: Record<number, number> | null) {
    this.load(form, game, true);
    if (Array.isArray(game.variants) && form.get('variants')) form.get('variants')!.setValue(game.variants);
    this.places = places;
  }

  /** Where each cell is named (POST api/cells/uses), by cell number. */
  async cellUses(form: FormGroup): Promise<Record<number, string[]>> {
    return await this.post('cells/uses', this.shown(form)) ?? {};
  }

  // ---- Named things (v0.48): where each is used, renaming one everywhere, duplicating one

  /** Every named thing of the game shown, with the places that use it (POST api/names/uses). Null: not reached. */
  async nameUses(form: FormGroup): Promise<NamedThing[] | null> {
    return await this.post('names/uses', this.shown(form));
  }

  /**
   * Gives things new names and every formula that names them follows (POST api/names/rename), one after the
   * other, then loads the game. The game itself with variants goes whole, so its ways to play follow too.
   */
  async renameNames(form: FormGroup, changes: NameChange[]): Promise<NameChangeResult> {
    const {steps, temps} = renameSteps(changes);
    const result = await this.changeNames(form, steps.map(s => ({path: 'names/rename', ...s})));
    // A name only passed through on its way never shows: "Bidzzrenaming1" reads as the name it became
    let back = (text: string) => text;
    for (const [temp, final] of temps) {
      const previous = back;
      back = text => previous(text).split(temp).join(final);
    }
    return {...result, unsure: result.unsure.map(back), problems: result.problems.map(back)};
  }

  /** Adds a copy of a variable or function right after it (POST api/names/duplicate) and loads the game. */
  async duplicate(form: FormGroup, kind: string, from: string, to: string): Promise<NameChangeResult> {
    return this.changeNames(form, [{path: 'names/duplicate', kind, from, to}]);
  }

  private async changeNames(form: FormGroup, steps: (NameChange & { path: string, uncounted?: boolean })[]): Promise<NameChangeResult> {
    const whole = this.editing() === '' && this.list(form).length > 0;
    let game = whole ? await this.fileAsIs(form) : this.shown(form);
    const unsure: string[] = [];
    let changed = 0;
    for (const {path, uncounted, ...change} of steps) {
      const result: NameChangeResult | null = await this.post(path, {game, ...change});
      if (!result) return {game: null, problems: ['The server could not be reached, so nothing was changed.'], unsure: [], changed: 0};
      if (!result.game) return result;
      game = result.game;
      unsure.push(...(result.unsure ?? []));
      if (!uncounted) changed += result.changed ?? 0;
    }
    if (steps.length === 0) return {game, problems: [], unsure, changed};
    this.load(form, game, true);
    if (whole && Array.isArray(game.variants)) form.get('variants')!.setValue(game.variants);
    return {game, problems: [], unsure, changed};
  }

  // ---- v0.49: a thing made for a missing name while a way to play is open goes into the whole game

  /**
   * While a way to play is open the builder shows its full game, and what is changed there is saved as the way's
   * differences. A thing made for a missing name belongs to the whole game (a rule naming it in one way would
   * break the others): it is put into the game itself too, so the way's differences don't hold it and every way
   * has it. `change` writes it into a game file (JSON, in place). Nothing to do while the game itself is open.
   */
  alsoInGame(change: (game: any) => void) {
    if (this.editing() !== '' && this.base) change(this.base);
  }

  /** The ids a list's parts have in the game itself and in every way to play's changes (a new part takes none). */
  idsElsewhere(form: FormGroup, list: string): number[] {
    const parts = [
      ...(this.editing() !== '' && Array.isArray(this.base?.[list]) ? this.base[list] : []),
      ...this.list(form).flatMap(v => Array.isArray(v.changes?.[list]) ? v.changes[list] : []),
    ];
    return parts.map(p => Number(p?.id)).filter(id => Number.isFinite(id));
  }

  // ---- inside

  private leaveWithoutSaving(form: FormGroup) {
    if (this.editing() === '' || !this.base) return;
    const {variants, variantsLabel, baseName} = form.value;
    this.load(form, {...this.base, variants, variantsLabel, baseName});
    this.editing.set('');
    this.base = null;
    this.places = null;
    this.warnings.set([]);
  }

  /** The builder's own game again: as another of its ways to play, or as the server changed it. */
  private load(form: FormGroup, game: any, sameGame = false) {
    this.loading = true;
    const kept = keptParts(form);
    try {
      applyGameToForm(form, this.fb, parseGameJson(JSON.stringify(game)), sameGame);
      keepParts(form, kept);
    } finally {
      this.loading = false;
    }
  }

  /**
   * Rules, permission lines and tests made in the builder get their id here, once the game has variants: a
   * variant names the part it changes by its id, so ids must not change between two saves.
   */
  private stampIds(form: FormGroup) {
    const groups: FormGroup[] = [];
    // v0.52: inner rules sit in a rule's list ({rule: ...}), inside its blocks too
    const items = (list: FormArray | null) => list?.controls.forEach(item => {
      if (item.get('rule')) rule(item.get('rule') as FormGroup);
      else if (item.get('actions')) items(item.get('actions') as FormArray);
    });
    const rule = (group: FormGroup) => {
      groups.push(group);
      items(group.get('actions') as FormArray);
    };
    (form.get('rules') as FormArray).controls.forEach(r => rule(r as FormGroup));
    // Numbers the game itself or any variant uses are never given again: a variant's own rule 6 and a new
    // rule 6 of the game would be taken for the same rule
    const baseRules: any[] = [];
    const walk = (rules: any[]) => baseRules.push(...everyRule(rules));
    walk(this.base?.rules);
    const changes: any[] = this.list(form).map(v => v.changes ?? {});
    changes.forEach(c => walk(c.rules));
    let next = Math.max(0, ...groups.map(g => g.get('id')?.value ?? 0), ...baseRules.map(r => r?.id ?? 0)) + 1;
    for (const group of groups) {
      if (Number.isInteger(group.get('id')?.value)) continue;
      group.addControl('id', new FormControl(next++), {emitEvent: false});
    }

    const stamp = (list: any[], taken: any[]) => {
      let free = Math.max(0, ...list.map(p => p.id ?? 0), ...(taken ?? []).map(p => p.id ?? 0)) + 1;
      return list.some(p => !Number.isInteger(p.id)) ? list.map(p => Number.isInteger(p.id) ? p : {...p, id: free++}) : null;
    };
    const permissions = form.get('permissions')!.value;
    const entries = stamp(permissions?.entries ?? [],
      [...(this.base?.permissions?.entries ?? []), ...changes.flatMap(c => c.permissions?.entries ?? [])]);
    if (entries) form.get('permissions')!.setValue({...permissions, entries}, {emitEvent: false});
    const tests = stamp(form.get('tests')!.value ?? [], [...(this.base?.tests ?? []), ...changes.flatMap(c => c.tests ?? [])]);
    if (tests) form.get('tests')!.setValue(tests, {emitEvent: false});
  }

  private async post(path: string, body: any): Promise<any | null> {
    try {
      const response = await fetch(`${this.config.baseUrl}/api/${path}`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(body),
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      return await response.json();
    } catch (e) {
      console.warn(`api/${path} failed`, e);
      return null;
    }
  }
}

const PARTS: Record<string, [string, string]> = {
  rules: ['Rules', 'rule'], players: ['Players', 'player'], teams: ['Teams', 'team'], variables: ['Variables', 'variable'],
  manualTriggers: ['Buttons and player actions', 'button'], tests: ['Tests', 'test'], cardShows: ['Values on the cards', 'value'],
  timers: ['Timers', 'timer'],
};
const NAMES: Record<string, string> = {
  grid: 'Cells', startingDeck: 'Deck', startingPosition: 'Where the deck starts', permissions: 'Permissions',
  appearance: 'Look', board: 'Table size', pictures: 'Pictures', cardColumns: 'Rank, Suit and Color', name: 'Name',
  modules: 'Features', allowUndo: 'Undo', playersChooseSeats: 'Who chooses the seats', botGoal: 'What counts for bots',
  effects: 'Effects', files: 'Files',
};

/** A variant's changes as lines a person can read: "Rules: 2 changed, 1 only here, 1 taken out". */
export function describeChanges(changes: any): { part: string, text: string }[] {
  const lines: { part: string, text: string }[] = [];
  const counts = (list: any[]) => {
    const all = (items: any[]): any[] => items.flatMap(i => [i, ...all(i?.rules ?? [])]);
    const flat = all(list ?? []);
    const out = flat.filter(p => p?.remove === true).length;
    // A part the variant adds carries was: "new"
    const changed = flat.filter(p => p?.remove !== true && typeof p?.was === 'string' && p.was !== 'new').length;
    const added = flat.length - out - changed;
    return [changed ? `${changed} changed` : '', added ? `${added} only here` : '', out ? `${out} taken out` : '']
      .filter(Boolean).join(', ');
  };
  if (changes.cells || changes.width != null || changes.height != null) {
    const moved = Object.keys(changes.cells ?? {}).length;
    lines.push({part: 'grid', text: 'Board: ' + [
      changes.width != null || changes.height != null ? 'another size' : '',
      moved ? `${moved} ${moved === 1 ? 'cell' : 'cells'} moved` : '',
    ].filter(Boolean).join(', ')});
  }
  for (const [key, value] of Object.entries(changes)) {
    if (['cells', 'width', 'height'].includes(key) || key.endsWith('Order') && PARTS[key.slice(0, -5)]) continue;
    if (PARTS[key]) lines.push({part: key, text: `${PARTS[key][0]}: ${counts(value as any[]) || 'another order'}`});
    else if (key === 'grid') lines.push({part: 'grid', text: `Cells: ${Object.keys(value ?? {}).length} set differently`});
    else if (key === 'permissions') lines.push({part: key, text: `Permissions: ${counts((value as any)?.entries ?? []) || 'the default differs'}`});
    else lines.push({part: key, text: `${NAMES[key] ?? key}: differs`});
  }
  for (const key of Object.keys(PARTS))
    if (changes[key + 'Order'] && !changes[key]) lines.push({part: key, text: `${PARTS[key][0]}: another order`});
  return lines;
}
