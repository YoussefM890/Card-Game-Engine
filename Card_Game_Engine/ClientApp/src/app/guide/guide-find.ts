import {Guide, GuidePart, isIn, LITTLE, named, wordsOf} from './guide-index';
import {BASE, GUIDE_PAGES, GUIDE_STEPS, GUIDE_TRIGGERS} from './guide-pages';
import {placeOf, splitPlace} from '../shared/places/places';

/** What was clicked, in words: read from the page by guide-look.ts. */
export interface Looked {
  /** The page of the builder ("players"), "table" or "home". */
  page: string;
  /** Its own words first, then the words around it. `far`: 0 its own, 1 its field or group, 2 and more further out. */
  words: { text: string, far: number }[];
  /** The parts that what was clicked, and what it stands in, name themselves; the nearest first. */
  names: string[];
}

export interface Found {
  part: GuidePart;
  /** Found by its words or named; false: nothing fitted, this is the part of where it stands. */
  sure: boolean;
}

/** How much of the words of a label a name of the guide says, and the other way round: 1 is the same words. */
export function likeness(a: readonly string[], b: readonly string[]): number {
  if (a.length === b.length && a.every((word, i) => word === b[i])) return 1;
  const weight = (word: string) => LITTLE.has(word) ? 0.15 : 1;
  const sum = (words: readonly string[]) => words.reduce((all, word) => all + weight(word), 0);
  const both = sum(a.filter((word, i) => b.includes(word) && a.indexOf(word) === i));
  return Math.min(0.97, both / Math.max(sum(a), sum(b), 0.01));
}

/** From here on a part is the one that was meant. Lower would guess: the part of the page is then the better answer. */
const SURE = 0.52;
/** Words further away say less about what was clicked. */
const FAR = [1, 0.85, 0.72, 0.62, 0.55];
/** What a part only quotes ("click `Add Line`") is a weaker sign than its name, and has to be the same words. */
const QUOTED = 0.78;
/** How far out a part stands from what was clicked: the part of its step first, then the page's, then the whole guide. */
const NEAR = 1, PAGE = 0.92, GUIDE = 0.76;

/** A part by the name somebody gave it: see GuideService.show. Null: the guide has none. */
export function partNamed(guide: Guide, ref: string): GuidePart | null {
  const exact = guide.parts.find(part => part.id === ref);
  if (exact) return exact;
  const step = /^(step|trigger):(.*)$/.exec(ref);
  if (step) return stepPart(guide, step[1] === 'step' ? GUIDE_STEPS : GUIDE_TRIGGERS, step[2]);
  const page = GUIDE_PAGES[ref];
  if (page) return guide.parts.find(part => part.id === page.part) ?? null;
  const dot = ref.indexOf('.');
  if (dot < 0 || !GUIDE_PAGES[ref.slice(0, dot)]) return null;
  const words = wordsOf(ref.slice(dot + 1).replaceAll('-', ' '));
  return inOrder(guide, GUIDE_PAGES[ref.slice(0, dot)]).find(part => part.names.some(name => likeness(words, name) === 1)) ?? null;
}

/** The part about a step or a trigger, by the name it has in the lists of a rule. */
function stepPart(guide: Guide, chapter: string, name: string): GuidePart | null {
  const words = wordsOf(name), top = guide.parts.find(part => part.id === chapter);
  const steps = guide.parts.filter(part => part.up === top && part.level);
  return steps.find(part => part.names.some(one => likeness(words, one) >= 0.97)) ?? steps.find(part => part.names.some(one => likeness(words, one) > 0.8)) ?? null;
}

/** The parts of a page: what stands under its own part first, then the others it shows. */
function inOrder(guide: Guide, page: { part: string, also?: string[] }): GuidePart[] {
  const tops = [page.part, ...page.also ?? []].map(id => guide.parts.find(part => part.id === id)).filter(part => !!part);
  return [...new Set(tops.flatMap(top => guide.parts.filter(part => isIn(part, top))))];
}

/** The part of the guide about what was clicked. Never nothing: at least the part of the page. */
export function findPart(guide: Guide, looked: Looked): Found {
  const page = GUIDE_PAGES[looked.page] ?? GUIDE_PAGES[BASE];
  const home = guide.parts.find(part => part.id === page.part) ?? guide.parts[0];
  const names = looked.names.map(name => partNamed(guide, name)).filter(part => !!part);
  const onPage = new Set(inOrder(guide, page));
  /** It names a part that is not the page's (the list of variants, over every page): then the page's words are not meant. */
  const ofPage = names.some(part => onPage.has(part));
  /** The page's own part before those it only shows as well. */
  const pageAt = (part: GuidePart) => isIn(part, home) ? PAGE : PAGE - 0.02;
  /** How near a part is: in what the clicked thing names itself, on its page, or somewhere else in the guide. */
  const nearness = (part: GuidePart): number => {
    const at = names.findIndex(top => isIn(part, top));
    // (a step can have a setting of its own name, "Variable": in the step it is the setting that is meant)
    return at >= 0 ? NEAR - Math.min(at, 3) * 0.03 - (part === names[at] ? 0.01 : 0) : !names.length ? onPage.has(part) ? pageAt(part) : GUIDE : ofPage && onPage.has(part) ? pageAt(part) : 0;
  };

  let best: GuidePart | null = null, most = 0;
  for (const {text, far} of looked.words) {
    const all = wordsOf(text), said = all.filter(word => !/^\d+$/.test(word)), words = said.length ? said : all, before = wordsOf(/^(.*?)(:| \/ )/.exec(text)?.[1] ?? ''); // "Shown: always", "Visible to / bots"
    if (!words.some(word => !LITTLE.has(word)) && !guide.parts.some(part => part.names.some(name => likeness(words, name) === 1))) continue;
    for (const part of guide.parts) {
      const near = nearness(part) * (FAR[far] ?? FAR.at(-1)!);
      if (near <= most) continue;
      let like = 0;
      for (const name of part.names) like = Math.max(like, likeness(words, name), before.length ? 0.96 * likeness(before, name) : 0);
      if (said.length < all.length) like = Math.max(0.98 * like, ...part.names.map(name => likeness(all, name))); // "Width 8", but "Standard 52"
      if (like < QUOTED && part.said.some(quoted => likeness(words, quoted) === 1)) like = QUOTED;
      // Elsewhere in the guide a word like "Name" or "Move up" is about something else: only the same words count, a heading's or three
      if (nearness(part) === GUIDE && (like < 1 || !part.level && words.filter(word => !LITTLE.has(word)).length < 3)) continue;
      // (a small step for what stands later: of two parts that fit as well, the first is meant)
      if (like * near > most + 0.001) {
        best = part;
        most = like * near;
      }
    }
  }
  if (best && most >= SURE) return {part: best, sure: true};
  return names.length ? {part: names[0], sure: true} : {part: home, sure: false};
}

/** One line of what a search found. */
export interface Hit {
  part: GuidePart;
  score: number;
}

/** The search box: every word has to be there (the last one may be half typed), in the name, in the text or in the headings above. */
export function searchGuide(guide: Guide, text: string, most = 40): Hit[] {
  const asked = wordsOf(text);
  if (!asked.length) return [];
  const useful = asked.filter(word => !LITTLE.has(word)), words = useful.length ? useful : asked;
  const hits: Hit[] = [];
  for (const part of guide.parts) {
    const name = wordsOf(part.name), own = wordsOf(part.text), above: string[] = [];
    for (let up = part.up; up; up = up.up) above.push(...wordsOf(up.name));
    let score = 0;
    for (const [i, word] of words.entries()) {
      const fits = (there: string) => there === word || (i === words.length - 1 || word.length > 3) && there.startsWith(word);
      const said = name.some(fits) ? 6 : own.some(fits) ? 2 : above.some(fits) ? 1 : 0;
      if (!said) {
        score = 0;
        break;
      }
      score += said + (name.includes(word) ? 2 : 0);
    }
    if (score <= words.length) continue; // only the headings above say it: they are found themselves
    score += part.names.some(one => likeness(asked, one) === 1) ? 12 : 0;
    hits.push({part, score: score + (part.level ? 3 - part.level * 0.5 : 0)});
  }
  return hits.sort((a, b) => b.score - a.score || a.part.at - b.part.at).slice(0, most);
}

/** The part free words mean best, or null. A page's name before the words ("players") looks there first. */
export function partByWords(guide: Guide, text: string, page?: string): GuidePart | null {
  const found = findPart(guide, {page: page ?? '', words: [{text, far: 0}], names: []});
  return found.sure ? found.part : searchGuide(guide, text, 1)[0]?.part ?? null;
}

/** The part that what GuideService.show takes stands for: a part's name, a place of places.ts, or words. A place always has one; words may be about nothing. */
export function partOf(guide: Guide, what: string): GuidePart | null {
  const place = placeOf(what), named = partNamed(guide, place?.guide ?? what);
  if (named || !place) return named ?? partByWords(guide, what);
  const {id, which} = splitPlace(what), home = partNamed(guide, GUIDE_PAGES[place.page] ? place.page : 'the-builder');
  if (id === 'menu') return partNamed(guide, which) ?? home;
  // (many places are called as Sam speaks of them, "the card you picked": when that is no name of the guide, the page's part is the answer)
  const found = findPart(guide, {page: place.page, words: [{text: place.name.replaceAll('{}', which), far: 0}], names: []});
  return found.sure ? found.part : home;
}

/** The words for a found part: "Perspective". A plain line is said by what it stands under. */
export const nameOfPart = (part: GuidePart): string => named(part).name;
