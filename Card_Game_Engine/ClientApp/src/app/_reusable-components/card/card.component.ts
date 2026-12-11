import {Component, ElementRef, OnDestroy, ViewChild, input, inject} from '@angular/core';
import {MatTooltip} from "@angular/material/tooltip";
import {Subscription} from 'rxjs';
import {ResolvedAppearance, ThemeService} from "../../shared/services/theme.service";
import {
  CardPicture, GamePictures, cardImagePath, cardPicture, gamePictures, nameFontSize, ownBackOf, ownPictureStyle, rankShort, smallPicture, suitClass,
  suitSymbol
} from "./card-visuals";

/** How long a finger rests on a card with info before the info shows (same as a tooltip's delay on a phone). */
const LONG_PRESS_MS = 450;

/**
 * One playing card. Face up it shows its picture: a standard card's picture in the face style in use (theme
 * service), one of the game's own pictures, or, without a picture, its name. Face down it shows the card back in
 * use, or the game's own back. Pointing at a face-up card lists the values players may see (card.info).
 */
@Component({
  selector: 'app-card',
  imports: [MatTooltip],
  templateUrl: './card.component.html',
  styleUrl: './card.component.scss'
})
export class CardComponent implements OnDestroy {
  @ViewChild('cardElm') cardElement: ElementRef;
  @ViewChild('tip') private tip?: MatTooltip;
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

  look: ResolvedAppearance;
  private sub: Subscription;

  constructor() {
    const themeService = inject(ThemeService);

    this.look = themeService.current;
    this.sub = themeService.appearance$.subscribe(look => this.look = look);
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
    this.endPress();
    this.hideTouchInfo();
  }

  // ---- A finger shows the card's info by a long press (v0.42). The text stays until the next press anywhere
  // (not a moment after the finger lifts), and the release of that long press is not a click on the card.
  private pressTimer: ReturnType<typeof setTimeout> | null = null;
  private pressAt: { x: number, y: number } | null = null;
  private longPressed = false;
  private hideOnPress: ((e: Event) => void) | null = null;

  onPress(event: PointerEvent) {
    if (event.pointerType === 'mouse' || !this.info) return;
    this.endPress();
    this.pressAt = {x: event.clientX, y: event.clientY};
    this.pressTimer = setTimeout(() => {
      this.pressTimer = null;
      this.longPressed = true;
      this.tip?.show(0);
      this.hideTouchInfo();
      this.hideOnPress = () => this.hideTouchInfo(true);
      // armed on the next turn so this very press does not end it
      setTimeout(() => this.hideOnPress && document.addEventListener('pointerdown', this.hideOnPress, true), 0);
    }, LONG_PRESS_MS);
  }

  onPressMove(event: PointerEvent) {
    if (this.pressTimer && this.pressAt && Math.hypot(event.clientX - this.pressAt.x, event.clientY - this.pressAt.y) > 10) this.endPress();
  }

  onRelease() {
    this.endPress();
    // the click that follows a long press is not a pick; if none comes, the flag ends soon
    if (this.longPressed) setTimeout(() => this.longPressed = false, 400);
    // a browser may close the tooltip when the finger lifts (a synthesized mouse leave): it stays till the next press
    if (this.hideOnPress) for (const wait of [0, 120]) setTimeout(() => this.hideOnPress && this.tip?.show(0), wait);
  }

  swallowClick(event: MouseEvent) {
    if (!this.longPressed) return;
    this.longPressed = false;
    event.stopPropagation();
  }

  /** No save/copy menu from a long press on a phone (a card with info shows its text instead). */
  onContext(event: Event) {
    if (this.longPressed || (this.pressTimer && this.info)) event.preventDefault();
  }

  private endPress() {
    if (this.pressTimer) clearTimeout(this.pressTimer);
    this.pressTimer = null;
  }

  private hideTouchInfo(hide = false) {
    if (this.hideOnPress) document.removeEventListener('pointerdown', this.hideOnPress, true);
    if (hide) this.tip?.hide(0);
    this.hideOnPress = null;
  }

  get picture(): CardPicture {
    const picture = cardPicture(this.card(), this.from);
    return this.small() && picture.kind === 'own' ? {kind: 'own', src: smallPicture(picture.src)} : picture;
  }

  /** The game's own card back, if it has one. */
  get ownBack(): string | null {
    const back = ownBackOf(this.from, this.look.cardBackPicked);
    return back && this.small() ? smallPicture(back) : back;
  }

  get ownStyle(): Record<string, string> {
    return ownPictureStyle(this.from);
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

  /** What pointing at the card shows: nothing for a face-down card or a card with nothing to add. */
  get info(): string {
    const card = this.card();
    return card?.isFaceUp && card?.info ? card.info : '';
  }
}
