import {Component, computed, inject} from '@angular/core';
import {CardComponent} from "../../../_reusable-components/card/card.component";
import {isSeeThrough, nameShown} from "../../../_reusable-components/card/card-visuals";
import {roomCardShows} from "../../card-values/card-shows";
import {isThere} from "../../card-values/settings";
import {written} from "../../card-values/shapes";
import {CardZoomService} from "../../services/card-zoom.service";

/** How far the big card stays from the card it shows and from the edges of the window. */
const AWAY = 14, EDGE = 8;

/**
 * v0.55: the card being held or pointed at, big, with its name and its values in words ("Health 2 of 3"). For a mouse it
 * stands beside the card and lets the mouse through; for a finger it takes the half of the screen the finger isn't on,
 * and stays until the next tap.
 */
@Component({
  selector: 'app-card-zoom',
  imports: [CardComponent],
  templateUrl: './card-zoom.component.html',
  styleUrl: './card-zoom.component.scss'
})
export class CardZoomComponent {
  readonly zoom = inject(CardZoomService);

  /** v0.57: nothing is behind this card (v0.61: nor behind the lowest one under it): big, it stands on a plate, or the cards of the table would be read through it. */
  readonly alone = computed(() => {
    const now = this.zoom.shown(), lowest = now?.under.at(-1) ?? now?.card;
    return !!lowest && isSeeThrough(lowest, false);
  });

  /** v0.57: its name in words beside it, unless the game keeps that off its cards. */
  readonly name = computed(() => {
    const card = this.zoom.shown()?.card;
    return card && nameShown(card) ? card.name : null;
  });

  /** The values drawn on the card, each in words. */
  readonly values = computed(() => {
    const card = this.zoom.shown()?.card;
    return roomCardShows().flatMap(show => {
      const value = card?.shows?.find(v => v.id === show.id);
      if (!value || !isThere(value)) return [];
      if (show.look.state) return [{name: show.name, amount: '', note: ''}];
      const amount = value.text ?? written(value.number ?? 0);
      const isPart = value.number !== null && value.full !== null && !!show.look.needsFull;
      const usual = value.number !== null && value.normal !== null && value.normal !== value.number && !(isPart && value.normal === value.full);
      return [{name: show.name, amount: isPart ? `${amount} of ${written(value.full!)}` : amount, note: usual ? `normally ${written(value.normal!)}` : ''}];
    });
  });

  /** What else the card has that players may see. */
  readonly lines = computed(() => {
    const said = new Set(this.values().map(value => value.name.toLowerCase()));
    return (this.zoom.shown()?.card.info ?? '').split('\n').filter(line => line).map(line => {
      const colon = line.indexOf(': ');
      return {name: line.slice(0, Math.max(0, colon)), value: line.slice(colon + (colon < 0 ? 1 : 2))};
    }).filter(line => !said.has(line.name.toLowerCase()));
  });

  /** Where it stands: over the card or under it, whichever has room, else beside it. */
  readonly place = computed(() => {
    const now = this.zoom.shown();
    if (!now) return null;
    const {from, touch} = now, {innerWidth, innerHeight} = window;
    const [x, y] = [from.left + from.width / 2, from.top + from.height / 2];
    if (touch) return {side: innerWidth > innerHeight ? x < innerWidth / 2 ? 'right' : 'left' : y < innerHeight / 2 ? 'bottom' : 'top'};
    const height = Math.min(300, innerHeight * 0.45), width = height * 0.75 + (this.values().length || this.lines().length ? 210 : 0);
    const inside = (at: number, size: number, room: number) => Math.max(EDGE, Math.min(room - size - EDGE, at));
    const above = from.top - AWAY - height, below = from.bottom + AWAY;
    if (above >= EDGE || below + height <= innerHeight - EDGE)
      return {side: 'at', height, left: inside(x - width / 2, width, innerWidth), top: above >= EDGE ? above : below};
    const right = from.right + AWAY;
    return {side: 'at', height, left: right + width <= innerWidth - EDGE ? right : Math.max(EDGE, from.left - AWAY - width), top: inside(y - height / 2, height, innerHeight)};
  });
}
