import {computed, inject, Injectable, signal} from '@angular/core';
import {toSignal} from '@angular/core/rxjs-interop';
import {NavigationEnd, Router} from '@angular/router';
import {filter, map} from 'rxjs';
import {SignalRService} from '../shared/services/signalr.service';

const KEY = 'cge.sams-room';

/**
 * v0.63: where Sam is: on the builder and the table of every room to practise in, and of the one real room where the player makes a game
 * of his own (the last chapter). On any other page, and while there is no room, he isn't there and holds nothing back.
 */
@Injectable({providedIn: 'root'})
export class SamsRoomService {
  private readonly room = inject(SignalRService);
  private readonly info = toSignal(this.room.userInfo$);
  private readonly router = inject(Router);
  private readonly url = toSignal(this.router.events.pipe(filter(it => it instanceof NavigationEnd), map(() => this.router.url)), {initialValue: this.router.url});
  private readonly own = signal(sessionStorage.getItem(KEY));

  readonly here = computed(() => {
    const room = this.info()?.roomId;
    return !!room && /^\/(create|play)\b/.test(this.url()) && (this.room.practice() || this.own() === room);
  });

  /** He comes along into this room (null: into none). Kept for the tab, so he is still there after a reload. */
  comesTo(room: string | null) {
    if (room) sessionStorage.setItem(KEY, room); else sessionStorage.removeItem(KEY);
    this.own.set(room);
  }
}
