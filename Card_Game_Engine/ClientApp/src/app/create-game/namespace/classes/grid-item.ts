import {VisibilityEnum} from "../enums/visibility.enum";

export class GridItem {
  id: number;
  visibility: VisibilityEnum;
  visibleTo: number[];
  /** Teams whose members see this cell (Specific visibility). */
  visibleToTeams?: number[];
  /** A short name shown on the cell, e.g. "Draw pile". */
  label?: string | null;
}
