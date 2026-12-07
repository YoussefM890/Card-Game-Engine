import {AfterViewInit, Directive, DoCheck, ElementRef, NgZone, OnDestroy, inject} from '@angular/core';
import {FormulaNamesService} from "../services/formula-names.service";
import {formulaParts} from "../functions/formula-parts";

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

  private mirror: HTMLDivElement | null = null;
  private line: HTMLSpanElement | null = null;
  private shown: string | null = null;
  private shownNames: unknown = null;
  private scrolled = -1;
  private frame = 0;
  private resize: ResizeObserver | null = null;
  private readonly onFocus = () => this.follow();
  private readonly onBlur = () => {
    cancelAnimationFrame(this.frame);
    this.frame = 0;
    // The browser scrolls a field back to its start once it is left
    setTimeout(() => this.scroll(), 0);
  };
  private readonly onInput = () => this.draw();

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
    this.mirror?.remove();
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

  /** While the field has the caret its text can slide with every key and drag: keep the copy on it. */
  private follow() {
    cancelAnimationFrame(this.frame);
    const step = () => {
      this.scroll();
      this.frame = requestAnimationFrame(step);
    };
    this.zone.runOutsideAngular(() => this.frame = requestAnimationFrame(step));
  }
}
