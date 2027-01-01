import {Injectable, computed, effect, inject, signal} from '@angular/core';
import {HandedOutService} from '../shared/places/handed-out.service';
import {SignalRService} from '../shared/services/signalr.service';
import {Guide, GuidePart, readGuide} from './guide-index';
import {findPart, Found, Looked, nameOfPart, partOf} from './guide-find';
import {lookAt} from './guide-look';

/** What the panel shows now. `turn` counts, so asking for the same part again lights it up again. */
export interface GuideView {
  part: GuidePart | null;
  turn: number;
}

/**
 * v0.63: the guide, opened at a part of it that lights up. Anybody can ask for one:
 *
 *     guide.show('players')                  the part of a page (guide-pages.ts)
 *     guide.show('players.perspective')      a word of that page's part: Perspective
 *     guide.show('step:Move Cards')          a step of a rule; 'trigger:Card Moved' a trigger
 *     guide.show('tables/for-each-row-of')   a part by its own address (GuidePart.id)
 *     guide.show('players.add')              a place of places.ts
 *     guide.show('who may see a cell')       words
 *     guide.showWhat(element)                what stands on the page there, as a right click does
 *
 * The first five are kept true by tests/guide.test.mjs, which finds every `guide.show('...')`, `data-guide="..."` and `guide: '...'`.
 */
@Injectable({providedIn: 'root'})
export class GuideService {
  private readonly room = inject(SignalRService);
  private readonly handedOut = inject(HandedOutService);
  /**
   * Not in the chapters where Sam hands the app out piece by piece: the guide speaks of what isn't there yet, and it would lie on
   * what he lights up. Then nothing opens it, and nothing offers it. (A chapter that gives "bar.guide" would have it.)
   */
  readonly offered = computed(() => !this.room.practice() || !!this.handedOut.given()?.has('bar.guide'));
  /** It was opened once: from then on the panel is kept, so it opens at once and where it was. */
  readonly wanted = signal(false);
  readonly opened = signal(false);
  readonly view = signal<GuideView>({part: null, turn: 0});
  /** What was clicked: it stays where it was on the screen while the page makes room for the guide. */
  readonly clicked = signal<Element | null>(null);
  /** A part is being looked for (the first time the guide has to be loaded): no need to show the contents meanwhile. */
  readonly looking = signal(false);
  readonly guide = signal<Guide | null>(null);
  /** The guide could not be loaded (no connection). */
  readonly failed = signal(false);
  /** What was looked at before, for Back. */
  private readonly before = signal<(GuidePart | null)[]>([]);
  readonly canGoBack = computed(() => this.before().length > 0);
  private loading: Promise<Guide> | null = null;

  constructor() {
    effect(() => {
      if (!this.offered()) this.close();
    });
  }

  /** Reads the guide once; a menu that names the part asks for it before the panel does. */
  load(): Promise<Guide> {
    this.failed.set(false);
    return this.loading ??= fetch('assets/Guide.md').then(async answer => {
      if (!answer.ok) throw new Error('The guide is not there: ' + answer.status);
      const guide = readGuide(await answer.text());
      this.guide.set(guide);
      return guide;
    }).catch(error => {
      this.loading = null;
      this.failed.set(true);
      throw error;
    });
  }

  /** Opens the guide at what `what` names (see above); without it, where it was, or at its contents the first time. */
  async show(what?: string, from: Element | null = null): Promise<GuidePart | null> {
    if (!this.offered()) return null;
    if (!what) {
      this.open(from);
      return null;
    }
    this.looking.set(true);
    this.open(from);
    const part = await this.partOf(what).catch(() => null);
    this.looking.set(false);
    if (part) this.showPart(part);
    return part;
  }

  /** Opens the guide at the part about something on the page; `known`: the part that was offered for it already (a menu or a list it stood in may be gone by now). */
  async showWhat(element: Element, known: Found | null = null): Promise<Found | null> {
    if (!this.offered()) return null;
    const looked = known ? null : lookAt(element);
    this.looking.set(true);
    this.open(element);
    const found = looked ? await this.find(looked).catch(() => null) : known;
    this.looking.set(false);
    if (found) this.showPart(found.part);
    return found;
  }

  showPart(part: GuidePart) {
    const now = this.view();
    if (now.part && now.part !== part) this.before.update(all => [...all.slice(-30), now.part]);
    this.view.set({part, turn: now.turn + 1});
    if (!this.opened()) this.open();
  }

  back() {
    const all = this.before();
    if (!all.length) return;
    this.before.set(all.slice(0, -1));
    this.view.update(now => ({part: all.at(-1)!, turn: now.turn + 1}));
  }

  close() {
    this.opened.set(false);
  }

  /** The part a name, a place or words stand for: "Read more" asks it to say what it opens. */
  async partOf(what: string): Promise<GuidePart | null> {
    return partOf(await this.load(), what);
  }

  async nameOf(what: string): Promise<string> {
    const part = await this.partOf(what);
    return part ? nameOfPart(part) : '';
  }

  async find(looked: Looked): Promise<Found> {
    return findPart(await this.load(), looked);
  }

  private open(from: Element | null = null) {
    if (!this.offered()) return; // (a chapter may have begun while the guide was being read)
    this.clicked.set(from);
    this.wanted.set(true);
    this.opened.set(true);
    this.load().catch(() => {}); // (the panel says it, with a button to try again)
  }
}
