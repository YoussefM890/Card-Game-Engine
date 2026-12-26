import {ShownValue} from "../../../shared/card-values/model";
import {SuitEnum} from "../../../create-game/namespace/enums/suit.enum";

export class Card {
  id: number
  /** The card's Rank and Suit: option ids of the game's card variables (1-14 and 1-5 are the standard ones). */
  value: number
  suit: SuitEnum | number
  name: string
  isFaceUp: boolean
  /** The card's picture: "std:value:suit", "pic:id" or "" (shows its name). See card-visuals. */
  face?: string | null
  /** v0.57: what is behind what the card shows, when it has its own (null: as the game says). */
  behind?: string | null
  /** v0.57: whether its name is written on it, when it has its own choice (null: as the game says). */
  showName?: boolean | null
  /** What pointing at the card lists: one "Name: value" per line. */
  info?: string | null
  /** v0.55: the values drawn on the card, for whoever sees its face. */
  shows?: ShownValue[] | null
  /** Only here, never sent: what a face-down card is called on this screen, to keep its element (nameBacks). */
  back?: string
}
