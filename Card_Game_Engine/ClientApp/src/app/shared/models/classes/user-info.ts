import {RoleEnum} from "../enums/role.enum";

export class UserInfo {
  roomId: string;
  role: RoleEnum;
  isRoomOwner: boolean;
  name?: string;
  /** The room already has a game: a returning host goes to the table, not the builder. */
  hasGame?: boolean;
}
