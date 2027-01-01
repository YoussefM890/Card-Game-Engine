import {computed, inject, Injectable, signal} from '@angular/core';
import {toObservable} from '@angular/core/rxjs-interop';
import {asapScheduler, auditTime, combineLatest, Observable, Subject, take} from 'rxjs';
import {EngineCatalog} from '../../shared/models/classes/engine-catalog';
import {HandedOutService} from '../../shared/places/handed-out.service';
import {CatalogService} from '../../shared/services/catalog.service';
import {GameVariantsService} from '../../shared/services/game-variants.service';
import {SignalRService} from '../../shared/services/signalr.service';
import {gameLoaded} from '../import-rules/game-json';
import {Feature, FeatureKey, featureOf, featureOfElement, featureOfPage, FeaturePlace, FEATURES, usedFeatures} from './features';

/**
 * Where the builder is asked to go: a feature just switched on, or the Features page (from a list of the rules). `at` is the
 * place in the game file where that list was open: the way back leads there.
 */
export type FeatureVisit = { feature: Feature, at: string | null } | { list: true, at: string | null };

/**
 * v0.63: which of the builder's features are on (features.ts says what each is). `show('timers')` switches one on and brings
 * the maker to it, from anywhere: the Features page, the tutorial, the helper.
 */
@Injectable({providedIn: 'root'})
export class BuilderFeaturesService {
  private signalr = inject(SignalRService);
  private variants = inject(GameVariantsService);
  private catalogs = inject(CatalogService);
  private handedOut = inject(HandedOutService);
  private catalog: EngineCatalog | null = null;

  /** What the game uses, with where: on whatever the maker switched. */
  readonly used = signal<ReadonlyMap<FeatureKey, FeaturePlace[]>>(new Map());
  /** What the maker switched on (kept in the game's "modules"). */
  private readonly chosen = signal<readonly string[]>([]);
  /**
   * What was on since this game was opened: a page doesn't leave the menu under one's hands because its last timer was taken
   * out. Switching it off does, and so does another game.
   */
  private readonly seen = signal<ReadonlySet<string>>(new Set());

  readonly on = computed<ReadonlySet<string>>(() => new Set([...this.chosen(), ...this.used().keys(), ...this.seen()]),
    {equal: (a, b) => a.size === b.size && [...a].every(key => b.has(key))});
  readonly on$: Observable<ReadonlySet<string>> = toObservable(this.on);

  /**
   * The one the maker was brought to: its page opens the part it lives in, and says where that is when it was just switched on
   * (`isNew`). Null once another page is open, or that line is closed.
   */
  readonly shown = signal<{ feature: Feature, isNew: boolean } | null>(null);
  /** The builder goes there (create-game.component.ts). */
  readonly visits$ = new Subject<FeatureVisit>();
  /** The step whose list led to the Features page: what is switched on there brings the maker back to it. */
  private askedAt: string | null = null;

  constructor() {
    gameLoaded.subscribe(() => this.anotherGame());
    this.signalr.Modules$.subscribe(modules => {
      if (modules === null) this.anotherGame(); // a new game: nothing was chosen in it yet
    });
    // One look at the game for all that changes at once (a game put in the builder changes dozens of times)
    combineLatest([this.catalogs.catalog$, this.signalr.Draft$, this.signalr.Modules$]).pipe(auditTime(0, asapScheduler))
      .subscribe(([catalog]) => {
        this.catalog = catalog;
        this.look();
      });
  }

  private look() {
    const game = this.signalr.createGameForm;
    if (!this.catalog || !game) return;
    this.chosen.set(game.get('modules')!.value ?? []);
    this.used.set(usedFeatures(game.value, this.catalog, this.variants.opened()?.base));
    const seen = this.seen(), now = [...this.chosen(), ...this.used().keys()].filter(key => !seen.has(key));
    if (now.length) this.seen.set(new Set([...seen, ...now]));
  }

  private anotherGame() {
    this.seen.set(new Set());
    this.shown.set(null);
  }

  isOn(key: string | undefined): boolean {
    return !key || this.on().has(key);
  }

  /** On because the game uses it: there is no switch then, only where. */
  isUsed(key: FeatureKey): boolean {
    return this.used().has(key);
  }

  /** The menu has this page: a basic one, or its feature is on (in the game as it is this moment). */
  hasPage(page: string): boolean {
    const feature = featureOfPage(page);
    if (feature) this.look();
    return this.isOn(feature?.key);
  }

  /** A page is open now: what is said of a feature elsewhere goes. */
  arrive(page: string) {
    if (page !== 'features') this.askedAt = null;
    if (this.shown()?.feature.page !== page) this.shown.set(null);
  }

  /** The maker was just brought to this feature. */
  isShown(key: FeatureKey): boolean {
    return this.shown()?.feature.key === key;
  }

  /** A page asked for by name (a link, a place to go to) joins the menu. */
  openPage(page: string) {
    const feature = featureOfPage(page);
    if (feature && !this.hasPage(page)) this.turnOn(feature.key);
  }

  turnOn(key: FeatureKey) {
    this.write(modules => modules.includes(key) ? modules : [...modules, key]);
  }

  /** (One in use stays on: the game says so itself.) */
  turnOff(key: FeatureKey) {
    if (this.isUsed(key)) return;
    this.seen.set(new Set([...this.seen()].filter(one => one !== key)));
    if (this.shown()?.feature.key === key) this.shown.set(null);
    this.write(modules => modules.filter(one => one !== key));
  }

  /** (With the catalog here, a new game's list holds what is on from the start: CatalogService.) */
  private write(change: (modules: string[]) => string[]) {
    this.catalogs.catalog$.pipe(take(1)).subscribe(() => {
      const control = this.signalr.createGameForm.get('modules')!;
      control.setValue(change(control.value ?? []));
      this.chosen.set(control.value);
      // A switch is the game's, not one variant's: else the variant would say that it changes the features
      this.variants.alsoInGame(game => game.modules = change(Array.isArray(game.modules) ? game.modules : []));
    });
  }

  /** Switches a feature on, if it is off, and brings the maker to where it lives. The one call for the tutorial and the helper. */
  show(key: FeatureKey) {
    const feature = featureOf(key);
    if (!feature) return;
    const isNew = !this.isOn(key);
    if (isNew) this.turnOn(key);
    this.shown.set({feature, isNew});
    this.visits$.next({feature, at: this.askedAt});
  }

  /** The Features page, as "More in Features" of a list opens it (`from`: the field with that list). */
  showList(from?: Element) {
    const place = from?.closest('[data-focus]')?.getAttribute('data-focus');
    const at = place?.startsWith('/') ? place : null;
    this.visits$.next({list: true, at});
    this.askedAt = at;
  }

  /** The features whose steps (or triggers) a list leaves out now, for its last line. */
  leftOut(kind: 'actions' | 'triggers'): Feature[] {
    const on = this.on(), keys = new Set((this.catalog?.[kind] ?? []).map(featureOfElement));
    // (in the tutorial only those that were handed out)
    return FEATURES.filter(feature => keys.has(feature.key) && !on.has(feature.key) && this.handedOut.has('features.feature:' + feature.key));
  }

  /** The feature a formula's word belongs to, while that one is off. */
  wordLeftOut(word: string): Feature | undefined {
    return FEATURES.find(feature => feature.words?.includes(word.toLowerCase()) && !this.isOn(feature.key));
  }
}
