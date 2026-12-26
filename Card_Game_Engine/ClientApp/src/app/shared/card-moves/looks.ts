/*
 * v0.56: how cards leave, travel and land. A maker picks them on a step ("Looks"); left alone, a move looks after
 * itself. The numbers are the ones a game keeps, the names are the engine's (Engine/Looks/MoveLooks.cs): the test
 * MoveLooksTests reads this file and compares. A new look = a number here and there, and how it is drawn (moves.ts,
 * vanish.ts).
 */
export const LEAVES = {automatic: 0, slides: 1, fades: 2, burns: 3, shatters: 4} as const;
export const TRAVELS = {automatic: 0, each: 1, picksUp: 2, shownBig: 3} as const;
export const LANDS = {automatic: 0, slides: 1, slams: 2, appears: 3} as const;

/** What a step asks for; 0 or left out: the engine's own choice. */
export interface MoveLook {
  leaves?: number | null;
  travels?: number | null;
  lands?: number | null;
}
