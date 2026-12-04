import {Player} from "../../../create-game/namespace/classes/player";
import {RoleEnum} from "../enums/role.enum";

export class RoomParticipant {
  userId: string;
  userName: string;
  isRoomOwner: boolean;
  role: RoleEnum;
  assignedPlayer?: Player;
  /** False while their connection has dropped and the room keeps their seat (2 minutes). */
  isConnected?: boolean;
}
