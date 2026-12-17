/**
 * A group of players that plays as one side (teams module). Creator-made teams have positive ids.
 * The server adds a solo team (solo = true, id = the player's id) for every player in no team.
 */
export interface Team {
  id: number;
  name: string;
  solo?: boolean;
  /** v0.49: made for you (Create automatically) and not yet approved. */
  madeForYou?: boolean;
}
