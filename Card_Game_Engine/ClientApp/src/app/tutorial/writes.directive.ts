import {afterRenderEffect, DestroyRef, Directive, ElementRef, inject, input, NgZone, signal, untracked} from '@angular/core';
import {ThemeService} from '../shared/services/theme.service';
import {TutorialService} from './tutorial.service';
import {isCall, newFrom, nextLetter, writingTime} from './writing';

/** What isn't written yet (tutorial.component.scss). */
const UNWRITTEN = 'sam-unwritten';

/**
 * v0.63: Sam writes the line that this element shows, while his voice is heard. What he said before is there at once, and so is what
 * he calls out; with less motion, in a tab nobody sees and in a browser that can't do it, everything is.
 */
@Directive({selector: '[samWrites]', exportAs: 'samWrites'})
export class WritesDirective {
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly theme = inject(ThemeService);
  private readonly tutorial = inject(TutorialService);
  private readonly zone = inject(NgZone);

  /** The line (the element shows it by itself). */
  readonly samWrites = input.required<string>();
  readonly atOnce = input(false);
  readonly writing = signal(false);

  private last = '';
  private frame = 0;
  private began = 0;
  private unwritten: Highlight | null = null;

  constructor() {
    afterRenderEffect(() => {
      const line = this.samWrites();
      untracked(() => this.begin(line));
    });
    const seen = () => { if (document.hidden) this.finish(); };
    document.addEventListener('visibilitychange', seen);
    inject(DestroyRef).onDestroy(() => {
      this.finish();
      document.removeEventListener('visibilitychange', seen);
    });
  }

  private begin(line: string) {
    this.finish();
    const from = newFrom(line, this.last), known = this.tutorial.heard.has(line) || from === line.length;
    this.last = line;
    if (line.trim()) this.tutorial.heard.add(line);
    if (known || !line.trim() || this.atOnce() || isCall(line) || this.theme.still || document.hidden || !('highlights' in CSS)) return;
    const nodes: Text[] = [], walker = document.createTreeWalker(this.host, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) nodes.push(walker.currentNode as Text);
    const range = new Range(), takes = writingTime(line);
    this.began = performance.now();
    const write = () => {
      const next = nextLetter(nodes.map(node => node.data), from / line.length + (performance.now() - this.began) / takes);
      if (!next) return this.finish();
      range.setStart(nodes[next.text], next.at);
      this.frame = requestAnimationFrame(write);
    };
    range.selectNodeContents(this.host);
    CSS.highlights.set(UNWRITTEN, this.unwritten = new Highlight(range));
    this.writing.set(true);
    this.zone.runOutsideAngular(write);
  }

  /** A click on him: the whole line, now. (Not the click that brought this line.) */
  press(event: Event) {
    if (event.timeStamp > this.began) this.finish();
  }

  private finish() {
    cancelAnimationFrame(this.frame);
    if (this.unwritten && CSS.highlights.get(UNWRITTEN) === this.unwritten) CSS.highlights.delete(UNWRITTEN);
    this.unwritten = null;
    this.writing.set(false);
  }
}
