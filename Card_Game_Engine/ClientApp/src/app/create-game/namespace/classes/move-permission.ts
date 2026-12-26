/** Mirrors the backend's Engine/Permissions/MovePermissions.cs. */

export enum PermissionEffectEnum {
  Allow = 0,
  Deny = 1,
}

export enum PermissionDirectionEnum {
  TakeFrom = 0,
  DropOnto = 1,
  Both = 2,
}

/** The visibility choices of a hand move (the backend's VisibilityOptionEnum). */
export enum MoveVisibilityEnum {
  Keep = 0,
  Cell = 1,
  Visible = 2,
  Hidden = 3,
  OnlyMover = 4,
  MoversTeam = 5,
}

/** One line: "Deny Player 2 taking from cells 3, 4 when game.Round < 2". The lowest matching line wins. */
export interface MovePermission {
  effect: PermissionEffectEnum;
  /** Empty (with no teams) = every player. */
  playerIds: (number | string)[];
  teamIds: (number | string)[];
  /** Empty = every cell. */
  cells: (number | string)[];
  direction: PermissionDirectionEnum;
  /** Optional formula; me = the player moving. */
  when?: string;
  /** Allow lines that cover dropping: the visibility choices offered there. Empty = any. */
  visibilities: number[];
  description?: string;
  /** v0.56: what a player reads who taps a card this line refuses ({formulas} are filled in). */
  reason?: string;
  /** A table's name: the line is repeated for each of its rows (v0.45; kept as written, no editor yet). */
  each?: string;
}

export interface MovePermissionSettings {
  /** false = everything is allowed unless a line denies it; true = the other way round. */
  denyByDefault: boolean;
  entries: MovePermission[];
}

export function emptyPermissions(): MovePermissionSettings {
  return {denyByDefault: false, entries: []};
}

export const effectOptions = [
  {value: PermissionEffectEnum.Deny, display: 'Deny'},
  {value: PermissionEffectEnum.Allow, display: 'Allow'},
];

export const directionOptions = [
  {value: PermissionDirectionEnum.TakeFrom, display: 'Taking from'},
  {value: PermissionDirectionEnum.DropOnto, display: 'Putting onto'},
  {value: PermissionDirectionEnum.Both, display: 'Taking from or putting onto'},
];

export const moveVisibilityOptions = [
  {value: MoveVisibilityEnum.Cell, display: 'Cell', description: "The card follows the cell's visibility"},
  {value: MoveVisibilityEnum.Keep, display: 'Keep', description: 'The card keeps its visibility'},
  {value: MoveVisibilityEnum.Visible, display: 'Visible', description: 'Face up for everyone'},
  {value: MoveVisibilityEnum.Hidden, display: 'Hidden', description: 'Face down for everyone'},
  {value: MoveVisibilityEnum.OnlyMover, display: 'Only the mover', description: 'Only the player moving sees it'},
  {value: MoveVisibilityEnum.MoversTeam, display: "Mover's team", description: "The mover's team sees it"},
];

/** Fills in the optional parts of imported or AI-made settings. */
export function normalizePermissions(data: any): MovePermissionSettings {
  if (!data || typeof data !== 'object') return emptyPermissions();
  const list = (value: any) => Array.isArray(value) ? value.map(Number).filter(n => !isNaN(n)) : [];
  // Who and which cells may also be text such as "me.Hand" or "me.Hand": kept as written, in place
  const mixed = (value: any) => Array.isArray(value)
    ? value.map((v: any) => typeof v === 'string' && v.trim() && isNaN(Number(v)) ? v : Number(v))
      .filter((v: any) => typeof v === 'string' || !isNaN(v)) : [];
  return {
    denyByDefault: !!data.denyByDefault,
    entries: (Array.isArray(data.entries) ? data.entries : []).map((e: any) => ({
      ...(Number.isInteger(e?.id) ? {id: e.id} : {}),
      effect: e?.effect === PermissionEffectEnum.Allow ? PermissionEffectEnum.Allow : PermissionEffectEnum.Deny,
      playerIds: mixed(e?.playerIds),
      teamIds: mixed(e?.teamIds),
      cells: mixed(e?.cells),
      direction: [0, 1, 2].includes(e?.direction) ? e.direction : PermissionDirectionEnum.Both,
      when: e?.when ?? '',
      visibilities: list(e?.visibilities),
      description: e?.description ?? '',
      ...(typeof e?.reason === 'string' && e.reason.trim() ? {reason: e.reason} : {}),
      ...(typeof e?.each === 'string' && e.each.trim() ? {each: e.each} : {}),
    })),
  };
}

/** The line as a sentence, for the builder: "Deny Alice taking from cells 3, 4 when game.Round < 2". */
export function describePermission(entry: MovePermission, playerName: (id: number | string) => string,
                                    teamName: (id: number | string) => string, cellName: (id: number | string) => string): string {
  const effect = entry.effect === PermissionEffectEnum.Allow ? 'Allow' : 'Deny';
  const who = [...entry.playerIds.map(playerName), ...entry.teamIds.map(teamName)];
  const whoText = who.length ? who.join(', ') : 'everyone';
  const direction = directionOptions.find(o => o.value === entry.direction)?.display.toLowerCase() ?? '';
  const cells = entry.cells.length ? entry.cells.map(cellName).join(', ') : 'any cell';
  let text = `${effect} ${whoText} ${direction} ${cells}`;
  if (entry.when?.trim()) text += ` when ${entry.when.trim()}`;
  if (entry.effect === PermissionEffectEnum.Allow && entry.direction !== PermissionDirectionEnum.TakeFrom &&
    entry.visibilities.length) {
    text += ` (visibility: ${entry.visibilities
      .map(v => moveVisibilityOptions.find(o => o.value === v)?.display ?? v).join(', ')})`;
  }
  return text;
}
