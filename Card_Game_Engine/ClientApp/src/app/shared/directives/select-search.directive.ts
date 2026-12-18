import {Directive, inject, OnDestroy, OnInit} from '@angular/core';
import {MatSelect} from '@angular/material/select';
import {MatOption} from '@angular/material/core';
import {Subscription} from 'rxjs';

/** Lists shorter than this open as before: a search box over five options is only in the way. */
const SEARCH_FROM = 8;

/**
 * v0.50 (l-v049-leftovers 1): a long pick list (an action, a trigger, a variable) gets a search box at its top while
 * open: typing filters the options by their words (start of a word first, then anywhere), "+ New…" options stay
 * last and always shown, arrows move among what is left and Enter takes it. Esc closes the list as before.
 */
@Directive({selector: 'mat-select[appSelectSearch]'})
export class SelectSearchDirective implements OnInit, OnDestroy {
  private select = inject(MatSelect);
  private opened?: Subscription;
  private box: HTMLInputElement | null = null;
  private shown: MatOption[] = [];
  private active = -1;

  ngOnInit() {
    // The list says it opened before its new panel is on the page: the box goes in once it is
    this.opened = this.select.openedChange.subscribe(open => open
      ? setTimeout(() => this.select.panelOpen && !this.box && this.open(), 0)
      : this.close());
  }

  ngOnDestroy() {
    this.opened?.unsubscribe();
    this.close();
  }

  private options(): MatOption[] {
    return this.select.options?.toArray() ?? [];
  }

  /** "+ New table…", "+ New variable…": always shown, below what matches. */
  private isNew(option: MatOption): boolean {
    return option.viewValue.trim().startsWith('+');
  }

  private open() {
    const panel: HTMLElement | undefined = this.select.panel?.nativeElement;
    if (!panel || this.options().length < SEARCH_FROM) return;
    const box = document.createElement('input');
    box.type = 'search';
    box.className = 'select-search';
    box.placeholder = 'Type to search';
    box.setAttribute('aria-label', 'Search the list');
    box.autocomplete = 'off';
    box.spellcheck = false;
    box.addEventListener('input', () => this.filter());
    box.addEventListener('keydown', event => this.key(event));
    panel.prepend(box);
    this.box = box;
    this.shown = this.options();
    // A phone's keyboard would cover the list it opens over: there the box waits for a tap
    if (!matchMedia('(pointer: coarse)').matches) setTimeout(() => box.focus(), 0);
  }

  private close() {
    this.box?.remove();
    this.box = null;
    const all = this.options();
    for (const option of all) option._getHostElement().style.display = '';
    // v0.50: the options searched were moved to the top: back in their own order (they stay for the next opening)
    const parent = all[0]?._getHostElement().parentElement;
    if (parent && all.every(o => o._getHostElement().parentElement === parent)) {
      const after = all[all.length - 1]._getHostElement().nextSibling;
      for (const option of all) parent.insertBefore(option._getHostElement(), after);
    }
  }

  private filter() {
    const typed = (this.box?.value ?? '').trim().toLowerCase().replace(/_/g, ' ');
    const words = (o: MatOption) => o.viewValue.toLowerCase().replace(/_/g, ' ');
    const starts = (o: MatOption) => words(o).split(/[\s.(]+/).some(w => w.startsWith(typed));
    const holds = (o: MatOption) => words(o).includes(typed);
    const all = this.options();
    const plain = all.filter(o => !this.isNew(o));
    const first = typed ? plain.filter(starts) : plain;
    const then = typed ? plain.filter(o => !starts(o) && holds(o)) : [];
    this.shown = [...first, ...then, ...all.filter(o => this.isNew(o))];
    const keep = new Set(this.shown);
    for (const option of all) option._getHostElement().style.display = keep.has(option) ? '' : 'none';
    // The ones that start with it first: the option elements are moved in the list's order
    // (only in a plain list: a list in groups keeps its order)
    const parent = all[0]?._getHostElement().parentElement;
    if (parent && all.every(o => o._getHostElement().parentElement === parent)) for (const option of this.shown) parent.appendChild(option._getHostElement());
    this.active = this.shown.findIndex(o => !o.disabled && !this.isNew(o));
    this.mark();
  }

  private mark() {
    const option = this.shown[this.active];
    if (option) {
      this.select._keyManager.setActiveItem(option);
      option._getHostElement().scrollIntoView({block: 'nearest'});
    }
  }

  private key(event: KeyboardEvent) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      const count = this.shown.length;
      if (!count) return;
      const step = event.key === 'ArrowDown' ? 1 : count - 1;
      for (let i = 0; i < count; i++) {
        this.active = (this.active + step + count) % count;
        if (!this.shown[this.active].disabled) break;
      }
      this.mark();
    } else if (event.key === 'Enter') {
      event.preventDefault();
      const option = this.shown[this.active];
      if (option && !option.disabled) option._selectViaInteraction();
    } else if (event.key === 'Escape' || event.key === 'Tab') {
      this.select.close();
    }
    // Every other key is the box's: the list's own type-ahead (and space choosing) must not take it
    event.stopPropagation();
  }
}
