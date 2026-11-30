import {Component, ElementRef, Input, OnDestroy, ViewChild} from '@angular/core';
import {Subscription} from 'rxjs';
import {suitsObject} from "../../create-game/namespace/enums/suit.enum";
import {ResolvedAppearance, ThemeService} from "../../shared/services/theme.service";
import {cardImagePath, rankShort, suitClass, suitSymbol} from "./card-visuals";

/** One playing card, drawn with the card back and face style in use (theme service). */
@Component({
  selector: 'app-card',
  standalone: true,
  imports: [],
  templateUrl: './card.component.html',
  styleUrl: './card.component.scss'
})
export class CardComponent implements OnDestroy {
  @ViewChild('cardElm') cardElement: ElementRef;
  @Input() card: any;

  suits = suitsObject;
  look: ResolvedAppearance;
  private sub: Subscription;

  constructor(themeService: ThemeService) {
    this.look = themeService.current;
    this.sub = themeService.appearance$.subscribe(look => this.look = look);
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
  }

  getCardImagePath(): string {
    return cardImagePath(this.card);
  }

  get rank(): string {
    return rankShort(this.card);
  }

  get symbol(): string {
    return suitSymbol(this.card);
  }

  get suitClass(): string {
    return suitClass(this.card);
  }

  get altText(): string {
    return this.card?.name || `${this.rank} of ${this.suits[this.card?.suit]?.display ?? ''}`;
  }
}
