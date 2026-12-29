import {AfterViewInit, ChangeDetectorRef, Component, ElementRef, NgZone, OnDestroy, ViewChild, computed, effect, input, inject, untracked, viewChild} from '@angular/core';
import {Subscription} from 'rxjs';
import {CardZoomService} from "../../shared/services/card-zoom.service";
import {ResolvedAppearance, ThemeService} from "../../shared/services/theme.service";
import {
  CardPicture, GamePictures, OwnBack, behindFace, cardImagePath, cardPicture, drawnOn, gamePictures, isSeeThrough, nameFontSize, shownAlone, ownBackOf, ownPictureStyle,
  rankShort, smallPicture, suitClass, suitSymbol
} from "./card-visuals";
import {CardValues} from "../../shared/card-values/card-values";
import {roomCardShows, sameValues, valuesOnTable} from "../../shared/card-values/card-shows";
import {ShownValue} from "../../shared/card-values/model";
import {ReadyShow, isThere} from "../../shared/card-values/settings";
import {Card} from "../../play-game/namespace/classes/card";

/**
 * One playing card. Face up it shows its picture: a standard card's picture in the face style in use (theme
 * service), one of the game's own pictures, or, without a picture, its name. Face down it shows the card back in
 * use, or the game's own back. Holding or pointing at a face-up card of a game shows it big, with what it says in words
 * (CardZoomService). The values the game shows on its cards (card.shows) are drawn over the picture (shared/card-values).
 */
@Component({
  selector: 'app-card',
  templateUrl: './card.component.html',
  styleUrl: './card.component.scss'
})
export class CardComponent implements AfterViewInit, OnDestroy {
  @ViewChild('cardElm') cardElement: ElementRef;
  readonly card = input<any>(undefined);
  /**
   * For a page that shows many small cards: a vector picture is shown as a small bitmap copy of it, which costs
   * the browser far less to draw (see smallPicture).
   */
  readonly small = input(false);
  /**
   * The own pictures this card reads, for a card that isn't one of the game on screen (a deck shown in the Decks
   * gallery). Left out: the pictures of the game being played or built.
   */
  readonly pictures = input<GamePictures | null>(null);

  /** v0.55: how the values on this card look. Left out: as the game in the room shows them. */
  readonly shows = input<ReadyShow[] | null>(null);
  /** v0.61: the cards seen through it where it lies, from the top down: seen big they are there too. */
  readonly under = input<Card[] | null>(null);
  /** A value that changes is seen changing at once (the builder's card; on the table a step says when). */
  readonly lively = input(false);

  look: ResolvedAppearance;
  private sub: Subscription;

  constructor() {
    const themeService = inject(ThemeService);

    this.look = themeService.current;
    const cdr = inject(ChangeDetectorRef);
    this.sub = themeService.appearance$.subscribe(look => {
      this.look = look;
      cdr.markForCheck(); // (it may lie on a board that is only looked through when it changes)
    });
    const zone = inject(NgZone);
    effect(() => {
      const svg = this.valuesSvg()?.nativeElement ?? null, card: Card | undefined = this.card(), shows = this.showsHere();
      // Outside Angular: a change draws for every picture on the screen, and nothing else of the app follows from it
      untracked(() => zone.runOutsideAngular(() => this.drawValues(svg, card, shows)));
    });
  }

  // ---- the values on the card (v0.55)
  private readonly valuesSvg = viewChild<ElementRef<SVGSVGElement>>('values');
  private readonly showsHere = computed(() => this.shows() ?? roomCardShows());
  readonly hasValues = computed(() => {
    const card: Card | undefined = this.card();
    // (where cards may be frozen or asleep the drawing is there before that and after it: it comes and goes on it)
    return !!card?.isFaceUp && (!!card.shows?.length && this.showsHere().length > 0 || this.showsHere().some(show => show.look.state));
  });
  private values: { svg: SVGSVGElement, drawing: CardValues, card: number | undefined, shows: ReadyShow[] } | null = null;

  private drawValues(svg: SVGSVGElement | null, card: Card | undefined, shows: ReadyShow[]) {
    if (this.values && this.values.svg !== svg) this.dropValues();
    if (!svg || !card) return;
    const isNew = !this.values;
    const values = this.values ??= {svg, drawing: new CardValues(svg), card: card.id, shows};
    if (isNew) watchSize(svg, values.drawing);
    const other = isNew || values.card !== card.id || values.shows !== shows;
    Object.assign(values, {card: card.id, shows});
    const now = (card.shows ?? []).filter(isThere), {drawing} = values;
    const as = (these: ShownValue[]) => (other || !sameValues(drawing.now, these)) && drawing.set(shows, these);
    // While cards of this step still move, it keeps showing what it showed
    const held = valuesOnTable.heldFor(card.id)?.filter(isThere);
    if (held && !sameValues(held, now)) {
      as(held);
      valuesOnTable.wait(drawing, shows, now);
      return;
    }
    valuesOnTable.forget(drawing);
    if (this.lively() && !other) {
      if (this.look.reduceMotion) as(now); else if (!sameValues(drawing.now, now)) drawing.play(shows, now);
    } else {
      as(now);
    }
  }

  private dropValues() {
    if (!this.values) return;
    unwatchSize(this.values.svg);
    valuesOnTable.forget(this.values.drawing);
    this.values.drawing.destroy();
    this.values = null;
  }

  // ---- seen big (v0.55)
  private readonly zoom = inject(CardZoomService);
  private readonly zoomable = computed<Card | null>(() => {
    const card: Card | undefined = this.card();
    // (an empty face with nothing behind it: there is nothing to see big either)
    return card?.isFaceUp && card.id > 0 && !this.small() && (card.info || shownAlone(card, false) !== 'nothing') ? card : null;
  });

  ngAfterViewInit() {
    this.zoom.add(this.cardElement.nativeElement, {card: this.zoomable, under: this.under});
  }

  ngOnDestroy(): void {
    this.dropValues();
    this.sub?.unsubscribe();
    this.zoom.remove(this.cardElement.nativeElement);
  }

  get picture(): CardPicture {
    const picture = cardPicture(this.card(), this.from);
    return this.small() && picture.kind === 'own' ? {kind: 'own', src: smallPicture(picture.src)} : picture;
  }

  /** The game's own card back, if it has one (without a picture: nobody sees a face-down card). */
  get ownBack(): OwnBack | null {
    const back = ownBackOf(this.from, this.look.cardBackPicked);
    return back?.src && this.small() ? {...back, src: smallPicture(back.src)} : back;
  }

  /** v0.57: what is behind what it shows: a color, NOTHING_BEHIND, or null (the usual card). */
  get behind(): string | null {
    return behindFace(this.card(), this.from);
  }

  ownStyle(behind: string | null): Record<string, string> {
    return ownPictureStyle(this.from, behind);
  }

  /** How its name, or its rank and suit, are drawn on what is behind them. */
  readonly drawnOn = drawnOn;

  /** v0.57: nothing behind what it shows, or behind the game's own back: the table shows through it. */
  get seeThrough(): boolean {
    return isSeeThrough(this.card(), this.look.cardBackPicked, this.from);
  }

  private get from(): GamePictures {
    return this.pictures() ?? gamePictures();
  }

  imagePath(picture: { value: number, suit: number }): string {
    return cardImagePath(picture);
  }

  rank(picture: { value: number }): string {
    return rankShort(picture);
  }

  symbol(picture: { suit: number }): string {
    return suitSymbol(picture);
  }

  suitClass(picture: { suit: number }): string {
    return suitClass(picture);
  }

  nameSize(name: string): number {
    return nameFontSize(name);
  }

  get altText(): string {
    return this.card()?.name || 'Card';
  }
}

/** One observer for all cards with values: a small card shows fewer of them, bigger. */
const sized = new Map<Element, CardValues>();
let sizes: ResizeObserver | null = null;
/** How wide the last card measured was: the best guess for a new one until it is measured too. */
let lastWidth = 0;

function watchSize(svg: SVGSVGElement, drawing: CardValues) {
  drawing.size(lastWidth);
  sized.set(svg, drawing);
  sizes ??= new ResizeObserver(entries => entries.forEach(entry => {
    const width = entry.contentRect.width;
    if (!width) return;
    lastWidth = width;
    sized.get(entry.target)?.size(width);
  }));
  sizes.observe(svg);
}

function unwatchSize(svg: SVGSVGElement) {
  sizes?.unobserve(svg);
  sized.delete(svg);
}
