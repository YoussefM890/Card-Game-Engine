import {RoomParticipant} from "./room-participant";
import {Player} from "../../../create-game/namespace/classes/player";

export class RoomState {
  roomId: string;
  participants: RoomParticipant[];
  availablePlayers: Player[];
  /** Seats a bot plays (a seat may have a person and a bot). */
  botPlayerIds?: number[];
}
