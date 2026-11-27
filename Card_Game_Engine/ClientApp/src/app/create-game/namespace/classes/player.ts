import {PerspectiveEnum} from "../enums/perspective.enum";

export class Player {
  id: number;
  role: string;
  description: string;
  perspective: PerspectiveEnum;
  /** The player's team; null/undefined = plays on their own. */
  teamId?: number | null;
}
