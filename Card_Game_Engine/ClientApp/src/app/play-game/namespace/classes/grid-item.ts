import {Card} from "./card";

export class GridItem {
  id: number
  topCard?: Card
  label?: string | null
  /** The game doesn't use this cell: it is left blank. */
  unused?: boolean
}
