import {AfterViewInit, Directive, DoCheck, ElementRef, NgZone, OnDestroy, inject} from '@angular/core';
import {FormulaNamesService} from "../services/formula-names.service";
import {formulaParts} from "../functions/formula-parts";
import {NameUsesService} from "../services/name-uses.service";
import {NamedThing} from "../services/game-variants.service";

/**
 * Colours the game's own names inside a formula field (an input can't colour part of its text): a see-through
 * copy of the text lies exactly over the field with the names in their colours, and the field's own text is
 * hidden while it has any. Colour only, never bold: a wider letter would no longer sit where the caret is.
 * A value without such a name is left alone.
 */
@Directive({selector: 'input[appFormulaInk]'})
export class FormulaInkDirective implements AfterViewInit, DoCheck, OnDestroy {
  private input: HTMLInputElement = inject(ElementRef).nativeElement;
  private names = inject(FormulaNamesService);
  private zone = inject(NgZone);
  private uses = inject(NameUsesService);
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
    setTimeout(() => this.showLink(), 0);
  };
  private readonly onBlur = () => {
    cancelAnimationFrame(this.frame);
    this.frame = 0;
    this.hideLink();
    // The browser scrolls a field back to its start once it is left
    setTimeout(() => this.scroll(), 0);
  };
  private readonly onInput = () => {
    this.draw();
    this.showLink();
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
    const thing = at == null ? undefined : this.uses.thingAt(this.input.value, at);
    if (thing?.at) {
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
        if (x >= name.left && x < name.right) return !!this.uses.thingAt(this.input.value, offset + 1)?.at;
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
      this.input.addEventListener('scroll', () => this.scroll());
      this.resize = new ResizeObserver(() => this.place());
      this.resize.observe(this.input);
    });
    this.draw();
  }

  /** Values also arrive from the form (import, undo, a picker): look at what the field holds after each check. */
  ngDoCheck() {
    if (this.mirror) this.draw();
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
    cancelAnimationFrame(this.hover);
    this.mirror?.remove();
    this.link?.remove();
  }

  private draw() {
    const text = this.input.value, names = this.names.names;
    if (text === this.shown && names === this.shownNames) return;
    this.shown = text;
    this.shownNames = names;
    const parts = formulaParts(text, names);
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
    const thing = this.uses.thingAt(this.input.value, at);
    return thing?.at ? thing : undefined;
  }

  /** Shows "go to <name>" under the field when the caret is on a name of the game's own things. */
  private showLink() {
    if (document.activeElement !== this.input) return;
    const thing = this.thingAtCaret();
    if (!thing) {
      this.hideLink();
      return;
    }
    if (!this.link) {
      this.link = document.createElement('button');
      this.link.type = 'button';
      this.link.className = 'go-to-name';
      // Pressing it must not take the caret from the field first (the field would close the link)
      this.link.addEventListener('mousedown', e => e.preventDefault());
      this.link.addEventListener('click', () => this.linked && this.go(this.linked));
      document.body.appendChild(this.link);
    }
    this.linked = thing;
    this.link.textContent = `Go to ${thing.name}`;
    this.link.title = 'Where it is defined (Ctrl+click or a middle click on a name goes there too). Back comes here again.';
    this.link.hidden = false;
    this.placeLink();
  }

  private placeLink() {
    if (!this.link || this.link.hidden) return;
    const box = this.input.getBoundingClientRect();
    const width = this.link.offsetWidth, height = this.link.offsetHeight;
    // Above the field: below it is where the field's own example (its tooltip) and the phone's keyboard go
    const above = box.top - height - 4;
    this.link.style.top = `${Math.round(above >= 4 ? above : box.bottom + 4)}px`;
    this.link.style.left = `${Math.round(Math.max(4, Math.min(box.right - width, window.innerWidth - width - 4)))}px`;
  }

  private hideLink() {
    if (this.link) this.link.hidden = true;
    this.linked = undefined;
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
