import {Component, ElementRef, OnDestroy, ViewChild, input, inject} from '@angular/core';
import {Subscription} from 'rxjs';
import {suitsObject} from "../../create-game/namespace/enums/suit.enum";
import {ResolvedAppearance, ThemeService} from "../../shared/services/theme.service";
import {cardImagePath, rankShort, suitClass, suitSymbol} from "./card-visuals";

/** One playing card, drawn with the card back and face style in use (theme service). */
@Component({
  selector: 'app-card',
  imports: [],
  templateUrl: './card.component.html',
  styleUrl: './card.component.scss'
})
export class CardComponent implements OnDestroy {
  @ViewChild('cardElm') cardElement: ElementRef;
  readonly card = input<any>(undefined);

  suits = suitsObject;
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

  getCardImagePath(): string {
    return cardImagePath(this.card());
  }

  get rank(): string {
    return rankShort(this.card());
  }

  get symbol(): string {
    return suitSymbol(this.card());
  }

  get suitClass(): string {
    return suitClass(this.card());
  }

  get altText(): string {
    const card = this.card();
    return card?.name || `${this.rank} of ${this.suits[card?.suit]?.display ?? ''}`;
  }
}
