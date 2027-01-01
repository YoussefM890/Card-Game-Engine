import {computed, effect, inject, Injectable, signal} from '@angular/core';
import {toObservable} from '@angular/core/rxjs-interop';
import {SignalRService} from '../services/signalr.service';
import {arrivingSheetOf, HandedOut, isHandedOut, sheetOf} from './handed-out';

const KEY = 'cge.handed-out';

/**
 * v0.63: in a room to practise in (the tutorial's) the builder and the table hold only what was handed out so far; everywhere
 * else this says yes to everything. Controls and columns with a place of their own (places.ts) go by themselves, through one style
 * sheet; what is made from data asks `has`: the menu, the lists of triggers and steps.
 */
@Injectable({providedIn: 'root'})
export class HandedOutService {
  private readonly room = inject(SignalRService);
  private readonly kept = signal<HandedOut>(this.read());

  /** Null outside of the tutorial, whatever was kept. */
  readonly given = computed<HandedOut>(() => this.room.practice() ? this.kept() : null);
  readonly given$ = toObservable(this.given);

  /** Handed out, and still on its way. */
  private arriving: readonly string[] = [];
  private readonly arrivingSheet = document.createElement('style');

  constructor() {
    const sheet = document.createElement('style');
    document.head.append(sheet, this.arrivingSheet);
    effect(() => sheet.textContent = sheetOf(this.given()));
  }

  has(ref: string): boolean {
    return isHandedOut(ref, this.given());
  }

  /** What is there from now on (null: everything); kept for the tab, so a reload shows the same. */
  set(given: HandedOut) {
    if (given) sessionStorage.setItem(KEY, JSON.stringify([...given])); else sessionStorage.removeItem(KEY);
    this.kept.set(given);
  }

  /** Nobody sees these before they have landed. Said before `set`: they are never on the page for a moment first. */
  hideUntil(refs: readonly string[]) {
    this.arriving = refs;
    this.arrivingSheet.textContent = arrivingSheetOf(refs);
  }

  landed(ref: string) {
    this.hideUntil(this.arriving.filter(other => other !== ref));
  }

  private read(): HandedOut {
    try { return new Set<string>(JSON.parse(sessionStorage.getItem(KEY) ?? 'x')); } catch { return null; }
  }
}
