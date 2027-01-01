import {AfterViewInit, Directive, DoCheck, ElementRef, NgZone, OnDestroy, inject, input} from '@angular/core';
import {FormulaNamesService} from "../services/formula-names.service";
import {rowNamesAt, rowTableAt} from "../functions/row-table";
import {ruleWordsAt} from "../functions/rule-words";
import {chanceAt} from "../functions/chance";
import {FormulaFocusService} from "../services/formula-focus.service";
import {MatTooltip} from "@angular/material/tooltip";
import {FormulaPartKind, NameOwner, formulaParts, markMissing, ownerHint} from "../functions/formula-parts";
import {NameUsesService} from "../services/name-uses.service";
import {NamedThing} from "../services/game-variants.service";
import {MissingName, MissingNameService, Takes} from "../services/missing-name.service";
import {Completion, Completions, FormulaCompleteService} from "../services/formula-complete.service";
import {HandedOutService} from '../places/handed-out.service';
import {FormulaWord, FormulaWordsService, WordGroup} from "../services/formula-words.service";
import {FormulaReadService, ReadPart, partsOfReading} from "../services/formula-read.service";
import {FormulaPart} from "../functions/formula-parts";
import {BuilderFeaturesService} from "../../create-game/features/builder-features.service";

/**
 * Colours the game's own names inside a formula field (an input can't colour part of its text): a see-through
 * copy of the text lies exactly over the field with the names in their colours, and the field's own text is
 * hidden while it has any. Colour only, never bold: a wider letter would no longer sit where the caret is.
 * A value without such a name is left alone.
 *
 * v0.49: a name that names nothing of the game gets a dotted underline (the engine says which, after a pause in
 * typing), and the strip above the field offers what to do about it (`<app-missing-name>` draws it).
 *
 * v0.50 (n-formula-autocomplete): as a name is typed, a list under the field offers what fits there (after a dot,
 * what the value before it has; a new word, the game's words, functions, players and choices), each with a note.
 * The first one shows in grey after the caret when the caret is at the end; Tab or Enter takes the one picked,
 * the arrows move, Esc closes. A box that takes no formula ('none') offers nothing.
 */
/** v0.49: the kinds of name that lead somewhere (coloured ones): whose names, the game's functions, values. */
const FOLLOWED = new Set<FormulaPartKind>(['game', 'player', 'card', 'column', 'function', 'value']);

/** v0.53: one of the engine's words in a formula: where it stands, and its row on the Formula words page. */
interface EngineSpan {
  start: number;
  end: number;
  word: FormulaWord;
}

/** v0.53: the groups of words that can follow what is before a dot (DotSubject of NameUsesService); none: no word of the engine's. */
const AFTER_DOT: Record<string, WordGroup[]> = {
  game: ['game'], cell: ['cell'], card: ['card'], player: ['player'], team: ['side'], row: ['row'],
  table: ['list', 'row'], tables: [], cards: ['list'], cells: ['list'], players: ['list'], teams: ['list'],
  timer: ['timer'],
};
const DOTTED: WordGroup[] = ['game', 'cell', 'card', 'player', 'side', 'row', 'list', 'timer'];

/** v0.61: the browser keeps the coloured copy on its field by itself, wherever that moves (CSS anchor positioning). */
const HOLDS_ON = typeof CSS !== 'undefined' && CSS.supports?.('top', 'anchor(top)') && CSS.supports('width', 'anchor-size(width)');
let inks = 0;

@Directive({selector: 'input[appFormulaInk]'})
export class FormulaInkDirective implements AfterViewInit, DoCheck, OnDestroy {
  private input: HTMLInputElement = inject(ElementRef).nativeElement;
  /** The field's hint tooltip, if it has one (hidden while the list is open). */
  private tooltip = inject(MatTooltip, {optional: true, self: true});
  private tooltipOff = false;
  private names = inject(FormulaNamesService);
  private zone = inject(NgZone);
  private uses = inject(NameUsesService);
  private missingNames = inject(MissingNameService);
  private complete = inject(FormulaCompleteService);
  private handedOut = inject(HandedOutService);
  /** v0.53: the side panel's Map follows the formula field last written in */
  private followed = inject(FormulaFocusService);
  /** v0.51: the Formula words page (the list's foot, the pill on a language word) */
  private formulaWords = inject(FormulaWordsService);
  /** The language word at the caret the pill tells about, when it is on one and on no name of the game's */
  private aboutWord: FormulaWord | undefined;
  private read = inject(FormulaReadService);
  private features = inject(BuilderFeaturesService);
  private shownRead = -1;
  private shownWords = -1;
  /** The last text whose reading came, and its parts (drawn for the letters not changed while the next one comes). */
  private readText = '';
  private readParts: FormulaPart[] = [];
  /** v0.50: the list under the field, what it offers, which one is picked, and the grey rest of the first. */
  private menu: HTMLDivElement | null = null;
  private offered: Completions | null = null;
  private picked = 0;
  private ghost = '';
  private asked = 0;
  private askTimer = 0;

  /**
   * v0.49: what the box takes (a number, a condition, a player...), the first clue to a missing name's type. 'none':
   * a box that is no formula (a name, a description): its names are coloured but never offered.
   */
  readonly inkTakes = input<Takes | 'none' | null>(null);
  /** v0.49: names the formula may read besides the game's (a function's inputs): never missing. */
  readonly inkLocals = input<string[] | null>(null);
  /** v0.49: the field is a cell (or a column's formula) of this table (its other columns are known there). */
  readonly inkTable = input<string | null>(null);

  /**
   * v0.50: the table row. reads here: the field's own (a table's cell or column formula), else the part's "For each
   * row of" table (rowTableAt). One answer for the list, the missing names, Go to and the board's lights.
   */
  /** v0.51: what the rule around the field gives its formulas (moved, changed:player); null outside a rule. */
  ruleWords(): string[] | null {
    return ruleWordsAt(this.input);
  }

  rowTable(): string | null {
    return this.inkTable() ?? rowTableAt(this.input);
  }

  /** The names the formula reads as they are: the box's own (a function's inputs) and, v0.52, the named rows around it. */
  locals(): string[] | null {
    const rows = this.inkTable() ? [] : rowNamesAt(this.input);
    const own = this.inkLocals();
    return rows.length ? [...(own ?? []), ...rows] : own;
  }
  /** The missing names of the text shown (null: not known yet). */
  private missing: MissingName[] | null = null;
  private shownMissing: MissingName[] | null = null;
  private shownVersion = -1;
  /** v0.48: "go to" the thing named where the caret is (under the field while it has the caret; phones too). */
  private link: HTMLButtonElement | null = null;
  private linked: NamedThing | undefined;

  private mirror: HTMLDivElement | null = null;
  private line: HTMLSpanElement | null = null;
  private shown: string | null = null;
  private shownNames: unknown = null;
  private scrolled = -1;
  private frame = 0;
  private resize: ResizeObserver | null = null;
  private readonly onFocus = () => {
    this.follow();
    if (this.inkTakes() !== 'none')
      this.zone.run(() => this.followed.enter({
        input: this.input, table: this.rowTable(), locals: this.locals(), words: this.ruleWords(), takes: this.inkTakes(),
        chance: chanceAt(this.input),
      }));
    // v0.50: an empty formula field offers what a name starts with (game, me, row...) as soon as it is entered
    if (!this.input.value.trim()) this.askMenu();
    setTimeout(() => this.showLink(), 0);
    this.look();
  };
  private readonly onBlur = (event: FocusEvent) => {
    this.closeMenu();
    cancelAnimationFrame(this.frame);
    this.frame = 0;
    this.hideLink();
    this.zone.run(() => this.missingNames.left(this.input, event.relatedTarget as Element | null));
    // The browser scrolls a field back to its start once it is left
    setTimeout(() => this.scroll(), 0);
    void this.spellNames();
  };
  /** v0.50: the page (or a panel) scrolled: the open list follows its field, and closes once the field is out of sight. */
  private readonly onScroll = (event: Event) => {
    if (this.whyOn && event.target !== this.menu) {
      this.zone.run(() => this.closeMenu());
      return;
    }
    if (!this.offered || !this.menu || this.menu.hidden || event.target === this.menu) return;
    const box = this.input.getBoundingClientRect();
    if (box.bottom < 0 || box.top > window.innerHeight) {
      this.zone.run(() => this.closeMenu());
      return;
    }
    this.showMenu();
  };
  private readonly onInput = () => {
    this.zone.run(() => this.followed.typed(this.input));
    this.askMenu();
    this.draw();
    this.showLink();
    this.look();
  };
  /** v0.49: Esc hides the strip's name in this field; Alt+Enter moves the focus into the strip. */
  private readonly onKey = (event: KeyboardEvent) => {
    // v0.50: Ctrl+Space opens the list where the caret is, even with nothing typed there
    if (event.key === ' ' && (event.ctrlKey || event.metaKey) && this.inkTakes() !== 'none') {
      event.preventDefault();
      this.askMenu(true);
      return;
    }
    if (this.menuKey(event)) return;
    const strip = this.missingNames.strip();
    if (strip?.input !== this.input) return;
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      this.zone.run(() => this.missingNames.dismiss());
    } else if (event.key === 'Enter' && event.altKey) {
      event.preventDefault();
      this.zone.run(() => this.missingNames.focusStrip$.next());
    }
  };
  /** The caret moved (a click, a tap, an arrow key): what it is on may change. Ctrl+click goes there at once. */
  private readonly onCaret = (event: Event) => {
    // v0.50: the caret left the word the list was for (Home, an arrow, a click elsewhere): the list goes
    const at = this.input.selectionStart ?? 0;
    const moved = event instanceof MouseEvent || (event instanceof KeyboardEvent && /^(Arrow(Left|Right)|Home|End|Page(Up|Down))$/.test(event.key));
    if (moved && this.whyOn) this.closeMenu();
    if (moved && this.offered && (at < this.offered.from || this.input.selectionEnd !== at
        || /[^\p{L}\p{N}_]/u.test(this.input.value.slice(this.offered.from, at)))) this.closeMenu();
    if (event instanceof MouseEvent && (event.ctrlKey || event.metaKey)) {
      const thing = this.thingAtCaret();
      if (thing) {
        event.preventDefault();
        this.go(thing);
        return;
      }
      // v0.53: a word of the engine's opens Formula words, as a name of the game's opens where it is made
      const caret = this.input.selectionStart;
      const engine = caret != null && this.input.selectionEnd === caret ? this.engineAt(caret) : undefined;
      if (engine) {
        event.preventDefault();
        this.openWord(engine.word, caret!);
        return;
      }
    }
    // v0.53: the Map follows the caret within the field too
    if (moved) this.zone.run(() => this.followed.typed(this.input));
    this.showLink();
  };

  /**
   * A middle click goes to the name under the pointer, as Ctrl+click does (v0.48, PO). It never starts the
   * browser's scrolling circle (nor pastes) over a formula field. The caret doesn't move on a middle click, so the
   * letter under the pointer is found on the coloured copy, which covers the field letter for letter.
   */
  private readonly onMiddleDown = (event: MouseEvent) => {
    if (event.button !== 1) return;
    event.preventDefault();
  };
  private readonly onMiddleClick = (event: MouseEvent) => {
    if (event.button !== 1) return;
    event.preventDefault();
    const at = this.offsetAt(event.clientX, event.clientY);
    const thing = at == null ? undefined : this.followable(at);
    if (thing) {
      event.stopPropagation();
      this.go(thing);
      return;
    }
    // v0.53: a word of the engine's: Formula words, with Back to this field
    const engine = at == null ? undefined : this.engineAt(at, true);
    if (engine) {
      event.stopPropagation();
      this.openWord(engine.word, this.input.selectionStart ?? engine.end);
    }
  };

  /**
   * v0.48: the pointer is a hand over a name that can be followed (Ctrl+click, middle click), the text cursor
   * elsewhere. Only the coloured names are measured (one box each), at most once a frame, so a long formula stays
   * light under a moving mouse.
   */
  private hover = 0;
  private readonly onHover = (event: MouseEvent) => {
    if (this.hover) return;
    const {clientX: x, clientY: y} = event;
    this.hover = requestAnimationFrame(() => {
      this.hover = 0;
      const followable = this.nameAt(x, y);
      this.input.style.cursor = followable ? 'pointer' : '';
    });
  };
  private readonly onLeave = () => {
    cancelAnimationFrame(this.hover);
    this.hover = 0;
    this.input.style.cursor = '';
  };

  /** Whether a coloured name under this point names something of the game that can be gone to. */
  private nameAt(x: number, y: number): boolean {
    if (!this.line || !this.mirror || this.mirror.hidden) return false;
    const box = this.input.getBoundingClientRect();
    if (y < box.top || y > box.bottom || x < box.left || x > box.right) return false;
    let offset = 0;
    for (const node of Array.from(this.line.childNodes)) {
      const length = node.textContent?.length ?? 0;
      if (node instanceof HTMLElement) {
        const name = node.getBoundingClientRect();
        if (x >= name.left && x < name.right) return !!this.followable(offset + 1) || !!this.engineAt(offset + 1);
      }
      offset += length;
    }
    return false;
  }

  /** Which letter of the text is under this point (its index), read on the coloured copy; null: none. */
  private offsetAt(x: number, y: number): number | null {
    if (!this.line || !this.mirror || this.mirror.hidden) return null;
    const box = this.input.getBoundingClientRect();
    if (y < box.top || y > box.bottom) return null;
    const range = document.createRange();
    const walker = document.createTreeWalker(this.line, NodeFilter.SHOW_TEXT);
    let offset = 0;
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
      const length = node.textContent?.length ?? 0;
      for (let i = 0; i < length; i++) {
        range.setStart(node, i);
        range.setEnd(node, i + 1);
        const letter = range.getBoundingClientRect();
        if (x >= letter.left && x < letter.right) return offset + i;
      }
      offset += length;
    }
    return null;
  }

  ngAfterViewInit() {
    // v0.50: a formula is not prose: no spell check line, and a phone keyboard neither capitalises nor corrects
    // it (game.Round must stay game.Round); the field's own list replaces the browser's
    this.input.spellcheck = false;
    for (const [name, value] of [['autocapitalize', 'off'], ['autocorrect', 'off'], ['autocomplete', 'off']])
      this.input.setAttribute(name, value);
    this.mirror = document.createElement('div');
    this.mirror.className = 'formula-ink';
    this.mirror.setAttribute('aria-hidden', 'true');
    this.line = document.createElement('span');
    this.mirror.appendChild(this.line);
    this.input.insertAdjacentElement('afterend', this.mirror);
    if (HOLDS_ON) {
      const name = `--ink-${++inks}`;
      this.input.style.setProperty('anchor-name', name);
      this.mirror.style.setProperty('position-anchor', name);
      this.mirror.classList.add('holds-on');
    }
    this.zone.runOutsideAngular(() => {
      this.input.addEventListener('focus', this.onFocus);
      this.input.addEventListener('blur', this.onBlur);
      this.input.addEventListener('input', this.onInput);
      this.input.addEventListener('click', this.onCaret);
      this.input.addEventListener('keyup', this.onCaret);
      this.input.addEventListener('mousedown', this.onMiddleDown);
      this.input.addEventListener('auxclick', this.onMiddleClick);
      this.input.addEventListener('mousemove', this.onHover);
      window.addEventListener('scroll', this.onScroll, true);
      this.input.addEventListener('mouseleave', this.onLeave);
      this.input.addEventListener('keydown', this.onKey);
      this.input.addEventListener('scroll', () => this.scroll());
      this.resize = new ResizeObserver(seen => seen.some(s => s.target === this.input) ? this.place() : this.follows());
      this.resize.observe(this.input);
    });
    this.draw();
  }

  /** Values also arrive from the form (import, undo, a picker): look at what the field holds after each check. */
  ngDoCheck() {
    if (!this.mirror) return;
    // The game's names changed: what is missing must be asked again (the focused field asks at once)
    const version = this.missingNames.version();
    if (version !== this.shownVersion) {
      this.shownVersion = version;
      const had = !!this.missing?.length;
      this.missing = null;
      if (had || document.activeElement === this.input) this.look();
    }
    this.draw();
  }

  ngOnDestroy() {
    cancelAnimationFrame(this.frame);
    this.resize?.disconnect();
    this.input.removeEventListener('focus', this.onFocus);
    this.input.removeEventListener('blur', this.onBlur);
    this.input.removeEventListener('input', this.onInput);
    this.input.removeEventListener('click', this.onCaret);
    this.input.removeEventListener('keyup', this.onCaret);
    this.input.removeEventListener('mousedown', this.onMiddleDown);
    this.input.removeEventListener('auxclick', this.onMiddleClick);
    this.input.removeEventListener('mousemove', this.onHover);
    window.removeEventListener('scroll', this.onScroll, true);
    this.input.removeEventListener('mouseleave', this.onLeave);
    this.input.removeEventListener('keydown', this.onKey);
    cancelAnimationFrame(this.hover);
    this.missingNames.left(this.input, null);
    this.followed.gone(this.input);
    this.mirror?.remove();
    this.link?.remove();
    clearTimeout(this.askTimer);
    this.menu?.remove();
  }

  // ---- v0.50: what fits where the caret is

  /** Asks, after a short pause in typing, what fits where the caret is. */
  private askMenu(open = false) {
    clearTimeout(this.askTimer);
    if (this.inkTakes() === 'none') return;
    const asked = ++this.asked;
    this.askTimer = window.setTimeout(async () => {
      const text = this.input.value, caret = this.input.selectionStart ?? text.length;
      if (this.input.selectionEnd !== caret) return this.closeMenu();
      // v0.50: a message is words; only its {formula} parts are formulas (as the engine fills them in)
      if (this.isText() && text.lastIndexOf('{', caret - 1) <= text.lastIndexOf('}', caret - 1)) return this.closeMenu();
      const found = await this.complete.at(text, caret, this.rowTable(), this.locals(), open, this.ruleWords(), this.listOf(), chanceAt(this.input));
      // Typed on meanwhile, or left: this answer is for text that is gone
      if (asked !== this.asked || document.activeElement !== this.input || this.input.value !== text) return;
      if (!found?.items.length) {
        // v0.53: nothing can follow here and the engine says why: one quiet line instead of nothing
        if (found?.why) return this.showWhy(found.why);
        return this.closeMenu();
      }
      // v0.63: a word whose feature is off is not offered (written out it works, and switches the feature on). The engine's
      // words only: a function's input may be called "team" ("tables" comes as a value, and nothing of a game can have that name)
      const later = (item: Completion) => ['word', 'list', 'function'].includes(item.kind) || item.text === 'tables'
        ? this.features.wordLeftOut(item.text) : undefined;
      this.offered = {...found, items: found.items.filter(item => !later(item))};
      if (!this.offered.items.length) return this.closeMenu();
      this.moreInFeatures = this.offered.items.length < found.items.length;
      this.picked = 0;
      this.showMenu();
      this.offer(); // v0.50: the name being typed is not "missing" while the list can finish it
    }, 120);
  }

  /** v0.57: the list the box takes one of (sound, icon, color; v0.59: effect, animation, ends), if it does. */
  private listOf(): string | null {
    return ['sound', 'icon', 'color', 'effect', 'animation', 'ends'].includes(this.inkTakes() ?? '') ? this.inkTakes() ?? null : null;
  }

  /** Words with {formula} parts: a message, or what stands over an effect's target. */
  private isText(): boolean {
    return this.inkTakes() === 'text' || this.inkTakes() === 'effectText';
  }

  private showMenu() {
    const offered = this.offered;
    if (!offered) return;
    if (!this.menu) {
      this.menu = document.createElement('div');
      this.menu.className = 'formula-complete';
      this.menu.setAttribute('role', 'listbox');
      this.menu.addEventListener('mousedown', e => e.preventDefault());
      document.body.appendChild(this.menu);
    }
    this.menu.hidden = false;
    this.menu.replaceChildren(...offered.items.map((item, i) => {
      const row = document.createElement('div');
      row.className = 'formula-complete-item' + (i === this.picked ? ' picked' : '');
      row.setAttribute('role', 'option');
      const name = document.createElement('span');
      // v0.53: the engine's words in the list wear the colour they get in the formula (the game's functions, theirs)
      const own = item.kind === 'function' && item.note === "the game's function";
      name.className = 'formula-complete-name fx-' + (['list', 'word'].includes(item.kind) || (item.kind === 'function' && !own) ? 'engine'
        : ['game', 'player', 'card', 'column', 'function', 'value'].includes(item.kind) ? item.kind : 'plain');
      name.textContent = item.text + (item.call ? '( )' : '');
      row.appendChild(name);
      if (item.note) {
        const note = document.createElement('span');
        note.className = 'formula-complete-note';
        note.textContent = item.note;
        row.appendChild(note);
        row.title = `${item.text}: ${item.note}`;
      }
      row.addEventListener('click', () => this.take(item));
      return row;
    }), ...this.moreInFeatures ? [this.footButton('More in Features', () => this.features.showList(this.input), 'features.more-in-features')] : [],
      ...this.handedOut.has('bar.words') ? [this.menuFoot(offered.items[this.picked])] : []);
    this.menu.querySelector('.picked')?.scrollIntoView({block: 'nearest'});
    this.placeMenu();
    // v0.50: the field's own tooltip (its hint) would lie over the list on a phone: hidden while the list is open
    if (this.tooltip && !this.tooltip.disabled) {
      this.tooltip.disabled = true;
      this.tooltipOff = true;
    }
    this.setGhost();
  }

  /** v0.53: the list says why nothing can follow (the engine's `why`), as one quiet line where the list would be. */
  private whyOn = false;
  private showWhy(why: string) {
    if (!this.menu) {
      this.menu = document.createElement('div');
      this.menu.className = 'formula-complete';
      this.menu.setAttribute('role', 'listbox');
      this.menu.addEventListener('mousedown', e => e.preventDefault());
      document.body.appendChild(this.menu);
    }
    this.offered = null;
    this.whyOn = true;
    const line = document.createElement('div');
    line.className = 'formula-complete-why';
    line.setAttribute('role', 'status');
    line.textContent = why;
    this.menu.hidden = false;
    this.menu.replaceChildren(line);
    this.placeMenu();
  }

  /** Under the field; above it when there is no room below (a phone's keyboard); never past the screen's edge. */
  private placeMenu() {
    if (!this.menu) return;
    const box = this.input.getBoundingClientRect();
    const width = Math.min(Math.max(box.width, 240), 380, window.innerWidth - 8);
    this.menu.style.width = `${width}px`;
    this.menu.style.left = `${Math.round(Math.max(4, Math.min(box.left, window.innerWidth - width - 4)))}px`;
    // Under the field; above it when there is no room below (a phone's keyboard)
    // v0.50: never past the screen's edge (a phone on its side has little room either way): the list gets the room left
    const screen = window.visualViewport?.height ?? window.innerHeight;
    const below = screen - box.bottom;
    this.menu.style.maxHeight = '';
    const height = Math.min(this.menu.scrollHeight, 220);
    const under = below >= height + 8 || below > box.top;
    const room = Math.max(80, Math.floor((under ? below : box.top) - 8));
    const shown = Math.min(height, room);
    this.menu.style.maxHeight = `${shown}px`;
    this.menu.style.top = under ? `${Math.round(box.bottom + 4)}px` : `${Math.round(Math.max(4, box.top - shown - 4))}px`;
  }

  /**
   * v0.51: the list's foot: the Formula words page, on the picked word when it is one of the language's (top, max),
   * else the whole page. Kept at the list's bottom while it scrolls.
   */
  private menuFoot(item: Completion | undefined): HTMLElement {
    const from = this.offered?.from ?? 0;
    const word = item && ['function', 'list', 'word', 'value'].includes(item.kind) ? this.aboutAt(item.text, from) : undefined;
    return this.footButton(word ? `More about ${word.word} in Formula words` : 'All formula words', () =>
      this.formulaWords.open(word ? {word: word.word, of: word.group} : {}, {input: this.input, caret: this.input.selectionStart ?? this.input.value.length}));
  }

  /** v0.63: words were left out of the list, because their feature is off: a quiet line says where they are. */
  private moreInFeatures = false;

  private footButton(text: string, press: () => void, guide = 'formulas/every-word-in-one-list'): HTMLElement {
    const foot = document.createElement('button');
    foot.type = 'button';
    foot.className = 'formula-complete-foot';
    foot.textContent = text;
    foot.dataset['guide'] = guide;
    foot.addEventListener('click', () => {
      this.closeMenu();
      this.zone.run(press);
    });
    return foot;
  }

  /** The language's word written at a place: after a dot the one of what is before it (a cell's left, a timer's left). */
  private aboutAt(word: string, start: number): FormulaWord | undefined {
    const before = this.input.value.slice(0, start).trimEnd();
    if (!before.endsWith('.')) return this.formulaWords.about(word, false);
    const groups = AFTER_DOT[this.uses.dotSubject(this.input.value, before.length - 1, this.rowTable()) ?? ''];
    return (groups && this.formulaWords.find(word, groups)) ?? this.formulaWords.about(word, true);
  }

  /** The grey rest of the picked one after the caret, when the caret is at the end and it starts with what is typed. */
  private setGhost() {
    const offered = this.offered, item = offered?.items[this.picked];
    const text = this.input.value;
    const typed = offered ? text.slice(offered.from, this.input.selectionStart ?? text.length) : '';
    const ghost = item && offered && offered.to === text.length && (this.input.selectionStart ?? -1) === text.length
      && item.text.toLowerCase().startsWith(typed.toLowerCase()) ? item.text.slice(typed.length) : '';
    if (ghost === this.ghost) return;
    this.ghost = ghost;
    this.shown = null;
    this.draw();
  }

  private closeMenu() {
    clearTimeout(this.askTimer);
    this.asked++;
    const wasOpen = !!this.offered;
    this.offered = null;
    this.whyOn = false;
    if (this.menu) this.menu.hidden = true;
    if (this.tooltipOff && this.tooltip) {
      this.tooltip.disabled = false;
      this.tooltipOff = false;
    }
    if (wasOpen) {
      this.showLink(); // a name the list held back as being typed may be missing after all
      this.draw();
    }
    if (this.ghost) {
      this.ghost = '';
      this.shown = null;
      this.draw();
    }
  }

  /** The keys the list takes while it is open: true when one was used. */
  private menuKey(event: KeyboardEvent): boolean {
    const offered = this.offered;
    if (!offered || !this.menu || this.menu.hidden) return false;
    const count = offered.items.length;
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      this.picked = (this.picked + (event.key === 'ArrowDown' ? 1 : count - 1)) % count;
      this.showMenu();
    } else if (event.key === 'Tab' && this.picked === 0 && this.input.value.trim() === '') {
      return false; // v0.63: nothing typed and nothing chosen: Tab goes on to the next box
    } else if ((event.key === 'Tab' && !event.shiftKey) || (event.key === 'Enter' && !event.altKey)) {
      this.take(offered.items[this.picked]);
    } else if (event.key === 'Escape') {
      this.closeMenu();
    } else {
      return false;
    }
    event.preventDefault();
    event.stopPropagation();
    return true;
  }

  /** Writes the one taken in place of the word being typed (a call gets its "(" and the caret inside). */
  private take(item: Completion) {
    const offered = this.offered;
    if (!offered) return;
    const text = this.input.value;
    // v0.50: the word as it is now (typing may have gone on since the list was asked, or the caret moved within it)
    const caret = Math.max(offered.from, Math.min(this.input.selectionStart ?? text.length, text.length));
    let end = caret;
    while (end < text.length && /[\p{L}\p{N}_]/u.test(text[end])) end++;
    const after = text.slice(end);
    const call = item.call && !/^\s*\(/.test(after);
    const written = item.text + (call ? '()' : '');
    this.input.value = text.slice(0, offered.from) + written + after;
    const placed = offered.from + written.length - (call ? 1 : 0);
    this.input.setSelectionRange(placed, placed);
    this.closeMenu();
    // The form hears it as typing (and the field looks again at what is missing)
    this.input.dispatchEvent(new Event('input', {bubbles: true}));
  }

  private draw() {
    const text = this.input.value, names = this.names.names;
    const missing = this.missingOf(text);
    const read = this.read.version();
    const knownWords = this.formulaWords.latest.length;
    if (text === this.shown && names === this.shownNames && missing === this.shownMissing && read === this.shownRead
      && knownWords === this.shownWords) return;
    this.shownWords = knownWords;
    this.shown = text;
    this.shownNames = names;
    this.shownMissing = missing;
    this.shownRead = read;
    const parts = this.withEngine(text, markMissing(this.partsOf(text), missing));
    const inked = parts.some(p => p.kind !== 'plain') || !!this.ghost;
    this.input.classList.toggle('formula-inked', inked);
    this.mirror!.hidden = !inked;
    // v0.54: and with or without brackets is said at the formula, on hover (the or is underlined)
    const mixed = parts.find(part => part.kind === 'mixed')?.hint;
    if (mixed) this.input.title = mixed;
    else if (this.input.title.startsWith('and with or without brackets')) this.input.removeAttribute('title');
    this.line!.replaceChildren(...(inked ? parts : []).map(part => {
      if (part.kind === 'plain') return document.createTextNode(part.text);
      const name = document.createElement('span');
      name.className = 'fx-' + part.kind;
      name.textContent = part.text;
      return name;
    }), ...(inked && this.ghost ? [Object.assign(document.createElement('span'), {className: 'fx-ghost', textContent: this.ghost})] : []));
    if (inked) {
      this.place();
      this.scroll();
    }
  }

  /** The copy sits exactly on the field and writes with its font, so each letter covers its own. */
  private place() {
    if (!this.mirror || this.mirror.hidden) return;
    this.follows();
    const style = getComputedStyle(this.input);
    const copy = this.mirror.style;
    copy.font = style.font;
    copy.letterSpacing = style.letterSpacing;
    copy.paddingLeft = `calc(${style.paddingLeft} + ${style.borderLeftWidth})`;
    copy.paddingRight = `calc(${style.paddingRight} + ${style.borderRightWidth})`;
    copy.textIndent = style.textIndent;
    copy.textAlign = style.textAlign;
  }

  /**
   * v0.61: only for a browser that can't hold the copy on its field by itself (see .holds-on): the field also moves when
   * something above it opens, closes or wraps, and then one of the elements around both gets another size.
   */
  private follows() {
    if (HOLDS_ON || !this.mirror || this.mirror.hidden) return;
    const copy = this.mirror.style;
    copy.left = this.input.offsetLeft + 'px';
    copy.top = this.input.offsetTop + 'px';
    copy.width = this.input.offsetWidth + 'px';
    copy.height = this.input.offsetHeight + 'px';
    const within = this.input.offsetParent;
    if (within === this.within) return;
    for (let e = this.within ? this.input.parentElement : null; e; e = e === this.within ? null : e.parentElement) this.resize?.unobserve(e);
    this.within = within;
    for (let e = within ? this.input.parentElement : null; e; e = e === within ? null : e.parentElement) this.resize?.observe(e);
  }

  private within: Element | null = null;

  private scroll() {
    if (!this.line || this.input.scrollLeft === this.scrolled) return;
    this.scrolled = this.input.scrollLeft;
    this.line.style.transform = `translateX(${-this.scrolled}px)`;
  }

  // ---- v0.53: the engine's own words (top, count, max, game...) in a colour of their own

  /**
   * The engine's words the formula really reaches: after a dot, a word of what the dot follows (top after a cell,
   * count after a list, not top after a player), at the start a start word (game, me), a word the field's rule gives
   * (moved), and a function before "(". A typo, or a word where the engine has none, stays plain. Only plain text
   * is looked at (a game's name is coloured by the reading already), and never a quoted text.
   */
  private engineSpansIn(text: string, parts: FormulaPart[]): EngineSpan[] {
    if (this.inkTakes() === 'none' || !this.formulaWords.latest.length) return [];
    const pieces = this.pieces(text);
    const given = (this.ruleWords() ?? []).map(w => w.toLowerCase());
    const table = this.rowTable();
    const spans: EngineSpan[] = [];
    let at = 0;
    for (const part of parts) {
      const from = at;
      at += part.text.length;
      if (part.kind !== 'plain') continue;
      for (const m of part.text.matchAll(/[A-Za-z_]\w*/g)) {
        const start = from + m.index!, end = start + m[0].length;
        const piece = pieces.find(p => start >= p.at && end <= p.at + p.text.length);
        if (!piece || (text.slice(piece.at, start).match(/"/g)?.length ?? 0) % 2) continue;
        const before = text.slice(0, start).trimEnd();
        const call = text.slice(end).trimStart().startsWith('(');
        let word: FormulaWord | undefined;
        if (/[\w)\]]\s*\.$/.test(before) && !/\d\s*\.$/.test(before)) {
          const subject = this.uses.dotSubject(text, before.length - 1, table);
          const groups = subject && AFTER_DOT[subject] ? AFTER_DOT[subject] : DOTTED;
          word = this.formulaWords.find(m[0], groups);
        } else if (before.endsWith('.')) {
          continue;
        } else {
          word = this.formulaWords.find(m[0], ['start'])
            ?? (given.includes(m[0].toLowerCase()) ? this.formulaWords.find(m[0], ['rule']) : undefined)
            ?? (call ? this.formulaWords.find(m[0], ['function']) : undefined);
        }
        if (word) spans.push({start, end, word});
      }
    }
    return spans;
  }

  /** The parts with the engine's words cut out of the plain text as their own kind. */
  private withEngine(text: string, parts: FormulaPart[]): FormulaPart[] {
    const spans = this.engineSpansIn(text, parts);
    if (!spans.length) return parts;
    const out: FormulaPart[] = [];
    let at = 0;
    for (const part of parts) {
      const end = at + part.text.length;
      const inside = part.kind === 'plain' ? spans.filter(s => s.start >= at && s.end <= end) : [];
      let cut = at;
      for (const s of inside) {
        if (s.start > cut) out.push({text: text.slice(cut, s.start), kind: 'plain'});
        out.push({text: text.slice(s.start, s.end), kind: 'engine', hint: `a word of the engine: ${s.word.note}`});
        cut = s.end;
      }
      if (!inside.length) out.push(part);
      else if (cut < end) out.push({text: text.slice(cut, end), kind: 'plain'});
      at = end;
    }
    return out;
  }

  /**
   * The engine's word at a caret place (`inside`: a letter under the pointer, not the place after the last letter).
   * Like a name of the game's, it can be followed: Ctrl+click and a middle click open its row on Formula words.
   */
  private engineAt(at: number, inside = false): EngineSpan | undefined {
    const text = this.input.value;
    const parts = markMissing(this.partsOf(text), this.missingOf(text));
    return this.engineSpansIn(text, parts).find(s => s.start <= at && (inside ? at < s.end : at <= s.end));
  }

  /** Opens Formula words on the word; Back (the browser's, a phone's gesture, Close) returns to this field and caret. */
  private openWord(word: FormulaWord, caret = this.input.selectionStart ?? this.input.value.length) {
    this.hideLink();
    this.closeMenu();
    this.zone.run(() => this.formulaWords.open({word: word.word, of: word.group}, {input: this.input, caret}));
  }

  private thingAtCaret(): NamedThing | undefined {
    const at = this.input.selectionStart;
    if (at == null || this.input.selectionEnd !== at) return undefined;
    return this.followable(at);
  }

  /**
   * v0.49: what a name at `at` (a caret place: the letter before or after it) leads to, only when it is coloured:
   * the colours and every way to go to a name (the pill, Ctrl+click, the pointing hand) are one rule, so a name
   * the formula doesn't read (row.Side, a missing name) is neither coloured nor followed.
   */
  private followable(at: number): NamedThing | undefined {
    if (!this.kindsAt(at).some(kind => FOLLOWED.has(kind))) return undefined;
    // v0.50: what the engine's reading says the name is (finding 20: the colour and Go to are one reading)
    const part = this.readAt(at);
    if (!part?.thing) return undefined;
    const thing = this.uses.find({kind: part.thing, name: this.input.value.slice(part.start, part.end), of: part.of ?? null});
    return thing?.at ? thing : undefined;
  }

  // ---- v0.50: the engine's reading of the field (FormulaReadService; PO finding 20)

  /**
   * The formula pieces of the field, each with where it starts: a message's {parts}, a list of cells or players
   * split at its top-level commas, else the whole text. Each is read by the engine on its own (as the engine works
   * them out).
   */
  private pieces(text: string): { text: string, at: number }[] {
    const takes = this.inkTakes();
    if (this.isText()) return [...text.matchAll(/\{([^{}]*)\}/g)].map(m => ({text: m[1], at: m.index! + 1}));
    if (takes === 'cells' || takes === 'cards' || takes === 'players' || takes === 'player' || takes === 'spots') {
      const found: { text: string, at: number }[] = [];
      let depth = 0, start = 0, quoted = false;
      for (let i = 0; i <= text.length; i++) {
        const c = text[i];
        if (c === '"') quoted = !quoted;
        else if (!quoted && c === '(') depth++;
        else if (!quoted && c === ')') depth--;
        if (i === text.length || (c === ',' && depth === 0 && !quoted)) {
          found.push({text: text.slice(start, i), at: start});
          start = i + 1;
        }
      }
      return found;
    }
    return [{text, at: 0}];
  }

  /**
   * v0.50 (PO finding 21): once the caret leaves the field, each name is written as the game writes it (cost is
   * Cost, game.round is game.Round). Only capitals change, so nothing moves under the reader; a field typed in
   * again meanwhile is left as it is.
   */
  private async spellNames() {
    if (this.inkTakes() === 'none') return;
    const text = this.input.value;
    const pieces = this.pieces(text).filter(p => /[\p{L}_]/u.test(p.text));
    if (!pieces.length) return;
    const spelled = await this.read.spell(pieces.map(p => p.text), this.rowTable(), this.locals(), this.listOf());
    if (this.input.value !== text || document.activeElement === this.input) return;
    let result = text;
    for (let i = pieces.length - 1; i >= 0; i--) {
      const {text: piece, at} = pieces[i];
      if (spelled[i] === piece || spelled[i].length !== piece.length) continue;
      result = result.slice(0, at) + spelled[i] + result.slice(at + piece.length);
    }
    if (result === text) return;
    this.zone.run(() => {
      this.input.value = result;
      // The form hears it as typing
      this.input.dispatchEvent(new Event('input', {bubbles: true}));
    });
  }

  /** The engine's reading of the field (names at their places in the whole text), or undefined while it is asked for. */
  private readingOf(text: string): ReadPart[] | undefined {
    const table = this.rowTable(), locals = this.locals(), words = this.ruleWords();
    const all: ReadPart[] = [];
    for (const piece of this.pieces(text)) {
      if (!/[\p{L}_]/u.test(piece.text)) continue;
      const reading = this.read.known(piece.text, table, locals, words);
      if (!reading) return undefined;
      all.push(...reading.map(p => ({...p, start: p.start + piece.at, end: p.end + piece.at})));
    }
    return all;
  }

  /** The reading's name at a caret place (the letter before or after it). */
  private readAt(at: number): ReadPart | undefined {
    return this.readingOf(this.input.value)?.find(p => p.start <= at && at <= p.end);
  }

  /**
   * The parts to draw: the engine's reading; while the reading of a new text is on its way, the last one for the
   * letters that didn't change (typing at the end keeps its colours), the rest plain.
   */
  private partsOf(text: string): FormulaPart[] {
    if (this.inkTakes() === 'none') return formulaParts(text, this.names.names);
    const reading = this.readingOf(text);
    if (reading) {
      this.readText = text;
      return this.readParts = partsOfReading(text, reading);
    }
    let same = 0;
    while (same < text.length && same < this.readText.length && text[same] === this.readText[same]) same++;
    const parts: FormulaPart[] = [];
    let at = 0;
    for (const part of this.readParts) {
      if (at >= same) break;
      const end = Math.min(at + part.text.length, same);
      // A name cut by the change is plain until it is read again
      parts.push(end === at + part.text.length ? part : {text: part.text.slice(0, end - at), kind: 'plain'});
      at = end;
    }
    if (at < text.length) parts.push({text: text.slice(at), kind: 'plain'});
    return parts;
  }

  /** The kinds of the coloured parts touching the caret place `at` (the letter before it and the one after). */
  private kindsAt(at: number): FormulaPartKind[] {
    const text = this.input.value;
    const parts = markMissing(this.partsOf(text), this.missingOf(text));
    const kinds: FormulaPartKind[] = [];
    let start = 0;
    for (const part of parts) {
      const end = start + part.text.length;
      if (part.kind !== 'plain' && start <= at && at <= end) kinds.push(part.kind);
      start = end;
    }
    return kinds;
  }

  // ---- v0.49: missing names

  private get takes(): Takes | null {
    const takes = this.inkTakes();
    return takes === 'none' ? null : takes;
  }

  /** The missing names known for this text (kept by the service per text), or none. */
  private missingOf(text: string): MissingName[] | null {
    if (this.inkTakes() === 'none') return null;
    const missing = this.missing && this.missingText === text ? this.missing
      : this.missingNames.known(text, this.takes, this.locals(), this.rowTable(), chanceAt(this.input));
    // v0.50: the word still being typed while the list can finish it is not missing yet (no dotted line, no strip).
    // The same list while nothing is held back (drawing compares it by identity)
    if (!missing || !missing.some(m => this.beingTyped(m))) return missing;
    const held = missing.filter(m => !this.beingTyped(m));
    if (this.heldFrom === missing && this.held && this.held.length === held.length) return this.held;
    this.heldFrom = missing;
    return this.held = held;
  }

  private heldFrom: MissingName[] | null = null;
  private held: MissingName[] | null = null;

  /** The name ends at the caret and the open list offers ways to finish it. */
  private beingTyped(missing: MissingName): boolean {
    const offered = this.offered;
    return !!offered?.items.length && offered.from <= missing.end && missing.end === this.input.selectionStart;
  }

  private missingText = '';

  /** Asks what is missing in the text (after a pause in typing), then underlines it and offers the strip. */
  private look() {
    if (this.inkTakes() === 'none') return;
    const text = this.input.value;
    this.missingNames.ask(this.input, text, this.takes, this.locals(), this.rowTable(), chanceAt(this.input)).then(found => {
      if (found === null || this.input.value !== text) return;
      this.zone.run(() => {
        this.missing = found;
        this.missingText = text;
        this.draw();
        this.showLink();
      });
    });
  }

  /**
   * The missing name the strip is about: the one at the caret, else the last one before it, else the first.
   * None while the caret is on a name of the game's (its "Go to" link shows there).
   */
  private missingAtCaret(): MissingName | null {
    const missing = this.missingOf(this.input.value) ?? [];
    if (!missing.length) return null;
    const at = this.input.selectionStart ?? this.input.value.length;
    return missing.find(m => m.start <= at && at <= m.end)
      ?? [...missing].reverse().find(m => m.end <= at) ?? missing[0];
  }

  /** The strip for the missing name near the caret (or none). */
  private offer() {
    const missing = this.missingAtCaret();
    // v0.50: the word at the caret is still being typed and the list offers ways to finish it: no strip yet
    if (!missing || this.beingTyped(missing)) {
      this.zone.run(() => this.missingNames.show(null, this.input));
      return;
    }
    const holder = this.input.closest('[data-focus]')?.getAttribute('data-focus') ?? null;
    const section = this.missingNames.host?.section() ?? '';
    // (its words, "Rule 2.1", are worked out only when someone leaves for the page: see onItsPage)
    this.zone.run(() => this.missingNames.show({
      input: this.input, missing,
      place: {
        section, pointer: holder?.startsWith('/') ? holder : null, key: holder && !holder.startsWith('/') ? holder : null,
        words: '', text: this.input.value, caret: missing.end,
      },
    }));
  }

  /** Shows "go to <name>" above the field when the caret is on a name of the game's own things. */
  private showLink() {
    if (document.activeElement !== this.input) return;
    const thing = this.thingAtCaret();
    if (!thing) {
      this.hideLink();
      this.offer();
      this.showAbout();
      return;
    }
    this.aboutWord = undefined;
    if (this.missingNames.strip()?.input === this.input) this.zone.run(() => this.missingNames.show(null, this.input));
    this.link ??= this.pill(() => this.linked);
    this.linked = thing;
    this.fill(this.link, this.linked, '', false);
    this.placeLink();
  }

  /** A "go to" pill under the page (it floats over everything), going to what `target` gives when pressed. */
  private pill(target: () => NamedThing | undefined): HTMLButtonElement {
    const pill = document.createElement('button');
    pill.type = 'button';
    pill.className = 'go-to-name';
    // Pressing it must not take the caret from the field first (the field would close the link)
    pill.addEventListener('mousedown', e => e.preventDefault());
    pill.addEventListener('click', () => {
      const thing = target();
      if (thing) this.go(thing);
      else if (this.aboutWord) {
        const about = this.aboutWord;
        this.openWord(about);
      }
    });
    document.body.appendChild(pill);
    return pill;
  }

  /**
   * Writes "Go to <name> · what it is" on a pill (v0.49: in words and its owner's colour, never colour alone).
   * `tagged`: one of two pills for one name, so a short word of whose it is goes beside the name ("Side (card)",
   * "Side (Seats)"), kept when a narrow field hides the longer words.
   */
  private fill(pill: HTMLButtonElement, thing: NamedThing, before = '', tagged = false) {
    const what = this.whatIs(thing);
    const tag = !tagged ? '' : thing.kind === 'column' ? thing.of ?? 'column'
      : what?.owner === 'player' && /side/i.test(what.hint) ? 'side' : what?.owner ?? thing.kind;
    pill.textContent = `Go to ${thing.name}${tag ? ` (${tag})` : ''}`;
    if (what) {
      const hint = document.createElement('span');
      hint.className = 'go-to-what';
      if (what.owner) {
        const dot = document.createElement('span');
        dot.className = 'owner-dot owner-' + what.owner;
        hint.appendChild(dot);
      }
      const words = document.createElement('span');
      words.className = 'go-to-words';
      words.textContent = what.hint;
      hint.appendChild(words);
      pill.appendChild(hint);
    }
    pill.title = `${before}${what ? `${thing.name}: ${what.hint}. ` : ''}Where it is defined (Ctrl+click or a middle click on a name goes there too). Back comes here again.`;
    pill.setAttribute('aria-label', `Go to ${thing.name}${what ? `, ${what.hint}` : ''}`);
    pill.classList.remove('short');
    pill.hidden = false;
  }

  /** v0.49: whose the thing is (its colour) and that in plain words, as the formula's colours say it. */
  private whatIs(thing: NamedThing): { owner?: NameOwner, hint: string } | null {
    // v0.50: the engine's reading of the name at the caret says what it is (one reading, finding 20)
    const at = this.input.selectionStart;
    const part = at == null ? undefined : this.readAt(at);
    if (part?.thing === thing.kind && ['game', 'player', 'card', 'column'].includes(part.kind)) return {owner: part.kind as NameOwner, hint: part.hint};
    if (part?.thing === thing.kind) return {hint: part.hint};
    switch (thing.kind) {
      case 'function': return {hint: "the game's function"};
      case 'column': return {owner: 'column', hint: ownerHint('column', thing.of)};
      case 'choice': return {hint: thing.of ? `a choice of ${thing.of}` : 'a choice'};
      case 'player': return {hint: 'a player'};
      case 'team': return {hint: 'a team'};
      case 'timer': return {hint: "the game's timer"};
    }
    const info = this.names.names.owners.get(thing.name.trim().toLowerCase());
    return info ? {owner: info.owner, hint: info.hint} : null;
  }

  private placeLink() {
    if (!this.link || this.link.hidden) return;
    const box = this.input.getBoundingClientRect();
    const pills = [this.link];
    const gap = 6;
    const together = () => pills.reduce((sum, p) => sum + p.offsetWidth, 0) + gap * (pills.length - 1);
    // On a narrow field (a phone upright) the words of what it is go (its colour dot stays), so the pills sit at
    // the field's right end and the field's label stays readable
    if (together() > box.width * .6) pills.forEach(p => p.classList.add('short'));
    const height = this.link.offsetHeight;
    // Above the field: below it is where the field's own example (its tooltip) and the phone's keyboard go
    const above = box.top - height - 4;
    const top = `${Math.round(above >= 4 ? above : box.bottom + 4)}px`;
    let left = Math.max(4, Math.min(box.right - together(), window.innerWidth - together() - 4));
    for (const pill of pills) {
      pill.style.top = top;
      pill.style.left = `${Math.round(left)}px`;
      left += pill.offsetWidth + gap;
    }
  }

  private hideLink() {
    if (this.link) this.link.hidden = true;
    this.linked = undefined;
    this.aboutWord = undefined;
  }

  /**
   * v0.51: the caret on a word of the formula language (top, moved, max), on no name of the game's and with no
   * list open and no missing name to make: "About top" above the field opens its row on the Formula words page.
   */
  private showAbout() {
    if (this.offered || this.missingNames.strip()?.input === this.input) return;
    const text = this.input.value, caret = this.input.selectionStart ?? -1;
    if (caret < 0) return;
    let start = caret, end = caret;
    while (start > 0 && /[\p{L}\p{N}_]/u.test(text[start - 1])) start--;
    while (end < text.length && /[\p{L}\p{N}_]/u.test(text[end])) end++;
    if (start === end) return;
    const word = this.aboutAt(text.slice(start, end), start);
    if (!word) return;
    this.link ??= this.pill(() => this.linked);
    this.aboutWord = word;
    this.link.textContent = `About ${word.word}`;
    const hint = document.createElement('span');
    hint.className = 'go-to-what';
    const words = document.createElement('span');
    words.className = 'go-to-words';
    words.textContent = word.note;
    hint.appendChild(words);
    this.link.appendChild(hint);
    this.link.title = `${word.word}: ${word.what} Opens it on the Formula words page.`;
    this.link.setAttribute('aria-label', `About ${word.word}, on the Formula words page`);
    this.link.classList.remove('short');
    this.link.hidden = false;
    this.placeLink();
  }

  private go(thing: NamedThing) {
    // Back comes to this field's rule (the place that holds it, when it is a place in the game file)
    const holder = this.input.closest('[data-focus]')?.getAttribute('data-focus') ?? '';
    this.hideLink();
    this.zone.run(() => this.uses.goToDefinition(thing, holder.startsWith('/') ? holder : undefined));
  }

  /** While the field has the caret its text can slide with every key and drag: keep the copy on it. */
  private follow() {
    cancelAnimationFrame(this.frame);
    const step = () => {
      this.scroll();
      this.placeLink();
      this.frame = requestAnimationFrame(step);
    };
    this.zone.runOutsideAngular(() => this.frame = requestAnimationFrame(step));
  }
}
