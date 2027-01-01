import {Component, DestroyRef, ElementRef, NgZone, inject, signal, viewChild} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {GuideService} from './guide.service';
import {Found, nameOfPart} from './guide-find';
import {pathOf} from './guide-index';
import {lookAt, openPage} from './guide-look';

/** Fields one types in: there the browser's own menu stays, because people paste from it. */
const NOT_TYPED = /^(checkbox|radio|range|button|submit|reset|color|file|image)$/;

function isTyped(element: Element): boolean {
  const field = element.closest('input, textarea, [contenteditable]');
  if (field instanceof HTMLInputElement) return !NOT_TYPED.test(field.type) && !field.readOnly;
  return !!field && field.getAttribute('contenteditable') !== 'false' && !(field as HTMLTextAreaElement).readOnly;
}

/** The click was on text that is marked: the browser's menu copies it. */
function isMarked(target: Node): boolean {
  const marked = getSelection();
  return !!marked && !marked.isCollapsed && !!marked.toString().trim() && marked.containsNode(target, true);
}

/** A window of the browser's own kind is open (Sam in the middle): nothing outside of it can be used, the guide neither. */
const isUnderWindow = () => !!document.querySelector('dialog:modal');

/**
 * v0.63: "Show in guide" on a right click, in the builder and at the table, and F1 everywhere. The page says what was clicked
 * (guide-look.ts), so nothing has to be done for it on the pages themselves. A finger gets the ? beside the titles instead: held
 * on a card it shows the card big (CardZoomService), and a menu there would be in the way.
 */
@Component({
  selector: 'app-guide-menu',
  imports: [MatIcon],
  template: `
    <div #menu class="guide-menu" popover="manual">
      <button #item (click)="choose()" type="button">
        <mat-icon aria-hidden="true">menu_book</mat-icon>
        <span class="words">
          <span>Show in guide@if (found(); as found) {: <b>{{ name(found) }}</b>}</span>
          @if (found(); as found) {
            @if (above(found); as above) { <small>{{ above }}</small> }
          }
        </span>
        <kbd>F1</kbd>
      </button>
    </div>
  `,
  styles: `
    .guide-menu {
      position: fixed; inset: auto; margin: 0; padding: 6px; max-width: min(420px, calc(100vw - 16px)); border: 1px solid var(--border-strong);
      border-radius: var(--radius-md); background: var(--surface-1); color: var(--text); box-shadow: var(--shadow-xl); font: 500 14px/1.35 var(--font-body);
    }
    button {
      display: flex; align-items: center; gap: 10px; width: 100%; padding: 8px 10px; border: 0; border-radius: var(--radius-sm);
      background: none; color: inherit; font: inherit; text-align: left; cursor: pointer;
      &:hover, &:focus { background: var(--surface-3); outline: none; }
      &:focus-visible { box-shadow: inset 0 0 0 2px var(--focus-ring); }
    }
    mat-icon { flex: none; width: 20px; height: 20px; font-size: 20px; color: var(--accent); }
    .words { display: flex; flex-direction: column; min-width: 0; }
    small { color: var(--text-muted); font-size: 12px; }
    kbd { margin-left: auto; padding: 1px 6px; border: 1px solid var(--border-strong); border-radius: 5px; color: var(--text-muted); font: 600 11px var(--font-body); }
  `,
})
export class GuideMenuComponent {
  private readonly guide = inject(GuideService);
  private readonly zone = inject(NgZone);
  private readonly menu = viewChild.required<ElementRef<HTMLElement>>('menu');
  private readonly item = viewChild.required<ElementRef<HTMLElement>>('item');
  protected readonly found = signal<Found | null>(null);
  /** What was clicked, and what had the focus before the menu took it. */
  private clicked: Element | null = null;
  private focused: HTMLElement | null = null;
  /** Where the mouse is, and whether it or the keyboard was used last: F1 asks about that one. */
  private mouse = {x: -1, y: -1, last: false, touch: false};

  constructor() {
    const gone = new AbortController();
    inject(DestroyRef).onDestroy(() => gone.abort());
    this.zone.runOutsideAngular(() => {
      const on = <K extends keyof DocumentEventMap>(name: K, act: (event: DocumentEventMap[K]) => void, capture = true) =>
        document.addEventListener(name, act, {capture, signal: gone.signal, passive: name !== 'contextmenu'});
      on('pointermove', event => {
        if (event.pointerType === 'mouse' && (event.clientX !== this.mouse.x || event.clientY !== this.mouse.y)) this.mouse = {x: event.clientX, y: event.clientY, last: true, touch: false};
      });
      on('pointerdown', event => {
        this.mouse = {x: event.clientX, y: event.clientY, last: true, touch: event.pointerType !== 'mouse'};
        if (!this.menu().nativeElement.contains(event.target as Node)) this.hide();
      });
      // (on the window and before all others: in a chapter Sam keeps every key that isn't for him from the page, and F1 would be the browser's)
      window.addEventListener('keydown', event => this.onKey(event), {capture: true, signal: gone.signal});
      on('wheel', () => this.hide());
      // (last of all, so that who holds the menu back for a reason of its own, as a card held by a finger, is heard first)
      on('contextmenu', event => this.onMenu(event), false);
      window.addEventListener('blur', () => this.hide(), {signal: gone.signal});
      window.addEventListener('resize', () => this.hide(), {signal: gone.signal});
    });
  }

  protected name = (found: Found) => nameOfPart(found.part);
  protected above = (found: Found) => pathOf(found.part).filter(part => part.name !== nameOfPart(found.part)).map(part => part.name).slice(-2).join(' › ');

  private onMenu(event: MouseEvent) {
    const own = this.menu().nativeElement, there = document.elementFromPoint(event.clientX, event.clientY);
    let target = event.target as Element | null;
    if (there && target?.contains(there)) target = there; // (a greyed button says nothing itself: what it stands in gets the click)
    if (target && own.contains(target)) {
      event.preventDefault();
      return;
    }
    this.hide();
    // Shift: whoever wants the browser's menu here has it
    if (event.defaultPrevented || event.shiftKey || this.mouse.touch || !target || !this.guide.offered() || isUnderWindow()) return;
    if (openPage() === 'home' || target.closest('app-guide-panel') || target.closest('a[href]') || isTyped(target) || isMarked(target)) return;
    event.preventDefault();
    this.zone.run(() => this.open(target, event.clientX, event.clientY));
  }

  private open(target: Element, x: number, y: number) {
    this.clicked = target;
    this.found.set(null);
    this.guide.find(lookAt(target)).then(found => {
      if (this.clicked !== target) return;
      this.found.set(found);
      requestAnimationFrame(() => this.put(x, y));
    }, () => {}); // (no connection: the panel says it)
    const menu = this.menu().nativeElement;
    this.focused = document.activeElement as HTMLElement | null;
    menu.showPopover();
    this.put(x, y);
    this.item().nativeElement.focus({preventScroll: true});
  }

  /** At the pointer, inside the window. */
  private put(x: number, y: number) {
    const menu = this.menu().nativeElement, box = menu.getBoundingClientRect();
    menu.style.left = `${Math.max(8, Math.min(x, innerWidth - box.width - 8))}px`;
    menu.style.top = `${Math.max(8, y + box.height + 8 > innerHeight ? y - box.height : y)}px`;
  }

  protected choose() {
    const target = this.clicked, found = this.found();
    this.hide(false);
    if (target) this.guide.showWhat(target, found);
  }

  private hide(focusBack = true) {
    const menu = this.menu().nativeElement;
    if (!menu.matches(':popover-open')) return;
    const had = menu.contains(document.activeElement);
    menu.hidePopover();
    this.clicked = null;
    if (had && focusBack && this.focused?.isConnected) this.focused.focus({preventScroll: true});
  }

  private onKey(event: KeyboardEvent) {
    if (event.key === 'Escape' && this.menu().nativeElement.matches(':popover-open')) {
      event.stopPropagation();
      this.hide();
      return;
    }
    if (event.key !== 'F1' || event.ctrlKey || event.altKey || event.metaKey) {
      this.mouse.last = false;
      return;
    }
    event.preventDefault();
    event.stopImmediatePropagation();
    if (!this.guide.offered() || isUnderWindow()) return; // (but never the browser's own help)
    const target = this.clicked ?? this.meant();
    this.hide();
    this.zone.run(() => target ? this.guide.showWhat(target) : this.guide.show(openPage()));
  }

  /** What F1 asks about: what is under the mouse, or in focus when the keyboard was used last. */
  private meant(): Element | null {
    const focus = document.activeElement, inFocus = focus && focus !== document.body && !focus.closest('app-guide-panel') ? focus : null;
    const under = this.mouse.x < 0 || this.mouse.touch ? null : document.elementFromPoint(this.mouse.x, this.mouse.y);
    const there = under && !under.closest('app-guide-panel') && under !== document.body && under !== document.documentElement ? under : null;
    return this.mouse.last ? there ?? inFocus : inFocus ?? there;
  }
}
