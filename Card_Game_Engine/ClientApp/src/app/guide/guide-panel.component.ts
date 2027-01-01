import {Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, signal, untracked, viewChild} from '@angular/core';
import {MatDialog} from '@angular/material/dialog';
import {DomSanitizer} from '@angular/platform-browser';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {NavigationEnd, Router} from '@angular/router';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {GuideService, GuideView} from './guide.service';
import {GuidePart, isIn, named, pathOf, wordsOf} from './guide-index';
import {Hit, searchGuide} from './guide-find';

/** From this width on the guide stands beside the page, which makes room for it. Narrower, it lies over the page; on a phone it is the screen. */
const BESIDE = '(min-width: 1200px) and (min-height: 501px)', PHONE = '(max-width: 700px), (max-height: 500px)';
/** The light on a part that was asked for goes out after this (ms); a line beside it stays. */
const LIGHT = 3000;

/** v0.63: the guide beside the page: its text, a list of contents and a search. It opens at the part that was asked for and lights it up. */
@Component({
  selector: 'app-guide-panel',
  imports: [MatIcon, MatTooltip],
  templateUrl: './guide-panel.component.html',
  styleUrl: './guide-panel.component.scss',
})
export class GuidePanelComponent {
  protected readonly guide = inject(GuideService);
  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');
  private readonly text = viewChild<ElementRef<HTMLElement>>('text');
  private readonly search = viewChild<ElementRef<HTMLInputElement>>('search');

  protected readonly html = computed(() => {
    const guide = this.guide.guide();
    // (our own file, and its marks (data-part) would not come through the page's cleaning)
    return guide && this.sanitizer.bypassSecurityTrustHtml(guide.html);
  });
  /** The headings, for the list of contents: chapters, their parts, and the parts of those. */
  protected readonly contents = computed(() => (this.guide.guide()?.parts ?? []).filter(part => part.level > 1));
  protected readonly showsContents = signal(false);
  protected readonly wide = signal(false);
  protected readonly asked = signal('');
  protected readonly hits = computed(() => {
    const guide = this.guide.guide(), asked = this.asked();
    return guide && asked.trim().length > 1 ? searchGuide(guide, asked).map(hit => this.shown(hit, asked)) : [];
  });
  protected readonly searching = computed(() => this.asked().trim().length > 1);
  /** The heading one is reading under now, and those above it. */
  protected readonly reading = signal<GuidePart | null>(null);
  protected readonly path = computed(() => {
    const part = this.reading();
    return part ? [...pathOf(part), part].filter(one => one.level > 1) : [];
  });

  private readonly sanitizer = inject(DomSanitizer);
  private readonly injector = inject(Injector);
  private readonly dialogs = inject(MatDialog);
  private readonly beside = matchMedia(BESIDE);
  private lit: HTMLElement | null = null;
  private dark: ReturnType<typeof setTimeout> | null = null;
  /** On a phone the guide takes a step of the history, so Back closes it instead of leaving the page. */
  private step: number | null = null;
  private headings: { part: GuidePart, element: HTMLElement }[] = [];

  constructor() {
    const gone = new AbortController();
    inject(DestroyRef).onDestroy(() => {
      gone.abort();
      this.makeRoom(false);
    });
    inject(Router).events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationEnd) setTimeout(() => this.place());
    });
    this.beside.addEventListener('change', () => this.makeRoom(this.guide.opened()), {signal: gone.signal});
    window.addEventListener('popstate', () => {
      if (this.step === null || history.state?.guide === this.step) return;
      this.step = null;
      this.guide.close();
    }, {signal: gone.signal});

    afterNextRender(() => {
      effect(() => {
        const open = this.guide.opened();
        this.wide();
        untracked(() => this.toggle(open));
      }, {injector: this.injector});
      effect(() => {
        const view = this.guide.view();
        if (!this.guide.guide()) return;
        untracked(() => this.follow(view));
      }, {injector: this.injector});
    });
  }

  private toggle(open: boolean) {
    const panel = this.panel().nativeElement, shown = panel.matches(':popover-open');
    const from = this.guide.clicked(), top = from?.isConnected ? from.getBoundingClientRect().top : null;
    if (open && !shown) {
      panel.showPopover();
      // (a dialog under it closes with every step back, so none is made there)
      if (matchMedia(PHONE).matches && !this.dialogs.openDialogs.length) {
        this.step = Date.now();
        history.pushState({...history.state, guide: this.step}, '');
      }
      if (!this.guide.view().part && !this.guide.looking()) this.showsContents.set(true);
    } else if (!open && shown) {
      const had = panel.contains(document.activeElement);
      panel.hidePopover();
      if (had) (document.activeElement as HTMLElement | null)?.blur();
      const step = this.step;
      this.step = null;
      if (step !== null && history.state?.guide === step) history.back();
    }
    this.makeRoom(open);
    if (from && top !== null && open) this.keep(from, top);
  }

  /** The page ends where the guide begins. */
  private makeRoom(open: boolean) {
    const beside = open && this.beside.matches && !this.wide();
    document.documentElement.classList.toggle('guide-beside', beside);
    this.place();
  }

  /** The guide begins under the page's top bar, however high that is now; at the table the bar can be away. */
  private place() {
    const bar = this.guide.opened() ? document.querySelector('app-nav .nav-bar') : null;
    if (bar !== this.bar) {
      this.barSize.disconnect();
      this.bar = bar;
      if (bar) this.barSize.observe(bar);
    }
    const shown = bar && !bar.closest('.bar-hidden') ? bar.getBoundingClientRect().bottom : 0;
    this.panel().nativeElement.style.setProperty('--guide-top', `${Math.max(0, Math.round(shown))}px`);
  }

  private bar: Element | null = null;
  private readonly barSize = new ResizeObserver(() => this.place());

  /** What was clicked stays where it was on the screen, though the page around it got narrower. */
  private keep(element: Element, top: number) {
    requestAnimationFrame(() => {
      if (!element.isConnected) return;
      const moved = element.getBoundingClientRect().top - top;
      if (Math.abs(moved) > 1) for (let one = element.parentElement; one; one = one.parentElement)
        if (one.scrollHeight > one.clientHeight + 1 && /auto|scroll/.test(getComputedStyle(one).overflowY)) {
          one.scrollTop += moved;
          break;
        }
      element.scrollIntoView({block: 'nearest', inline: 'nearest'}); // (a table that is now wider than its place)
    });
  }

  private follow(view: GuideView) {
    if (!view.part) return;
    this.showsContents.set(false);
    this.asked.set('');
    // It comes out on top of a dialog or a menu that was opened after it
    const panel = this.panel().nativeElement;
    if (panel.matches(':popover-open') && document.querySelector('.cdk-overlay-pane')) {
      panel.hidePopover();
      panel.showPopover();
    }
    // (the text may only just have been put in)
    requestAnimationFrame(() => this.light(view.part!));
  }

  private light(part: GuidePart) {
    const text = this.text()?.nativeElement, element = text?.querySelector<HTMLElement>(`[data-part="${part.at}"]`);
    if (!text || !element) return;
    const high = element.getBoundingClientRect().height, room = text.clientHeight;
    const above = part.level ? 12 : Math.max(12, Math.min(room * 0.25, (room - high) / 2));
    text.scrollTop += element.getBoundingClientRect().top - text.getBoundingClientRect().top - above;
    this.lit?.classList.remove('lit', 'here');
    if (this.dark) clearTimeout(this.dark);
    void element.offsetWidth; // so the light starts again on the same part
    element.classList.add('lit', 'here');
    this.lit = element;
    this.dark = setTimeout(() => element.classList.remove('lit'), LIGHT);
    this.read();
  }

  /** Which heading the text at the top stands under (while scrolling). */
  protected read() {
    const text = this.text()?.nativeElement, guide = this.guide.guide();
    if (!text || !guide) return;
    if (!this.headings.length || !this.headings[0].element.isConnected)
      this.headings = guide.parts.filter(part => part.level).map(part => ({part, element: text.querySelector<HTMLElement>(`[data-part="${part.at}"]`)!})).filter(one => one.element);
    const line = text.getBoundingClientRect().top + 40;
    let now = this.headings[0]?.part ?? null;
    for (const {part, element} of this.headings) {
      if (element.getBoundingClientRect().top > line) break;
      now = part;
    }
    this.reading.set(now);
  }

  protected isReading = (part: GuidePart) => !!this.reading() && isIn(this.reading()!, part);

  protected go(part: GuidePart) {
    this.guide.showPart(part);
  }

  protected toggleContents() {
    this.asked.set('');
    this.showsContents.update(on => !on);
    if (this.showsContents()) setTimeout(() => this.panel().nativeElement.querySelector('.contents .now:last-of-type')?.scrollIntoView({block: 'center'}));
  }

  protected firstHit() {
    const first = this.hits()[0];
    if (first) this.go(first.part);
  }

  /** Esc: first out of the search or the contents, then out of the guide. */
  protected onEscape(event: Event) {
    event.stopPropagation();
    event.preventDefault();
    if (this.asked()) this.asked.set('');
    else if (this.showsContents() && this.guide.view().part) this.showsContents.set(false);
    else this.guide.close();
  }

  protected retry() {
    this.guide.load().catch(() => {});
  }

  /** A line of the results: its name, where it stands, and the piece of the text around the word, which is marked. */
  private shown({part}: Hit, asked: string) {
    const name = named(part), words = wordsOf(asked);
    const pieces = part.text.split(/([\p{L}\p{N}]+)/u);
    const fits = pieces.map(piece => {
      const word = wordsOf(piece)[0];
      return !!word && words.some(w => word === w || w.length > 2 && word.startsWith(w));
    });
    // From a little before the first word that fits
    let start = 0;
    const first = fits.indexOf(true);
    for (let i = first - 1, room = 50; i >= 0 && room > 0; i--) {
      room -= pieces[i].length;
      start = i;
    }
    let left = 170;
    const text: { text: string, on: boolean }[] = start > 0 ? [{text: '… ', on: false}] : [];
    for (let i = Math.max(start, 0); i < pieces.length && left > 0; i++) {
      left -= pieces[i].length;
      if (pieces[i]) text.push({text: pieces[i], on: fits[i]});
    }
    if (left <= 0) text.push({text: ' …', on: false});
    return {part, name: name.name, above: pathOf(name).map(one => one.name).slice(-2).join(' › '), text: part.level ? [] : text};
  }
}
