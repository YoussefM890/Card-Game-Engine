import {computed, effect, inject, Injectable} from '@angular/core';
import {toSignal} from '@angular/core/rxjs-interop';
import {SignalRService} from '../shared/services/signalr.service';
import {SamsRoomService} from './sams-room.service';
import {isTold, numberOfHis} from './told';
import {TutorialService} from './tutorial.service';

/** Not more often than this (ms). What comes in between waits, and only the last of it is sent. */
const EVERY = 2000;

/**
 * v0.63: tells the server how far he is in the chapter, so the owner sees who learns and where somebody is stuck (Services/Stats/Learners.cs).
 * It only looks at where he is: when nothing can be sent, nothing happens, and after a lost connection the next word says it all again.
 */
@Injectable({providedIn: 'root'})
export class ProgressService {
  private readonly room = inject(SignalRService);
  private readonly tutorial = inject(TutorialService);
  private readonly samsRoom = inject(SamsRoomService);
  private readonly connection = toSignal(this.room.connectionState$);
  private readonly info = toSignal(this.room.userInfo$);

  /** Null: he is in no chapter. Undefined: one is just beginning, in a moment there is more to say. */
  private readonly report = computed(() => {
    const lesson = this.tutorial.lesson();
    if (!lesson || !this.samsRoom.here()) return null;
    if (!lesson.steps) return undefined;
    const where = {chapter: lesson.chapter, step: lesson.at + 1, steps: lesson.steps.length}, finished = [...this.tutorial.finished()];
    this.info(); // (he can have another name now)
    const id = isTold() ? numberOfHis() : null;
    return id ? {...where, id, name: this.room.playerName, finished} : where;
  }, {equal: (a, b) => JSON.stringify(a) === JSON.stringify(b)});

  private sentAt = 0;
  /** The server knows him to be in a chapter. */
  private said = false;
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    effect(() => {
      const report = this.report();
      if (this.connection() !== 'connected' || report === undefined) return;
      clearTimeout(this.timer);
      this.timer = setTimeout(() => this.say(report), Math.max(0, this.sentAt + EVERY - Date.now()));
    });
  }

  private say(report: object | null) {
    if (!report && !this.said) return;
    [this.sentAt, this.said] = [Date.now(), !!report];
    void this.room.tell('Learns', report);
  }
}
