import {CardShow, MOST_EFFECTS, PALETTES, ShowSettings, ShownValue} from "./model";
import {LookGroup} from "./look";
import {LOOKS, aboutLook} from "./looks";
import {TRAVELS} from "./changes";
import {EFFECTS} from "./effects";
import {settingsOf, withLook, withSettings, writesNumber} from "./settings";

/** What can be picked from the library: the look, how the amount changes, and what is seen going down and up. */
export type LibraryPart = 'look' | 'state' | 'travel' | 'down' | 'up';

export interface LibraryTile {
  id: string;
  name: string;
  text: string;
  /** The value as it would be with this one picked. */
  show: CardShow;
  /** How its tile plays it, where that differs. */
  plays?: CardShow;
  picked: boolean;
  /** Seen going up instead of down first. */
  up: boolean;
}

export interface LibraryGroup {
  name: string;
  tiles: LibraryTile[];
}

/** Ready sets: a look with the place, shape and colors most games use for it. `word`: for a choice or a yes/no. */
const READY: { name: string, text: string, look: string, word?: boolean, settings: Partial<ShowSettings> }[] = [
  {name: 'Health', text: 'A heart that empties.', look: 'liquid', settings: {at: 'bottom right'}},
  {name: 'Attack', text: 'A sword with the number in its corner.', look: 'badge', settings: {shape: 'sword', at: 'bottom left', colors: ['#ffd166', '#ffd166', '#ffd166']}},
  {name: 'Cost', text: 'A gem on top. More is worse.', look: 'badge', settings: {shape: 'gem', at: 'top left', colors: PALETTES['Color-safe'], higher: 'bad'}},
  {name: 'Points', text: 'A gold star.', look: 'badge', settings: {shape: 'star', at: 'top right', colors: PALETTES['Royal'], size: 1.3}},
  {name: 'Counter', text: 'A ring that empties around the number.', look: 'ring', settings: {at: 'center', size: 1.4}},
  {name: 'Timer', text: 'Sand that runs out.', look: 'hourglass', settings: {}},
  {name: 'Word', text: 'What it says, on an edge of the card.', look: 'tab', word: true, settings: {at: 'bottom', size: 1.3}},
  {name: 'Mark', text: 'A round badge with its picture.', look: 'badge', word: true, settings: {shape: 'circle', at: 'top right', colors: PALETTES['Sea'], icon: 'star'}},
];

const GROUPS: LookGroup[] = ['Numbers and badges', 'Bars and gauges', 'Counted pieces', 'The card itself'];

/** Everything that can be picked for a value, in groups. A word has no full and no digits: it gets no bars and no digital display. */
export function libraryOf(part: LibraryPart, show: CardShow, word: boolean): LibraryGroup[] {
  const now = settingsOf(show);
  // v0.59: what a card is just now (frozen); none of it is a way to draw an amount
  if (part === 'state') {
    return [{
      name: '', tiles: Object.entries(LOOKS).filter(([, look]) => look.state).map(([id, look]) => ({
        id, name: look.name, text: look.text, picked: show.look === id, up: false, show: withLook(show, id),
      })),
    }];
  }
  if (part === 'look') {
    const ready = READY.filter(set => !!set.word === word).map((set): LibraryTile => ({
      id: `ready-${set.name}`, name: set.name, text: set.text, picked: false, up: false,
      show: withSettings(withLook(show, set.look), set.settings),
    }));
    return [
      {name: 'Good for', tiles: ready},
      ...GROUPS.map(name => ({
        name, tiles: Object.entries(LOOKS).filter(([, look]) => look.group === name && !(word && (look.needsFull || look.digits))).map(([id, look]): LibraryTile => ({
          id, name: look.name, text: aboutLook(look),
          picked: show.look === id, up: false, show: withLook(show, id),
        })),
      })),
    ].filter(group => group.tiles.length);
  }
  if (part === 'travel') {
    const look = LOOKS[now.look], number = writesNumber({look, settings: now});
    return [{
      // Only what can be seen on this look: a pale trail needs a bar, a slot reel needs a number
      name: '', tiles: Object.entries(TRAVELS).filter(([id, {suits}]) => !suits || suits(look, number) || now.travel === id).map(([id, travel]) => ({
        id, name: travel.name, text: travel.text, picked: now.travel === id, up: false, show: withSettings(show, {travel: id}),
        // Slow and alone, so only the way it gets there is seen
        plays: withSettings(show, {travel: id, duration: 1500, down: [], up: []}),
      })),
    }];
  }
  const suits = part === 'down' ? 'loss' : 'gain';
  const tiles = (fits: boolean) => Object.entries(EFFECTS).filter(([, effect]) => (effect.use === suits || effect.use === 'both') === fits)
    .map(([id, effect]): LibraryTile => ({
      id, name: effect.name, text: effect.text, picked: now[part].includes(id), up: part === 'up',
      show: withSettings(show, {[part]: [id]}),
    }));
  return [
    {name: part === 'down' ? 'Good for going down' : 'Good for going up', tiles: tiles(true)}, {name: 'Others', tiles: tiles(false)},
  ].filter(group => group.tiles.length);
}

/** The effects with one more or one less; as many as a value has room for. */
export function toggled(effects: string[], id: string): string[] {
  return effects.includes(id) ? effects.filter(e => e !== id) : [...effects, id].slice(0, MOST_EFFECTS);
}

/** The change the ways to get there are shown on: enough points between for them to look different. */
export function longChange(value: ShownValue): [ShownValue, ShownValue] {
  const plain = {...value, text: null, normal: 10, full: 10, empty: null};
  return [{...plain, number: 10}, {...plain, number: 3}];
}

/** A value to show a look with: the card's own, or a likely one where the card has nothing to show. */
export function sampleOf(value: ShownValue, down = true): [ShownValue, ShownValue] {
  if (value.number === null || value.text === 'Yes' || value.text === 'No') {
    // A word has nothing to count: the same one, seen changing
    return [value.text === 'No' ? {...value, text: 'Yes'} : value, value.text === 'No' || value.text === 'Yes' ? {...value, text: 'Yes'} : {...value, text: 'Other'}];
  }
  const empty = value.empty ?? 0;
  const full = value.full !== null && value.full > empty ? value.full : Math.max(empty + 1, value.number);
  const number = value.number > empty ? value.number : full;
  const less = Math.max(empty, number - Math.max(1, Math.round((full - empty) * 0.4)));
  const [a, b] = [{...value, number, full}, {...value, number: less, full}];
  return down ? [a, b] : [b, a];
}
