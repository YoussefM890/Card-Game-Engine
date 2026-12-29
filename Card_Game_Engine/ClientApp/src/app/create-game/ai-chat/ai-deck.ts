import {drawnSettings} from "../namespace/classes/picture-settings";

/**
 * "deck": "<id>" in a game the AI wrote (v0.44): the app's ready-made deck of that name becomes the game's cards.
 * The AI is told what each deck holds (the server's DeckSheets) and writes rules against those card values; the
 * cards, their values and their pictures come from the deck file here, so no model has to list 108 cards or name
 * a picture. Pure: no Angular (checked by tools/ai-context-check.mjs, used by the gauntlet).
 */
export interface DeckFile {
  name?: string;
  cardColumns?: any;
  variables?: any[];
  startingDeck?: any[];
  pictures?: any;
}

const CARD_SCOPE = 3;
const sameName = (a: any, b: any) => String(a ?? '').trim().toLowerCase() === String(b ?? '').trim().toLowerCase();

/** The deck id a game asks for, or null. */
export function deckAsked(game: any): string | null {
  const id = typeof game?.deck === 'string' ? game.deck.trim() : '';
  return id || null;
}

/**
 * The game with the deck's cards (a new object; `deck` is taken off).
 * - Cards and pictures: the deck's. Cards the game listed itself are dropped (it asked for the deck).
 * - Card values (Rank, Suit, Color): the game's own `cardColumns` when it wrote some, else the deck's.
 * - Card variables: the deck's are added unless the game has one of that name (the game's wins: it may count a
 *   card's worth its own way). A deck variable whose id the game already uses gets a free one, and the cards
 *   that pin a value for it follow.
 * Throws an Error in plain words when there is no such deck.
 */
export function withDeck(game: any, decks: Record<string, DeckFile>): any {
  const id = deckAsked(game);
  if (!id) return game;
  const deck = decks[id] ?? decks[id.toLowerCase()];
  if (!deck) {
    throw new Error(`The game asks for the deck "${id}", which the app doesn't have. ` +
      `Its ready-made decks: ${Object.keys(decks).join(', ') || 'none'}.`);
  }
  const copy = <T>(value: T): T => value == null ? value : JSON.parse(JSON.stringify(value));
  const out = {...game};
  delete out.deck;

  const variables: any[] = [...(game.variables ?? [])];
  const used = new Set(variables.map(v => Number(v?.id)).filter(Number.isFinite));
  const newIds = new Map<number, number | null>(); // deck variable id -> its id in the game (null: not taken over)
  for (const variable of deck.variables ?? []) {
    const mine = variables.find(v => Number(v?.scope) === CARD_SCOPE && sameName(v?.name, variable?.name));
    if (mine) {
      newIds.set(Number(variable.id), null);
      continue;
    }
    let free = Number(variable.id);
    if (!Number.isFinite(free) || used.has(free)) free = Math.max(0, ...used) + 1;
    used.add(free);
    newIds.set(Number(variable.id), free);
    variables.push({...copy(variable), id: free});
  }

  out.startingDeck = (deck.startingDeck ?? []).map(card => {
    const mine = copy(card);
    if (mine.values && typeof mine.values === 'object') {
      const values = Object.entries(mine.values)
        .map(([key, value]) => [newIds.has(Number(key)) ? newIds.get(Number(key)) : Number(key), value] as const)
        .filter(([key]) => key != null);
      if (values.length) mine.values = Object.fromEntries(values); else delete mine.values;
    }
    return mine;
  });
  if (game.cardColumns == null && deck.cardColumns != null) out.cardColumns = copy(deck.cardColumns);
  if (deck.pictures != null) out.pictures = {...copy(deck.pictures), ...drawnSettings(game.pictures)};
  if (variables.length) out.variables = variables;
  return out;
}

const sameCards = (a: any[], b: any[]) => a.length === b.length && a.every((card, i) =>
  Number(card?.value) === Number(b[i]?.value) && Number(card?.suit) === Number(b[i]?.suit) &&
  sameName(card?.name, b[i]?.name) && (card?.face ?? '') === (b[i]?.face ?? '') && (card?.behind ?? '') === (b[i]?.behind ?? '') &&
  (card?.showName ?? null) === (b[i]?.showName ?? null) &&
  JSON.stringify(card?.values ?? {}) === JSON.stringify(b[i]?.values ?? {}));

/**
 * The other way round, for what is sent to the AI: a game whose cards are exactly a ready-made deck's names
 * the deck instead of listing them (52 to 108 lines less to read, and to write back).
 */
export function withDeckName(game: any, decks: Record<string, DeckFile>): any {
  const cards: any[] = game?.startingDeck ?? [];
  if (!cards.length || deckAsked(game)) return game;
  // Cards with pictures of the game's own are not the ready-made deck, even with the same values
  const columns = JSON.stringify(game.cardColumns ?? null);
  for (const [id, deck] of Object.entries(decks)) {
    const ownValues = deck.cardColumns != null;
    if (!sameCards(cards, deck.startingDeck ?? [])) continue;
    // A deck with values of its own must match the game's; a standard deck's game may renumber its ranks
    if (ownValues && columns !== JSON.stringify(deck.cardColumns)) continue;
    const out = {...game, deck: id};
    delete out.startingDeck;
    if (ownValues) delete out.cardColumns;
    return out;
  }
  return game;
}

/**
 * A game in the short forms the AI guide teaches, for what is sent to the AI: parameters as an object, no
 * empty lists, no fields that only say the default. Reads back as the same game (parseGameJson).
 */
export function shortGame(game: any): any {
  const step = (item: any) => {
    const out = {...item};
    if (Array.isArray(out.parameters)) {
      if (out.parameters.length === 0) delete out.parameters;
      else out.parameters = Object.fromEntries(out.parameters.map((p: any) => [p.id, p.value]));
    }
    return out;
  };
  // v0.52: a rule's list holds steps, inner rules ({"rule": ...}) and "for each row" blocks
  const item = (i: any): any => i?.rule && typeof i.rule === 'object' ? {...i, rule: rule(i.rule)}
    : Array.isArray(i?.actions) ? {...i, actions: i.actions.map(item)} : step(i);
  const rule = (r: any): any => {
    const out = {...r};
    if (Array.isArray(out.triggers)) out.triggers = out.triggers.map(step);
    if (Array.isArray(out.actions)) out.actions = out.actions.map(item);
    if (Array.isArray(out.rules) && out.rules.length) out.rules = out.rules.map(rule); else delete out.rules;
    if (Array.isArray(out.actions) && out.actions.length === 0) delete out.actions;
    if (out.finishFirst === false) delete out.finishFirst;
    return out;
  };
  const cell = (c: any) => {
    const out: any = {};
    for (const [key, value] of Object.entries(c ?? {})) {
      if (key === 'id' || value == null || value === false) continue;
      if (Array.isArray(value) && value.length === 0) continue;
      out[key] = value;
    }
    return out;
  };
  const out = {...game};
  if (Array.isArray(out.rules)) out.rules = out.rules.map(rule);
  if (out.grid && typeof out.grid === 'object' && !Array.isArray(out.grid)) {
    out.grid = rangedCells(Object.fromEntries(Object.entries(out.grid).map(([key, value]) => [key, cell(value)])));
  }
  for (const key of ['teams', 'tests', 'manualTriggers', 'variants']) {
    if (Array.isArray(out[key]) && out[key].length === 0) delete out[key];
  }
  for (const key of ['cardColumns', 'pictures', 'cardShows', 'appearance', 'board', 'variantsLabel', 'baseName', 'allowUndo', 'playersChooseSeats', 'botGoal']) {
    if (out[key] == null || out[key] === '' || out[key] === false) delete out[key];
  }
  return out;
}

/** Cells in a row of numbers that say exactly the same become one entry ("10-14"), as the guide writes them. */
function rangedCells(grid: Record<string, any>): Record<string, any> {
  const numbers = Object.keys(grid).filter(key => /^\d+$/.test(key)).map(Number).sort((a, b) => a - b);
  const out: Record<string, any> = {};
  for (let i = 0; i < numbers.length;) {
    const text = JSON.stringify(grid[numbers[i]]);
    let j = i;
    // A merged cell is one cell over several places: it never joins a range
    while (grid[numbers[i]]?.mergeTo == null && j + 1 < numbers.length && numbers[j + 1] === numbers[j] + 1
      && JSON.stringify(grid[numbers[j + 1]]) === text) j++;
    out[j > i ? `${numbers[i]}-${numbers[j]}` : String(numbers[i])] = grid[numbers[i]];
    i = j + 1;
  }
  for (const [key, value] of Object.entries(grid)) if (!/^\d+$/.test(key)) out[key] = value;
  return out;
}

/**
 * v0.46: the keys that name several cells ("0-6", "1,3") first and a cell named alone last, so what is said about
 * one cell wins over a group that also covers it, whatever order the keys were written in (an object lists number
 * keys first, so "1" would otherwise always lose to "0-6").
 */
export function gridEntriesInOrder(grid: Record<string, any>): [string, any][] {
  const many = (key: string) => /[,-]/.test(key);
  const entries = Object.entries<any>(grid);
  return [...entries.filter(([key]) => many(key)), ...entries.filter(([key]) => !many(key))];
}

/** What only a cell in use has (the engine's VariantMerge knows the same list). */
const USED_CELL_FIELDS = ['label', 'layout', 'lastCard', 'take', 'reorder', 'outline', 'shownWhen', 'mergeTo', 'visibility', 'visibleTo', 'visibleToTeams'];

/**
 * One more entry about a cell already described: merged field by field. An entry that describes the cell (a
 * label, a layout, who sees it) with no word on "unused" means to use it, even where a group marked it not used.
 */
export function overlayCell(before: any, entry: any): any {
  if (!before || !entry || typeof entry !== 'object') return entry;
  const cell = {...before, ...entry};
  if (before.unused === true && !('unused' in entry) && USED_CELL_FIELDS.some(field => entry[field] != null)) cell.unused = false;
  return cell;
}

/** The other way round for a list of changed cells: "10-14" and "1,3" become one entry per cell number. */
export function spellOutCells(grid: Record<string, any>): Record<string, any> {
  const out: Record<string, any> = {};
  // A cell named alone wins over a group that covers it, field by field (v0.46)
  const put = (cell: number | string, value: any) => out[cell] = overlayCell(out[cell], value);
  for (const [key, value] of gridEntriesInOrder(grid)) {
    for (const part of key.split(',').map(p => p.trim()).filter(Boolean)) {
      const range = part.match(/^(\d+)\s*-\s*(\d+)$/);
      if (range && value && value.merged === true) {
        // One cell drawn over the rectangle between two corners: it is saved on its first corner
        const {merged, ...rest} = value;
        put(Number(range[1]), {...rest, mergeTo: Number(range[2])});
      } else if (range && Number(range[2]) >= Number(range[1]) && Number(range[2]) - Number(range[1]) <= 10000) {
        for (let n = Number(range[1]); n <= Number(range[2]); n++) put(n, value);
      } else {
        put(part, value);
      }
    }
  }
  return out;
}
