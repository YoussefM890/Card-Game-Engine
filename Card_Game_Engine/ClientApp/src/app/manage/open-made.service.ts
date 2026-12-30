import {inject, Injectable} from '@angular/core';
import {LibraryService} from '../shared/services/library.service';
import {OwnerStatsService} from '../shared/services/owner-stats.service';
import {SignalRService} from '../shared/services/signalr.service';

/** v0.62: a game somebody made goes to the owner's own table or into their builder. Such a look is not counted and not kept again. */
@Injectable({providedIn: 'root'})
export class OpenMadeService {
  private stats = inject(OwnerStatsService);
  private signalr = inject(SignalRService);
  private library = inject(LibraryService);

  async open(hash: string, play: boolean) {
    const room = this.signalr.userInfo;
    if (room && !room.isRoomOwner) throw new Error('You sit in somebody\'s room. Leave it first.');
    const game = await this.stats.madeGame(hash);
    await this.library.bringFiles(game, {all: !play, first: false}); // (the Library's; its own were never kept)
    const opened = {game, play, source: 'look' as const, remember: !play};
    if (room) this.signalr.openGameInRoom(opened); else await this.signalr.createRoomWith(opened);
  }
}
