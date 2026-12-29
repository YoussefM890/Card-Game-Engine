import {cardsOnTable} from '../../shared/card-moves/pile';
import type {Spot} from '../../shared/card-moves/path';
import type {CellCards} from './classes/game';

/** The element of the card at a place (0 = top) of a spread-out cell. */
export function placedAt(cell: HTMLElement, index: number): HTMLElement | null {
  return cell.querySelector(`app-cell-cards .placed[data-index="${index}"]`);
}

/**
 * The element of the card at a place of a pile: its top one, or (v0.61) one that shows through what lies on it. Null: this player
 * doesn't see it. What only goes on being seen there until a card has glided over it (glides.ts, data-under) is none of its cards.
 */
export function pileCard(cell: HTMLElement, place: number): HTMLElement | null {
  return cell.querySelector(place === 0 ? ':scope > app-card:not([data-under])' : `:scope > .under > app-card:nth-of-type(${place})`);
}

/**
 * v0.61: at which place of a pile a card is seen that just came there: it may lie under others, seen through them or not at all
 * (-1). One this player has no name for is taken for the top one, if that is a card back.
 */
export function placeInPile(pile: CellCards | null | undefined, card: number | null): number {
  const seen = cardsOnTable(pile);
  return card ? seen.findIndex(one => one.id === card) : seen.length && !seen[0].id ? 0 : -1;
}

/** Where a card of a spread-out cell comes to rest: its place in the layout, however far it has slid. */
export function restSpot(placed: HTMLElement): Spot {
  const host = placed.parentElement!.getBoundingClientRect();
  const [left, top, width, height] = [placed.style.left, placed.style.top, placed.style.width, placed.style.height].map(parseFloat);
  return {
    x: host.left + left + width / 2, y: host.top + top + height / 2, width, height,
    rotate: Number(placed.getAttribute('data-rotate')) || 0,
  };
}

/**
 * A cell with its cards, which may reach past it, as boxes on the screen: where they lie, not where one is seen that still glides
 * there or slides to a new place (a hand that got another size, one that makes room). A card that stands raised (--lift, the ones
 * you may play) counts as high as it stands: along its own turn, as it is drawn.
 */
export function boxesOf(cell: HTMLElement): { left: number, top: number, right: number, bottom: number }[] {
  const ofPile = 'glides' in cell.dataset ? [] : Array.from(cell.querySelectorAll(':scope > app-card'), card => card.getBoundingClientRect());
  return [cell.getBoundingClientRect(), ...ofPile, ...Array.from(cell.querySelectorAll<HTMLElement>('app-cell-cards .placed'), placed => {
    const {x, y, width, height, rotate} = restSpot(placed), turn = rotate * Math.PI / 180, [cos, sin] = [Math.cos(turn), Math.sin(turn)];
    const raised = (parseFloat(getComputedStyle(placed).getPropertyValue('--lift')) || 0) / 100 * height;
    const [midX, midY] = [x - raised * sin, y + raised * cos];
    const [wide, tall] = [(width * Math.abs(cos) + height * Math.abs(sin)) / 2, (width * Math.abs(sin) + height * Math.abs(cos)) / 2];
    return {left: midX - wide, top: midY - tall, right: midX + wide, bottom: midY + tall};
  })];
}
