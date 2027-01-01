import {splitPlace, placeOf} from '../shared/places/places';
import {Looked} from './guide-find';
import {GUIDE_AREAS} from './guide-pages';

/** Drawings: the words in them are names of pictures ("content_copy"). */
const DRAWINGS = 'mat-icon, .material-icons, svg, style, script';
/** Something with a name of its own: a button, a choice, a line of a list, a switch. */
const THING = 'button, a, label, summary, th, [role="button"], [role="option"], [role="menuitem"], [role="tab"], [role="radio"], [role="switch"], mat-option, mat-checkbox, mat-slide-toggle, .chip';
const TITLE = 'h1, h2, h3, h4, h5, legend, label, mat-label, .keyword, .kw, [class*="title"], [class*="heading"], [class*="label"]';
const FIELD = 'mat-form-field, input, textarea, select';
/** The name of the page with its ?. */
const PAGE_NAME = '.page-name';
/** A label is short. Longer text is a sentence: what it says is not what the thing is called. */
const LONGEST = 70;

/** The words a person reads in an element, without its drawings (and without the parts of it that `but` finds). */
function wordsIn(element: Element, but?: string): string {
  if ((element.textContent?.length ?? 0) > 400) return '';
  const words: string[] = [], walk = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  while (walk.nextNode()) {
    const around = walk.currentNode.parentElement, left = but ? around?.closest(but) : null;
    if (!around?.closest(DRAWINGS) && (!left || left === element || !element.contains(left))) words.push(walk.currentNode.nodeValue ?? '');
  }
  return words.join(' ').replace(/\s+/g, ' ').trim();
}

const short = (text: string | null | undefined): string => {
  const words = text?.replace(/\s+/g, ' ').trim() ?? '';
  return words.length <= LONGEST ? words : '';
};

/** What a thing is called: the words in it, and when they are many, without the small ones that say what it does. */
const nameIn = (thing: Element): string => short(wordsIn(thing)) || short(wordsIn(thing, 'small, p'));

/** What a field is called: its label, else what is written for those who can't see it, else the example in it. */
function fieldName(field: Element): string {
  const input = field.matches('input, textarea, mat-select, select') ? field : field.querySelector('input, textarea, mat-select, select');
  const label = field.closest('mat-form-field')?.querySelector('mat-label') ?? (input?.id ? document.querySelector(`label[for="${CSS.escape(input.id)}"]`) : null);
  return short(label && wordsIn(label)) || short(input?.getAttribute('aria-label')) || short(input?.getAttribute('placeholder'));
}

/** The title an element stands under inside its parent: the last one before it. (In a row of cells or fields each has its own.) */
function titleBefore(element: Element): string {
  if (element.matches('td, th, mat-form-field')) return '';
  for (let one = element.previousElementSibling; one; one = one.previousElementSibling) {
    const title = one.matches(TITLE) ? one : (one.textContent?.length ?? 0) < 160 && !one.querySelector(FIELD) ? one.querySelector(TITLE) : null;
    // (what stands in a button is the button's own name, not a title for its neighbours; the page's name is known already,
    // and "Board" says less than what stands on it)
    const words = title?.getClientRects().length && !title.closest(`button, a, ${PAGE_NAME}`) ? short(wordsIn(title)) : '';
    if (words) return words;
  }
  return '';
}

/** The head of the column a table's cell stands in. */
function columnOf(cell: Element): string {
  const row = cell.parentElement, head = cell.closest('table')?.querySelector('tr');
  const name = [...cell.classList].find(c => c.startsWith('mat-column-') || c.startsWith('cdk-column-'));
  const th = name ? cell.closest('table')?.querySelector(`th.${CSS.escape(name)}`)
    : row && head && head !== row ? head.children[[...row.children].indexOf(cell)] : null;
  return th ? short(wordsIn(th)) : '';
}

/** A list or a menu that lies over the page belongs to what opened it. */
function openedBy(element: Element): Element | null {
  return element.matches('[role="listbox"][id], .mat-mdc-select-panel[id], .mat-mdc-menu-panel[id]')
    ? document.querySelector(`[aria-controls~="${CSS.escape(element.id)}"], [aria-owns~="${CSS.escape(element.id)}"]`) : null;
}

/** The page that is open: the builder says it itself (data-guide-page), the table is one before the start and one after it. */
export function openPage(): string {
  return document.querySelector<HTMLElement>('[data-guide-page]')?.dataset['guidePage']
    ?? (document.querySelector('app-play-game .lobby') ? 'lobby' : document.querySelector('app-play-game') ? 'table' : 'home');
}

/** Reads what was clicked, from the page alone: its own words, then the words around it, out to the first that names its part. */
export function lookAt(start: Element): Looked {
  const words: { text: string, far: number }[] = [], names: string[] = [];
  let far = 0;
  const say = (...texts: string[]) => {
    const fresh = texts.filter(text => text && !words.some(w => w.text === text));
    if (!fresh.length) return;
    words.push(...fresh.map(text => ({text, far})));
    far++;
  };
  /** The words so far are the maker's own (a card, a player's name): they say nothing about the app. */
  const forget = () => {
    words.length = 0;
    far = 0;
  };

  // What a closed list shows is the value: the name of the field comes before it
  const value = start.closest('mat-select, .mat-mdc-select-trigger');
  if (value) {
    say(start.closest<HTMLElement>('[data-guide-words]')?.dataset['guideWords'] ?? '', fieldName(value));
    say(short(wordsIn(value)));
  } else if (start.closest('mat-form-field') && !start.closest('button, mat-label')) {
    say(start.closest<HTMLElement>('[data-guide-words]')?.dataset['guideWords'] ?? '', fieldName(start.closest('mat-form-field')!));
  } else if (!start.matches('input, textarea')) say(short(wordsIn(start)));

  let from: Element | null = null;
  for (let one: Element | null = start; one && one !== document.body; from = one, one = openedBy(one) ?? one.parentElement) {
    const data = (one as HTMLElement).dataset ?? {};
    if (data['guideWords']) say(data['guideWords']);
    if (one.matches('mat-form-field, input, textarea, select')) say(fieldName(one));
    else if (one.matches(THING)) say(nameIn(one), short(one.getAttribute('aria-label')), short(one.getAttribute('title')));
    else if (one.matches('td')) say(columnOf(one));
    else if (one.hasAttribute('aria-label')) say(short(one.getAttribute('aria-label')));
    if (from?.parentElement === one) say(titleBefore(from));

    const place = data['place'];
    if (place?.startsWith('menu:') || one.matches(PAGE_NAME)) {
      forget(); // a page by its name: it is that page that is meant, whatever its name is elsewhere
      if (place) names.push(splitPlace(place).which);
      break;
    }
    if ('guideOwn' in data) forget();
    if (data['guide']) names.push(data['guide']);
    else if (place && placeOf(place)?.guide) names.push(placeOf(place)!.guide!);
    for (const area of GUIDE_AREAS) if (one.matches(area.at)) {
      if (area.own) forget();
      if (area.part) names.push(area.part);
    }
    if (names.length || one.matches('[data-guide-page]')) break; // what stands around it says less than its own name
    if (one.matches('mat-dialog-container')) {
      say(short(wordsIn(one.querySelector('h1, h2, .title-text') ?? one)));
      break;
    }
  }
  return {page: openPage(), words, names};
}
