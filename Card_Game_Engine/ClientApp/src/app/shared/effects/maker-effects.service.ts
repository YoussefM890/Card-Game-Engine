import {inject, Injectable} from '@angular/core';
import {MatSnackBar} from '@angular/material/snack-bar';
import {cardNameOf, resolveColumns} from '../../create-game/namespace/classes/card-columns';
import {namesPicked, PICKED_SETTINGS} from '../functions/picked-value';
import {MyGamesService} from '../services/my-games.service';
import {SignalRService} from '../services/signalr.service';
import {findEffect, freeEffectId, GameEffect, GameEffects} from './own-effects';

/** A card of the game as the effects are tried on it. */
export interface TryCard {
  value: number;
  suit: number;
  name: string;
  face?: string | null;
  behind?: string | null;
  showName?: boolean | null;
  isFaceUp: boolean;
}

/** The own effects of the game being built (v0.59): the one place that adds, changes and removes them. */
@Injectable({providedIn: 'root'})
export class MakerEffectsService {
  private signalr = inject(SignalRService);
  private snackbar = inject(MatSnackBar);
  private myGames = inject(MyGamesService);

  get effects(): GameEffects {
    return this.signalr.createGameForm?.get('effects')?.value ?? {};
  }

  /** Keeps an effect: a new one (its id is given back), or what one that is there becomes. */
  keep(effect: GameEffect, id = freeEffectId(this.effects, effect.name ?? '')): string {
    const tidy = Object.fromEntries(Object.entries(effect).filter(([, value]) => value != null && value !== '')) as unknown as GameEffect;
    this.set({...this.effects, [id]: tidy});
    return id;
  }

  remove(id: string) {
    const {[id]: gone, ...rest} = this.effects, game = this.myGames.opened;
    if (!gone) return;
    this.set(rest);
    this.snackbar.open(`"${gone.name ?? id}" removed.`, 'Undo', {duration: 6000}).onAction()
      .subscribe(() => this.myGames.opened === game && this.set({...this.effects, [id]: gone})); // (else another game is open by now)
  }

  /** How many steps name it (in an if( ) too). */
  uses(id: string): number {
    let found = 0;
    const {effects} = this, look = (part: any) => {
      if (!part || typeof part !== 'object') return;
      if (!Array.isArray(part) && (part.id === PICKED_SETTINGS.effect || part.id === PICKED_SETTINGS.animation) && 'value' in part)
        if (namesPicked(part.value).some(name => findEffect(effects, name)?.id === id)) found++;
      Object.values(part).forEach(look);
    };
    const form = this.signalr.createGameForm?.getRawValue() ?? {};
    look([form.rules, form.manualTriggers]);
    return found;
  }

  /** So many different cards of the game (plain ones when it has none yet). */
  cards(count: number): TryCard[] {
    const form = this.signalr.createGameForm?.getRawValue() ?? {}, columns = resolveColumns(form.cardColumns), seen = new Set<string>(), found: TryCard[] = [];
    for (const card of form.startingDeck ?? []) {
      const name = cardNameOf(card, columns), key = `${name}|${card.face ?? ''}`;
      if (seen.has(key)) continue;
      seen.add(key);
      found.push({value: card.value, suit: card.suit, name, face: card.face, behind: card.behind, showName: card.showName, isFaceUp: true});
      if (found.length === count) return found;
    }
    for (let i = 0; found.length < count; i++) found.push(found.length > 1 ? found[i % found.length] : {value: 1 + i, suit: 1 + i % 4, name: 'Card', isFaceUp: true});
    return found;
  }

  private set(effects: GameEffects) {
    const control = this.signalr.createGameForm.get('effects')!;
    control.setValue(Object.keys(effects).length ? effects : null);
    control.markAsDirty();
  }
}
