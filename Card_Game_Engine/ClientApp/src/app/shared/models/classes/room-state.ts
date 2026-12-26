import {RoomParticipant} from "./room-participant";
import {Player} from "../../../create-game/namespace/classes/player";

export class RoomState {
  roomId: string;
  participants: RoomParticipant[];
  availablePlayers: Player[];
  /** Seats a bot plays (a seat may have a person and a bot). */
  botPlayerIds?: number[];
  /** v0.58: how well each of those bots plays, by seat ("Medium"). */
  botLevels?: Record<number, string>;
  /** v0.58: the seats of players who left during the game, kept for them (byBot: a bot plays on). */
  keptSeats?: { playerId: number, name: string, byBot: boolean }[];
  /** v0.58: people who join choose their own seat, also one a bot plays. */
  seatsOpen?: boolean;
}
