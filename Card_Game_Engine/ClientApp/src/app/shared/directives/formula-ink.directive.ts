import {AfterViewInit, Directive, DoCheck, ElementRef, NgZone, OnDestroy, inject, input} from '@angular/core';
import {FormulaNamesService} from "../services/formula-names.service";
import {FormulaPartKind, NameOwner, formulaParts, markMissing, ownerHint} from "../functions/formula-parts";
import {NameUsesService} from "../services/name-uses.service";
import {NamedThing} from "../services/game-variants.service";
import {MissingName, MissingNameService, Takes} from "../services/missing-name.service";

/**
 * Colours the game's own names inside a formula field (an input can't colour part of its text): a see-through
 * copy of the text lies exactly over the field with the names in their colours, and the field's own text is
 * hidden while it has any. Colour only, never bold: a wider letter would no longer sit where the caret is.
 * A value without such a name is left alone.
 *
 * v0.49: a name that names nothing of the game gets a dotted underline (the engine says which, after a pause in
 * typing), and the strip above the field offers what to do about it (`<app-missing-name>` draws it).
 */
/** v0.49: the kinds of name that lead somewhere (coloured ones): whose names, the game's functions, values. */
const FOLLOWED = new Set<FormulaPartKind>(['game', 'player', 'card', 'column', 'function', 'value']);

@Directive({selector: 'input[appFormulaInk]'})
export class FormulaInkDirective implements AfterViewInit, DoCheck, OnDestroy {
  private input: HTMLInputElement = inject(ElementRef).nativeElement;
  private names = inject(FormulaNamesService);
  private zone = inject(NgZone);
  private uses = inject(NameUsesService);
  private missingNames = inject(MissingNameService);

  /**
   * v0.49: what the box takes (a number, a condition, a player...), the first clue to a missing name's type. 'none':
   * a box that is no formula (a name, a description): its names are coloured but never offered.
   */
  readonly inkTakes = input<Takes | 'none' | null>(null);
  /** v0.49: names the formula may read besides the game's (a function's inputs): never missing. */
  readonly inkLocals = input<string[] | null>(null);
  /** v0.49: the field is a cell (or a column's formula) of this table (its other columns are known there). */
  readonly inkTable = input<string | null>(null);
  /** The missing names of the text shown (null: not known yet). */
  private missing: MissingName[] | null = null;
  private shownMissing: MissingName[] | null = null;
  private shownVersion = -1;
  /** v0.48: "go to" the thing named where the caret is (under the field while it has the caret; phones too). */
  private link: HTMLButtonElement | null = null;
  private linked: NamedThing | undefined;
  /** v0.49: the second pill, for [Side] alone where a variable and a column share the name (the column). */
  private other: HTMLButtonElement | null = null;
  private otherLinked: NamedThing | undefined;

  private mirror: HTMLDivElement | null = null;
  private line: HTMLSpanElement | null = null;
  private shown: string | null = null;
  private shownNames: unknown = null;
  private scrolled = -1;
  private frame = 0;
  private resize: ResizeObserver | null = null;
  private readonly onFocus = () => {
    this.follow();
    setTimeout(() => this.showLink(), 0);
    this.look();
  };
  private readonly onBlur = (event: FocusEvent) => {
    cancelAnimationFrame(this.frame);
    this.frame = 0;
    this.hideLink();
    this.zone.run(() => this.missingNames.left(this.input, event.relatedTarget as Element | null));
    // The browser scrolls a field back to its start once it is left
    setTimeout(() => this.scroll(), 0);
  };
  private readonly onInput = () => {
    this.draw();
    this.showLink();
    this.look();
  };
  /** v0.49: Esc hides the strip's name in this field; Alt+Enter moves the focus into the strip. */
  private readonly onKey = (event: KeyboardEvent) => {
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
    if (event instanceof MouseEvent && (event.ctrlKey || event.metaKey)) {
      const thing = this.thingAtCaret();
      if (thing) {
        event.preventDefault();
        this.go(thing);
        return;
      }
    }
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
        if (x >= name.left && x < name.right) return !!this.followable(offset + 1);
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
    this.mirror = document.createElement('div');
    this.mirror.className = 'formula-ink';
    this.mirror.setAttribute('aria-hidden', 'true');
    this.line = document.createElement('span');
    this.mirror.appendChild(this.line);
    this.input.insertAdjacentElement('afterend', this.mirror);
    this.zone.runOutsideAngular(() => {
      this.input.addEventListener('focus', this.onFocus);
      this.input.addEventListener('blur', this.onBlur);
      this.input.addEventListener('input', this.onInput);
      this.input.addEventListener('click', this.onCaret);
      this.input.addEventListener('keyup', this.onCaret);
      this.input.addEventListener('mousedown', this.onMiddleDown);
      this.input.addEventListener('auxclick', this.onMiddleClick);
      this.input.addEventListener('mousemove', this.onHover);
      this.input.addEventListener('mouseleave', this.onLeave);
      this.input.addEventListener('keydown', this.onKey);
      this.input.addEventListener('scroll', () => this.scroll());
      this.resize = new ResizeObserver(() => this.place());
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
    this.input.removeEventListener('mouseleave', this.onLeave);
    this.input.removeEventListener('keydown', this.onKey);
    cancelAnimationFrame(this.hover);
    this.missingNames.left(this.input, null);
    this.mirror?.remove();
    this.link?.remove();
    this.other?.remove();
  }

  private draw() {
    const text = this.input.value, names = this.names.names;
    const missing = this.missingOf(text);
    if (text === this.shown && names === this.shownNames && missing === this.shownMissing) return;
    this.shown = text;
    this.shownNames = names;
    this.shownMissing = missing;
    const parts = markMissing(formulaParts(text, names), missing);
    const inked = parts.some(p => p.kind !== 'plain');
    this.input.classList.toggle('formula-inked', inked);
    this.mirror!.hidden = !inked;
    this.line!.replaceChildren(...(inked ? parts : []).map(part => {
      if (part.kind === 'plain') return document.createTextNode(part.text);
      const name = document.createElement('span');
      name.className = 'fx-' + part.kind;
      name.textContent = part.text;
      return name;
    }));
    if (inked) {
      this.place();
      this.scroll();
    }
  }

  /** The copy sits exactly on the field and writes with its font, so each letter covers its own. */
  private place() {
    if (!this.mirror || this.mirror.hidden) return;
    const style = getComputedStyle(this.input);
    const copy = this.mirror.style;
    copy.left = this.input.offsetLeft + 'px';
    copy.top = this.input.offsetTop + 'px';
    copy.width = this.input.offsetWidth + 'px';
    copy.height = this.input.offsetHeight + 'px';
    copy.font = style.font;
    copy.letterSpacing = style.letterSpacing;
    copy.paddingLeft = `calc(${style.paddingLeft} + ${style.borderLeftWidth})`;
    copy.paddingRight = `calc(${style.paddingRight} + ${style.borderRightWidth})`;
    copy.textIndent = style.textIndent;
    copy.textAlign = style.textAlign;
  }

  private scroll() {
    if (!this.line || this.input.scrollLeft === this.scrolled) return;
    this.scrolled = this.input.scrollLeft;
    this.line.style.transform = `translateX(${-this.scrolled}px)`;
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
    const thing = this.uses.thingAt(this.input.value, at);
    return thing?.at ? thing : undefined;
  }

  /** The kinds of the coloured parts touching the caret place `at` (the letter before it and the one after). */
  private kindsAt(at: number): FormulaPartKind[] {
    const text = this.input.value;
    const parts = markMissing(formulaParts(text, this.names.names), this.missingOf(text));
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
    if (this.missing && this.missingText === text) return this.missing;
    return this.missingNames.known(text, this.takes, this.inkLocals(), this.inkTable());
  }

  private missingText = '';

  /** Asks what is missing in the text (after a pause in typing), then underlines it and offers the strip. */
  private look() {
    if (this.inkTakes() === 'none') return;
    const text = this.input.value;
    this.missingNames.ask(this.input, text, this.takes, this.inkLocals(), this.inkTable()).then(found => {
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
    if (!missing) {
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

  /**
   * Shows "go to <name>" above the field when the caret is on a name of the game's own things. v0.49: on [Side]
   * alone where a variable and a column share the name, two pills (the variable, the column): it says neither.
   */
  private showLink() {
    if (document.activeElement !== this.input) return;
    const thing = this.thingAtCaret();
    const at = this.input.selectionStart;
    const shared = !thing && at != null && this.input.selectionEnd === at && this.kindsAt(at).includes('unclear')
      ? this.uses.sharedAt(this.input.value, at) : undefined;
    if (!thing && !shared) {
      this.hideLink();
      this.offer();
      return;
    }
    if (this.missingNames.strip()?.input === this.input) this.zone.run(() => this.missingNames.show(null, this.input));
    this.link ??= this.pill(() => this.linked);
    this.linked = thing ?? shared![0];
    const unclear = shared ? `[${shared[0].name.trim()}] alone could be either: write which in the formula. ` : '';
    this.fill(this.link, this.linked, unclear, !!shared);
    if (shared) {
      this.other ??= this.pill(() => this.otherLinked);
      this.otherLinked = shared[1];
      this.fill(this.other, shared[1], unclear, true);
    } else if (this.other) {
      this.other.hidden = true;
      this.otherLinked = undefined;
    }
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
    switch (thing.kind) {
      case 'function': return {hint: "the game's function"};
      case 'column': return {owner: 'column', hint: ownerHint('column', thing.of)};
      case 'choice': return {hint: thing.of ? `a choice of ${thing.of}` : 'a choice'};
      case 'player': return {hint: 'a player'};
      case 'team': return {hint: 'a team'};
    }
    const info = this.names.names.owners.get(thing.name.trim().toLowerCase());
    return info ? {owner: info.owner, hint: info.hint} : null;
  }

  private placeLink() {
    if (!this.link || this.link.hidden) return;
    const box = this.input.getBoundingClientRect();
    const pills = [this.link, ...(this.other && !this.other.hidden ? [this.other] : [])];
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
    if (this.other) this.other.hidden = true;
    this.linked = this.otherLinked = undefined;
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
