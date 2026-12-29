/**
 * Picking for player actions (v0.38), as the server tells one player's board (the backend PickingView). The
 * server is the only judge: the board draws this and reports clicks, it never works anything out itself.
 */

/** A card on the board: its cell and its place there (0 = the top card). Works for face-down cards too. */
export interface CardRef {
  cell: number;
  index: number;
}

/** An action the player can start by clicking (startsWith 1) or double clicking (2) one of these cards. */
export interface PickStart {
  actionId: number;
  name: string;
  startsWith: number;
  /** Whether those cards glow. */
  glow: boolean;
  cards: CardRef[];
  /** v0.61: or a click on one of these cells: an empty one, the room beside its cards, a card there that starts nothing itself. */
  cells: number[];
}

/** A picked card (or the picked cell: index -1), `order` = 1, 2, 3... across the action, `pick` = which pick. */
export interface PickedRef {
  cell: number;
  index: number;
  order: number;
  pick: number;
}

export interface QuickAction {
  actionId: number;
  name: string;
}

export interface PickingView {
  /** Nothing is being picked: the actions this player can start, each with the cards that start it. */
  starts: PickStart[];
  /** The action being picked for (null: nothing is being picked). */
  actionId: number | null;
  actionName: string | null;
  picked: PickedRef[];
  /** What can be picked next (only for picks that show it). */
  canPick: CardRef[];
  canPickCells: number[];
  prompt: string | null;
  /** v0.56: the card just tapped that can't be picked now: it shakes (prompt says why). */
  refused?: CardRef | null;
  /** The action is ready: show its confirm button. */
  canConfirm: boolean;
  /** One card is picked and it could start these too (double-click actions): show them as buttons. */
  quick: QuickAction[];
}
