/** How far a pile's edge shows under its top card, in percent of the card's height (one card: nothing). */
export const pileEdge = (count: number): number => count < 2 ? 0 : Math.min(4.5, .7 + count * .085);

/** A cell's cards as the server tells them: a spread-out cell's, or a pile's top card and (v0.61) those that show through what lies on them. */
interface TableCell<C> {
  topCard?: C | null;
  cards?: C[] | null;
  under?: C[] | null;
  count?: number | null;
}

/** The cards of a cell that this player sees on the table, from the top down. */
export const cardsOnTable = <C>(cell: TableCell<C> | null | undefined): C[] => cell?.cards ?? (cell?.topCard ? [cell.topCard, ...cell.under ?? []] : []);

/** The edge of a pile as it lies there: the one of the lowest card seen, over those nobody sees. */
export const edgeOf = (cell: TableCell<unknown>): number => pileEdge((cell.count ?? 1) - (cell.under?.length ?? 0));
