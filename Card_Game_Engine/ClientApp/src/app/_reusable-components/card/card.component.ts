import {Component, ElementRef, OnDestroy, ViewChild, input, inject} from '@angular/core';
import {MatTooltip} from "@angular/material/tooltip";
import {Subscription} from 'rxjs';
import {ResolvedAppearance, ThemeService} from "../../shared/services/theme.service";
import {
  CardPicture, GamePictures, cardImagePath, cardPicture, gamePictures, nameFontSize, ownPictureStyle, rankShort, smallPicture, suitClass,
  suitSymbol
} from "./card-visuals";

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
  }

  get picture(): CardPicture {
    const picture = cardPicture(this.card(), this.from);
    return this.small() && picture.kind === 'own' ? {kind: 'own', src: smallPicture(picture.src)} : picture;
  }

  /** The game's own card back, if it has one. */
  get ownBack(): string | null {
    const pictures = this.from;
    const back = pictures.back ? pictures.items[pictures.back] ?? null : null;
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
