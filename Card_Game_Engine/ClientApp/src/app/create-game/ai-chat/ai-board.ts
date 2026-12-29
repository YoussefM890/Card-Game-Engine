/**
 * v0.54, the board step of Create with AI: the person sees the board and accepts it before the game is built. The AI
 * says where one player's cards lie, the engine makes the board for every seat (api/board/make), and the build puts
 * the game on it (api/board/lay). Here: what the app reads from those answers, draws, and tells the AI.
 */
import {placeCells, rotateGrid} from "../../shared/services/signalr.functions";
import {PerspectiveEnum, RotationsNeeded} from "../namespace/enums/perspective.enum";
import {GridItem} from "../namespace/classes/grid-item";
import {LAYOUT_CHOICES} from "../../_reusable-components/cell-cards/cell-layouts";
import {BoardSettings, normalizeBoard} from "../../shared/functions/board-size";

export interface BoardSeat {
  id: number;
  role: string;
  perspective: PerspectiveEnum;
}

/** A cell of a made board; `own` is what its player calls it, `label` says whose it is too. */
export interface BoardCell {
  id: number;
  columns: number;
  rows: number;
  place: string;
  player: number | null;
  own: string;
  label: string;
  sees: string;
}

/** What the person did to a board on the Board page, kept while the AI changes it further. */
export interface ByHand {
  added: string[];
  gone: string[];
  /** The cells whose look (who sees it, how its cards lie) they chose: the game may not change those. */
  looks: string[];
}

export interface MadeBoard {
  name: string;
  width: number;
  height: number;
  players: BoardSeat[];
  cells: BoardCell[];
  grid: Record<string, any>;
  /** The cell the cards start on. */
  startingPosition: number;
  /** v0.61: what the person set for the whole board on the Board page (its gaps, fill the table). */
  board?: BoardSettings | null;
  /** What the AI wrote for it (one player's side and the middle); none once it was changed by hand. */
  plan?: any;
  /** The person edited it by hand. */
  hand?: ByHand;
  /** The cells whose look they asked for in the chat (labels): the game may not change those either. */
  asked?: string[];
}

export interface BoardsMade {
  /** Nothing but boards the person was already shown came out. */
  repeated?: boolean;
  boards: MadeBoard[];
  problems: string[];
  skip: string | null;
}

/** What a chat message holds of the board step: the boards to choose from, and what the person did. */
export interface BoardChoice {
  boards: MadeBoard[];
  at: number;
  /** The board is open on the Board page, to be changed by hand. */
  editing?: boolean;
  /** The game is being built on it. */
  accepted?: boolean;
  /** The build on it could not start (the server was not there): said on the card, and it can be pressed again. */
  notStarted?: boolean;
  /** Where these boards come from, for the card's title: the person's own edit, or an earlier one they went back to. */
  from?: 'yours' | 'back';
}

/** The board a game is built on: what the person accepted, or made of it on the Board page. */
export interface AcceptedBoard {
  width: number;
  height: number;
  grid: Record<string, any>;
  players: BoardSeat[];
  startingPosition: number;
  /** v0.61: its settings: they stay as the person set them. */
  board?: BoardSettings | null;
  /** What the person did to it by hand, for the AI. */
  added: string[];
  gone: string[];
  /** The cells whose look the person chose, by hand or in the chat (ids): the game may not change it. */
  kept: number[];
}

/** The JSON of a reply's last ```board block (comments and trailing commas forgiven); null when none can be read. */
export function boardsIn(text: string): any[] | null {
  const body = [...(text ?? '').matchAll(/```(?:board|json)[ \t]*\r?\n([\s\S]*?)```/g)].at(-1)?.[1];
  if (!body) return null;
  try {
    const read = JSON.parse(body.replace(/^\s*\/\/.*$/gm, '').replace(/,(\s*[}\]])/g, '$1'));
    return Array.isArray(read) ? read : [read];
  } catch {
    return null;
  }
}

/** A cell where a seat sees it. */
export interface DrawnCell extends BoardCell {
  area: { row: number, col: number, rows: number, cols: number };
}

/** The board as a seat sees it: the same turning and placing as the play screen, so the picture is the game's. */
export function drawnFor(board: MadeBoard, seat: BoardSeat | undefined): { cells: DrawnCell[], rows: number, columns: number } {
  const byId = new Map(board.cells.map(c => [c.id, c]));
  const items: any[] = Array.from({length: board.width * board.height}, (_, id) => {
    const cell = byId.get(id);
    return cell ? {id, cell, spanColumns: cell.columns, spanRows: cell.rows} : {id};
  });
  for (const cell of board.cells) {
    for (let r = 0; r < cell.rows; r++) for (let c = 0; c < cell.columns; c++) {
      if (r || c) items[cell.id + r * board.width + c].coveredBy = cell.id;
    }
  }
  const turned = rotateGrid(items, board.height, board.width, seat ? RotationsNeeded[seat.perspective] ?? 0 : 0);
  placeCells(turned.grid, turned.rows, turned.columns);
  return {
    cells: turned.grid.filter(i => i.cell).map(i => ({...i.cell, area: i.area})), rows: turned.rows, columns: turned.columns,
  };
}

/** A game with nothing but the board, for the Board page. */
export function boardOnly(board: MadeBoard): any {
  return {
    name: '', width: board.width, height: board.height, startingPosition: board.startingPosition, grid: structuredClone(board.grid),
    players: board.players.map(p => ({...p, description: ''})), rules: [], startingDeck: [], manualTriggers: [],
    ...(board.board ? {board: {...board.board}} : {}),
  };
}

/** A board as the engine takes it. */
export function boardFile(board: MadeBoard): any {
  const {width, height, grid, players, startingPosition, board: settings} = board;
  return {width, height, grid, players, startingPosition, ...(settings ? {board: settings} : {})};
}

export function accepted(board: MadeBoard): AcceptedBoard {
  const hand = board.hand;
  const has = (label: string) => board.cells.some(c => sameWords(c.label, label));
  return {
    ...boardFile(board), added: (hand?.added ?? []).filter(has), gone: (hand?.gone ?? []).filter(l => !has(l)),
    kept: board.cells.filter(c => [...hand?.looks ?? [], ...board.asked ?? []].some(l => sameWords(l, c.label))).map(c => c.id),
  };
}

const sameWords = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

/** How a cell looks, in one string: who sees it and how its cards lie. */
const look = (c: any) => JSON.stringify([c?.visibility ?? null, [...c?.visibleTo ?? []].sort(), [...c?.visibleToTeams ?? []].sort(),
  c?.layout || 'pile', c?.lastCard || 'middle', c?.take || 'top', !!c?.reorder, c?.outline || 'auto', c?.shownWhen || '']);

/** A board of a game file (edited by hand, or changed by the engine) as the card draws it and the steps after use it. */
export function madeFrom(board: { width: number, height: number, grid: Record<string, any>, players: BoardSeat[], startingPosition: number, board?: BoardSettings | null },
                         name: string, hand?: ByHand): MadeBoard {
  const cells: BoardCell[] = Object.entries(board.grid).filter(([, c]) => !c.unused && (c.label?.trim() || c.mergeTo != null))
    .map(([key, c]) => {
      const id = +key, last = c.mergeTo ?? id, label = c.label?.trim() || `Cell ${id}`;
      const owner = board.players.find(p => label.toLowerCase().startsWith(p.role.toLowerCase() + ' '))
        ?? (c.visibleTo?.length === 1 ? board.players.find(p => p.id === c.visibleTo[0]) : undefined);
      const short = owner && label.toLowerCase().startsWith(owner.role.toLowerCase() + ' ') ? label.slice(owner.role.length + 1).trim() : label;
      const own = short.charAt(0).toUpperCase() + short.slice(1);
      return {
        id, columns: last % board.width - id % board.width + 1, rows: Math.floor(last / board.width) - Math.floor(id / board.width) + 1,
        place: own, player: owner?.id ?? null, own, label, sees: c.visibility === 3 ? 'nobody' : c.visibility === 4 ? 'owner' : 'everyone',
      };
    });
  return {...board, name, cells, hand};
}

const all = (a: string[] = [], b: string[] = []) => [...new Set([...a, ...b])];

/** A board edited on the Board page, as a board of its own (what was done by hand or asked for before stays known). */
export function boardByHand(edited: AcceptedBoard, was: MadeBoard, name: string): MadeBoard {
  const {width, height, grid, players, startingPosition, board, added, gone} = edited;
  // A cell as it is now: by its label, else the one in its place (it was renamed)
  const now = (c: BoardCell) => Object.values(grid).find(n => n.label && sameWords(n.label, c.label))
    ?? (width === was.width && !gone.includes(c.label) ? grid[c.id] : undefined);
  const looks = was.cells.filter(c => now(c) && look(now(c)) !== look(was.grid[c.id])).map(c => now(c)!.label?.trim() || c.label);
  const called = (labels: string[] = []) => labels.map(l => {
    const cell = was.cells.find(c => sameWords(c.label, l));
    return cell && now(cell)?.label?.trim() || l;
  });
  return {
    ...madeFrom({width, height, grid, players, startingPosition, board}, name, {
      added: all(called(was.hand?.added), added), gone: all(was.hand?.gone, gone), looks: all(all(called(was.hand?.looks), looks), added),
    }), asked: called(was.asked),
  };
}

/** What the engine made of a change the person asked for in the chat (api/board/change), as the board now. */
export function boardAsAsked(made: { board: any, looks?: string[], names?: Record<string, string> }, was: MadeBoard): MadeBoard {
  const called = (labels: string[] = []) => labels.map(l => Object.entries(made.names ?? {}).find(([old]) => sameWords(old, l))?.[1] ?? l);
  const hand = was.hand && {added: called(was.hand.added), gone: was.hand.gone, looks: called(was.hand.looks)};
  return {...madeFrom(made.board, was.name, hand), asked: all(called(was.asked), made.looks)};
}

/** A whole board sent again for a change: the looks that differ from the board before are what was asked for. */
export function asAskedFrom(board: MadeBoard, was: MadeBoard): MadeBoard {
  const differs = board.cells.filter(c => {
    const before = was.cells.find(b => sameWords(b.label, c.label));
    return before && look(board.grid[c.id]) !== look(was.grid[before.id]);
  }).map(c => c.label);
  return {...board, asked: all(was.asked, differs)};
}

/** Whether two boards are the same to look at, whatever their names. */
export function sameBoard(a: MadeBoard, b: MadeBoard): boolean {
  const seen = (board: MadeBoard) => JSON.stringify([board.width, board.height, board.startingPosition, normalizeBoard(board.board),
    [...board.cells].sort((x, y) => x.id - y.id).map(c => [c.id, c.columns, c.rows, c.label.trim().toLowerCase(), look(board.grid[c.id])])]);
  return seen(a) === seen(b);
}

/** The words the person reads for how cards lie in a cell ('' for a plain pile). */
export function cardsWord(cell: any): string {
  return !cell?.layout || cell.layout === 'pile' ? '' : LAYOUT_CHOICES.find(l => l.value === cell.layout)?.display ?? cell.layout;
}

/** Who sees the faces in a cell, for the AI. */
function seenBy(cell: any, players: BoardSeat[]): string {
  const seats = (cell?.visibleTo ?? []).map((id: number) => players.find(p => p.id === id)?.role ?? id);
  return 'seen by ' + (cell?.visibility === 3 ? 'nobody' : cell?.visibility === 4 ? (seats.length ? seats.join(' and ') : 'some players') : 'everyone');
}

/** A board as a list of cells, for the AI that changes it (board.md, "When the person asks for a change"). */
export function boardInWords(board: MadeBoard): string {
  const range = (from: number, count: number) => count > 1 ? `${from}-${from + count - 1}` : `${from}`;
  const lines = [...board.cells].sort((a, b) => a.id - b.id).map(c => {
    const cell = board.grid[c.id];
    return `- ${c.label}: row ${range(Math.floor(c.id / board.width) + 1, c.rows)}, column ${range(c.id % board.width + 1, c.columns)}, ` +
      `${seenBy(cell, board.players)}, cards: ${cell?.layout ?? 'pile'}${c.id === board.startingPosition ? ', the cards start here' : ''}`;
  });
  return `${board.height} rows, ${board.width} columns, as Player 1 sees it:\n${lines.join('\n')}`;
}

/** A cell that is part of the game: it has a name or says something, and nothing covers it. */
const named = (cell: GridItem) => !cell.unused && !!cell.label?.trim();

/**
 * The Board page's board compared with the one that was suggested, by the cells' labels: what has no cell any more and
 * what is new. A cell in the same place with another label was renamed: it is neither.
 */
export function editedBoard(form: { width: number, height: number, grid: Record<string, GridItem>, players: any[], startingPosition?: number, board?: BoardSettings | null },
                            was: MadeBoard): AcceptedBoard {
  const inside = Object.entries(form.grid ?? {}).filter(([id, cell]) => +id < form.width * form.height && cell);
  // A square under a merged cell is part of it: what it said before does not count
  const covered = new Map<number, number>();
  for (const [key, cell] of inside.sort((a, b) => +a[0] - +b[0])) {
    if (cell.mergeTo == null || covered.has(+key)) continue;
    for (let i = +key + 1; i <= cell.mergeTo; i++) {
      const column = i % form.width;
      if (column >= +key % form.width && column <= cell.mergeTo % form.width) covered.set(i, +key);
    }
  }
  const grid = Object.fromEntries(inside.filter(([id]) => !covered.has(+id)));
  const start = form.startingPosition ?? 0;
  const now = Object.entries(grid).filter(([, cell]) => named(cell)).map(([id, cell]) => ({id: +id, label: cell.label!.trim()}));
  const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();
  let gone = was.cells.filter(c => !now.some(n => same(n.label, c.label)));
  let added = now.filter(n => !was.cells.some(c => same(n.label, c.label)));
  if (form.width === was.width) {
    const renamed = gone.filter(c => added.some(n => n.id === c.id)).map(c => c.id);
    gone = gone.filter(c => !renamed.includes(c.id));
    added = added.filter(n => !renamed.includes(n.id));
  }
  return {
    width: form.width, height: form.height, grid: structuredClone(grid),
    players: (form.players ?? []).map(p => ({id: p.id, role: p.role, perspective: p.perspective})),
    startingPosition: covered.get(start) ?? start, board: normalizeBoard(form.board), added: added.map(n => n.label), gone: gone.map(c => c.label), kept: [],
  };
}

/** The square to put a cell back on: the free one nearest to where it was (null: the board is full). */
export function freeSquareFor(label: string, was: MadeBoard, now: AcceptedBoard): number | null {
  const cell = was.cells.find(c => c.label === label);
  if (!cell) return null;
  const taken = new Set<number>();
  for (const [key, item] of Object.entries(now.grid)) {
    if (item.unused) continue;
    const from = +key, to = item.mergeTo ?? from;
    if (!item.label && item.mergeTo == null && item.visibility == null) continue;
    for (let r = Math.floor(from / now.width); r <= Math.floor(to / now.width); r++) {
      for (let c = from % now.width; c <= to % now.width; c++) taken.add(r * now.width + c);
    }
  }
  const [row, column] = [Math.floor(cell.id / was.width), cell.id % was.width];
  const far = (i: number) => Math.abs(Math.floor(i / now.width) - row) + Math.abs(i % now.width - column);
  const free = Array.from({length: now.width * now.height}, (_, i) => i).filter(i => !taken.has(i));
  return free.length ? free.reduce((best, i) => far(i) < far(best) ? i : best) : null;
}

/** A tip about how the board is laid out (not about a cell's use): pointless once the person accepted the board. */
export function isLayoutTip(message: string): boolean {
  return /^(The board isn't symmetric|Nothing uses )|rows tall as/.test(message);
}

/**
 * The open places of two players that lie straight across from each other, when there is more than one pair (lanes). "Left" is
 * each player's own left, so my left lane faces their right one: an AI that goes by the names lets it strike diagonally.
 */
export function facingPlaces(board: Pick<AcceptedBoard, 'width' | 'grid' | 'players'>): [string, string][] {
  const places = Object.entries(board.grid).filter(([, c]) => c.label && !c.unused).map(([id, c]) => {
    const from = +id, to = c.mergeTo ?? from, w = board.width;
    const label = String(c.label);
    return {label, open: c.visibility !== 3 && c.visibility !== 4, of: board.players.find(p => label.toLowerCase().startsWith(p.role.toLowerCase() + ' '))?.id,
      top: Math.floor(from / w), bottom: Math.floor(to / w), left: from % w, right: to % w};
  });
  type Place = typeof places[number];
  const ways = [
    {same: (a: Place, b: Place) => a.left === b.left && a.right === b.right, before: (a: Place, b: Place) => a.bottom < b.top,
      over: (a: Place, b: Place) => a.left <= b.right && b.left <= a.right},
    {same: (a: Place, b: Place) => a.top === b.top && a.bottom === b.bottom, before: (a: Place, b: Place) => a.right < b.left,
      over: (a: Place, b: Place) => a.top <= b.bottom && b.top <= a.bottom},
  ];
  const pairs: { a: Place, b: Place }[] = [];
  for (const way of ways) for (const b of places) for (const a of places) {
    if (a.of === undefined || b.of === undefined || a.of === b.of || !a.open || !b.open || !way.before(b, a) || !way.same(a, b)) continue;
    // (a place of the table between them, such as a discard pile, does not come between; a player's own does)
    if (!places.some(x => x.of !== undefined && x !== a && x !== b && way.before(b, x) && way.before(x, a) && way.over(a, x))) pairs.push({a, b});
  }
  const many = pairs.filter(p => pairs.some(q => q !== p && q.a.of === p.a.of && q.b.of === p.b.of));
  return many.map(p => [p.a.label, p.b.label]);
}

/** What the build is told about the accepted board. `code`: the board's lines of code; without it, for JSON. */
export function boardForBuild(board: AcceptedBoard, code?: string): string {
  const cells = Object.entries(board.grid).filter(([, c]: [string, any]) => !c.unused)
    .map(([id, c]: [string, any]) => `- ${id}: ${c.label || '(no label)'}`);
  const byHand = [
    board.added.length ? `Added by the person: ${board.added.join(', ')}. If the rules do not say what one is for, ask that, once.` : '',
    board.kept.length ? 'The person chose who sees these and how their cards lie. They chose it on the board, after the rules, so it ' +
      'also wins over a rule or an answer above that says otherwise, and the app keeps it whatever you write: ' +
      `${board.kept.map(id => `${board.grid[id]?.label ?? id} (${seenBy(board.grid[id], board.players)})`).join(', ')}.` : '',
    board.gone.length ? `Taken off by the person: ${board.gone.join(', ')}. The game does without.` : '',
  ].filter(Boolean).join('\n');
  const facing = facingPlaces(board);
  const head = '# THE BOARD\n\nThe person saw this board and accepted it. The app puts it in the game; do not design, change or repeat it.\n' +
    (facing.length ? `Straight across from each other on the table: ${facing.map(([a, b]) => `${a} and ${b}`).join('; ')}. "Left" and "right" are ` +
      'each player\'s own, as they sit. Where a rule says that places face each other, are opposite or are in the same position, it ' +
      'means these pairs, whatever their names are.\n' : '');
  const start = board.grid[board.startingPosition]?.label;
  const cards = start ? `The cards start on "${start}"` : `The cards start on cell ${board.startingPosition}`;
  if (code) {
    return head + cards + ': say so in your deck line (`starts_at=`) and deal from there.\n' + 'These lines stand in front of your code, so its players and cells are there: use them by name. Leave out board(...) ' +
      '(send its line again, with the same rows and columns, only for a setting of the whole table: gap_width=0, gap_height=0 when the ' +
      'squares are to touch), the players and every Cell(...), except to change who sees a cell or how its cards are drawn (then send that ' +
      'cell\'s whole line, in the same place). Start with game("Name").\n\n```python\n' + code.trim() + '\n```' + (byHand ? '\n\n' + byHand : '');
  }
  return head + cards + ` ("startingPosition": ${board.startingPosition}, put in by the app): deal from there.\n` + 'Leave "width", "height" and "players" out of your JSON (keep "players" only to give each its "teamId"), and "grid" ' +
    'too, except to change who sees a cell or how its cards are drawn: {"12": {"visibility": 3, "layout": "row"}}. ' +
    'Leave the Cells table out of your reply. A setting of the whole table goes in "board": {"gapWidth": 0, "gapHeight": 0} when the ' +
    'squares are to touch. The rules use these cells by number:\n\n' + cells.join('\n') +
    '\n\nAs the app has it:\n```json\n' + JSON.stringify({width: board.width, height: board.height, players: board.players, grid: board.grid}) + '\n```' +
    (byHand ? '\n\n' + byHand : '');
}
