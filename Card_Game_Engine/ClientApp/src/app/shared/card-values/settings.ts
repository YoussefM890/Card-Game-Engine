import {
  CardShow, CardShowView, LEVEL_WORDS, LONGEST_WORD, MOST_EFFECTS, PALETTES, PLACES, Place, SEATS, ShowSettings, ShownValue
} from "./model";
import {Area, CardLook, HEIGHT, LOWERED, LookAt, RAISED, WHOLE, WIDTH, shade} from "./look";
import {LOOKS} from "./looks";
import {Amounts, TRAVELS} from "./changes";
import {EFFECTS} from "./effects";
import {FIGURES, holdsNumber} from "./figures";
import {PALE, clamp, written} from "./shapes";

const BASE: ShowSettings = {
  look: 'badge', at: 'bottom right', x: 0, y: 0, size: 1, numberSize: 1, numberAt: 'on', strength: 1, colors: PALETTES['Health'], colorMode: 'blend',
  shape: 'heart', icon: 'heart', words: LEVEL_WORDS, number: true, mark: false, blink: false, higher: 'good', travel: 'count', down: ['float'], up: ['float'],
  duration: 700, force: 1,
};

/** What a look comes with: a place, colors and a way to change that suit it. */
export function ownSettings(look: string): ShowSettings {
  const own = {...BASE, ...LOOKS[look].own, look};
  return {...own, ...following(own)};
}

/** What a value doesn't say about its number follows from the rest: as big as its shape, and on it where there is room. */
const following = ({size, shape}: ShowSettings): Pick<ShowSettings, 'numberSize' | 'numberAt'> =>
  ({numberSize: size, numberAt: holdsNumber(shape) ? 'on' : 'corner'});

const between = (min: number, max: number) => (v: unknown) => typeof v === 'number' && Number.isFinite(v) ? clamp(v, min, max) : undefined;
const oneOf = (names: readonly string[]) => (v: unknown) => typeof v === 'string' && names.includes(v) ? v : undefined;
const yesNo = (v: unknown) => typeof v === 'boolean' ? v : undefined;
const effects = (v: unknown) => Array.isArray(v) ? [...new Set(v)].filter(id => typeof id === 'string' && Object.hasOwn(EFFECTS, id)).slice(0, MOST_EFFECTS) : undefined;

const levelWords = (v: unknown) => Array.isArray(v) && v.length === LEVEL_WORDS.length && v.every(word => typeof word === 'string')
  ? v.map((word: string, i) => word.trim().slice(0, LONGEST_WORD) || LEVEL_WORDS[i]) : undefined;

/** The ranges of the settings that are numbers (the builder's sliders use the same). */
export const RANGES = {
  x: [-100, 100], y: [-100, 100], size: [0.5, 2.5], numberSize: [0.5, 2.5], strength: [0.4, 1.6], duration: [100, 3000], force: [0.4, 1.6],
} as const;

/** What each setting may be; anything else in a game file counts as left out. */
const READ: { [K in keyof Omit<ShowSettings, 'look'>]: (v: unknown) => unknown } = {
  at: oneOf(PLACES), x: between(...RANGES.x), y: between(...RANGES.y), size: between(...RANGES.size),
  numberSize: between(...RANGES.numberSize), numberAt: oneOf(SEATS),
  strength: between(...RANGES.strength),
  colors: v => Array.isArray(v) && v.length === 3 && v.every(c => typeof c === 'string' && /^#[0-9a-f]{6}$/i.test(c)) ? v : undefined,
  colorMode: oneOf(['blend', 'steps', 'one']), shape: oneOf(Object.keys(FIGURES)), icon: oneOf(Object.keys(FIGURES)), words: levelWords,
  number: yesNo, mark: yesNo, blink: yesNo, higher: oneOf(['good', 'bad', 'neither']), travel: oneOf(Object.keys(TRAVELS)),
  // (0: in no time, and the server waits for none)
  down: effects, up: effects, duration: between(0, RANGES.duration[1]), force: between(...RANGES.force),
};
const KEYS = Object.keys(READ) as (keyof typeof READ)[];

export const isLook = (look: unknown): look is string => typeof look === 'string' && Object.hasOwn(LOOKS, look);

/** A value's settings with what it leaves out filled in from its look. */
export function settingsOf(show: CardShow): ShowSettings {
  const given: Partial<ShowSettings> = {};
  for (const key of KEYS) {
    const value = READ[key]((show as any)[key]);
    if (value !== undefined) (given as any)[key] = value;
  }
  const own = ownSettings(isLook(show.look) ? show.look : BASE.look);
  const {places} = LOOKS[own.look];
  if (given.at && places && !places.includes(given.at)) delete given.at;
  const settings = {...own, ...given};
  return {...settings, ...following(settings), ...given};
}

/** The values of a game file: a list of objects, each with an id of its own (null = none). */
export function normalizeCardShows(value: any): CardShow[] | null {
  const taken = new Set<number>();
  const shows = (Array.isArray(value) ? value : []).filter(show => show && typeof show === 'object').map((show): CardShow => {
    let id = Number.isInteger(show.id) && show.id > 0 && !taken.has(show.id) ? show.id : 1;
    while (taken.has(id)) id++;
    taken.add(id);
    const {cards, ...rest} = show, names = typeof cards === 'string' ? [cards] : cards; // (v0.61: anything but names counts as left out)
    return {
      ...rest, id, value: show.value === null || show.value === undefined ? '' : String(show.value),
      ...(Array.isArray(names) ? {cards: names.filter(name => typeof name === 'string' && name.trim()).map(name => name.trim())} : {}),
    };
  });
  return shows.length ? shows : null;
}

/** The same value with these settings, writing only what differs from what its look comes with. */
export function withSettings(show: CardShow, changes: Partial<ShowSettings>): CardShow {
  const settings = settingsOf({...show, ...changes});
  const own = {...ownSettings(settings.look), ...following(settings)};
  const result: CardShow = {id: show.id, value: show.value};
  for (const key of ['name', 'normal', 'full', 'empty', 'when'] as const) if (show[key]?.trim()) result[key] = show[key];
  if (show.cards) result.cards = show.cards;
  result.look = settings.look;
  for (const key of KEYS) if (JSON.stringify(settings[key]) !== JSON.stringify(own[key])) (result as any)[key] = settings[key];
  return result;
}

/** A value in another look: its place, size and shape come from the new look; what it shows and its meaning stay. */
export function withLook(show: CardShow, look: string): CardShow {
  const {higher} = settingsOf(show);
  return withSettings({id: show.id, value: show.value, name: show.name, normal: show.normal, full: show.full, empty: show.empty, when: show.when, cards: show.cards, look}, {higher});
}

/** A value of the game's cards, ready to draw. */
export interface ReadyShow {
  id: number;
  name: string;
  settings: ShowSettings;
  look: CardLook;
  /** v0.61: how much of its time a change of it takes, by the game's animation for it: half of it, or none (0). Left out: all. */
  pace?: number;
}

export const readyShow = (view: CardShowView): ReadyShow => {
  const settings = settingsOf(view.show);
  return {id: view.show.id, name: view.name, settings, look: LOOKS[settings.look], pace: view.animation === 'none' ? 0 : view.animation === 'fast' ? .5 : 1};
};

export const sideX = (at: Place) => at.includes('left') ? -1 : at.includes('right') ? 1 : 0;
export const sideY = (at: Place) => at.includes('top') ? -1 : at.includes('bottom') ? 1 : 0;

/** Whether players see a value: a yes/no is only there while it is yes. */
export const isThere = (value: ShownValue) => value.text !== 'No';

/** Which side of normal a marked value is on: 1 above, -1 below. A yes/no is only there while it is yes, so it has no such side. */
export const sideOfNormal = (settings: ShowSettings, value: ShownValue) =>
  settings.mark && value.number !== null && value.normal !== null && value.text !== 'Yes' ? Math.sign(value.number - value.normal) : 0;

/** Whether the look writes the amount in digits (and its maker lets it). */
export const writesNumber = ({look, settings}: Pick<ReadyShow, 'look' | 'settings'>) => !!look.writes && (settings.number || !look.parts.includes('number'));

/** The value itself, not on its way anywhere. */
export const standing = (value: ShownValue): Amounts => ({n: value.number ?? 0, trail: value.number ?? 0});

/** A value the way its look draws it, with these amounts of it shown. */
export function lookAt(show: ReadyShow, value: ShownValue, amounts: Amounts, small: boolean, id: string): LookAt {
  const {settings} = show, {n, trail} = amounts;
  const word = value.number === null;
  const empty = value.empty ?? 0, full = Math.max(0, (value.full ?? 0) - empty);
  // Without a full there is nothing to be a part of: anything counts as full, nothing as empty
  const share = (amount: number) => word ? 1 : full ? Math.max(0, (amount - empty) / full) : amount > empty ? 1 : 0;
  const part = share(n), level = clamp(part);
  const color = shade(settings.colors, settings.colorMode, level);
  const from = sideOfNormal(settings, value);
  const better = settings.higher === 'neither' ? 0 : settings.higher === 'bad' ? -from : from;
  return {
    n: Math.max(0, word ? full || 1 : n - empty), full: full || 1, part, level, trail: clamp(Math.max(part, share(trail))),
    text: value.text && value.text !== 'Yes' ? value.text : written(amounts.written ?? n), yes: value.text === 'Yes',
    roll: amounts.rolls && !value.text && show.look.writes === 'rolling' ? n : null,
    now: n, emptyAt: empty, fullAt: value.full ?? empty + (full || 1), normal: value.normal,
    color, colors: settings.colors, shade: at => shade(settings.colors, settings.colorMode, at), higher: settings.higher, words: settings.words, tint: better > 0 ? RAISED : better < 0 ? LOWERED : PALE,
    shape: settings.shape, icon: settings.icon, number: settings.number && !(small && show.look.thin), strength: settings.strength,
    big: settings.numberSize / settings.size, seat: settings.numberAt,
    sideX: sideX(settings.at), sideY: sideY(settings.at), small, id,
  };
}

/** Where a value stands on a card 100 wide: its middle, its size there, and how much bigger than drawn that is. */
export interface Spot extends Area {
  scale: number;
}

/** On a small card everything is drawn this much bigger, and kept inside the card. */
const SMALL_SCALE = 1.45;

/** How wide a value at a side gets on a small card: half of it, so the ones left and right never touch ("1" and "2" as "12"). */
const SMALL_SIDE = WIDTH / 2 - 4;

export function spotOf(show: ReadyShow, at: LookAt, small: boolean): Spot {
  const {settings, look} = show;
  if (look.whole) return {...(look.middle?.(at) ?? WHOLE), scale: 1};
  const [w, h] = [look.w, look.h].map(side => Math.max(1, typeof side === 'function' ? side(at) : side));
  const larger = !small ? 1 : at.sideX ? clamp(SMALL_SIDE / (w * settings.size), 1, SMALL_SCALE) : SMALL_SCALE;
  const scale = Math.min(settings.size * larger, WIDTH / w, HEIGHT / h);
  const width = w * scale, height = h * scale, margin = look.margin ?? 4;
  const place = (side: number, length: number, size: number, away: number) => {
    const spot = (side < 0 ? margin + size / 2 : side ? length - margin - size / 2 : length / 2) + away * length / 100;
    // Moved anywhere the maker likes, but never off the card: its middle stays on it
    return small ? clamp(spot, size / 2, length - size / 2) : clamp(spot, 0, length);
  };
  return {
    x: place(at.sideX, WIDTH, width, settings.x), y: place(at.sideY, HEIGHT, height, settings.y), w: width, h: height, scale,
  };
}
