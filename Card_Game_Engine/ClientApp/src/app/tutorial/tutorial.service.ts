import {inject, Injectable, signal} from '@angular/core';
import {HandedOutService} from '../shared/places/handed-out.service';
import {GameVariantsService} from '../shared/services/game-variants.service';
import {SignalRService} from '../shared/services/signalr.service';
import {CHAPTERS} from './chapters';
import {finishedIn, Lesson, lessonIn} from './kept';
import {keepsTrying} from './keeps-trying';
import {SamsRoomService} from './sams-room.service';
import {givenAt} from './walk';

const DONE_KEY = 'cge.tutorial', LESSON_KEY = 'cge.lesson', LOOK_KEY = 'cge.tutorial-look';

const file = (name: string): Promise<any> => keepsTrying(() => fetch(`assets/tutorial/${name}.json`).then(r => {
  if (!r.ok) throw new Error(`${name}: ${r.status}`);
  return r.json();
}));

/** v0.63: starts the chapters of the tutorial and keeps how far the player came (in this browser). */
@Injectable({providedIn: 'root'})
export class TutorialService {
  private readonly room = inject(SignalRService);
  private readonly handedOut = inject(HandedOutService);
  private readonly variants = inject(GameVariantsService);
  private readonly samsRoom = inject(SamsRoomService);

  /** The chapters that are finished, by key. */
  readonly finished = signal<ReadonlySet<string>>(new Set(finishedIn(localStorage.getItem(DONE_KEY))));
  /** The chapter that is played now, and where the player is in it. */
  readonly lesson = signal(lessonIn(sessionStorage.getItem(LESSON_KEY)));
  /** What Sam said since the page was opened: a line that comes again is there at once. */
  readonly heard = new Set<string>();
  /** Counts the chapters begun, so one that is begun again starts afresh. */
  readonly begun = signal(0);

  constructor() {
    // (what was kept as a number goes by key from now on)
    if (this.finished().size) this.keepFinished();
  }

  /** The game a chapter ends with, made by us (the first chapter starts from one that is nearly empty), in the look the player gave it. */
  async readyGame(chapter: number): Promise<any> {
    const game = await file(chapter ? 'chapter-' + chapter : 'start'), look = game.appearance && localStorage.getItem(LOOK_KEY);
    return look ? {...game, appearance: JSON.parse(look)} : game;
  }

  /** ... as this variant of it is played. */
  async readyWay(chapter: number, variant = ''): Promise<any> {
    const game = await this.readyGame(chapter);
    return variant ? {...await this.variants.gameOf(game, variant), variants: game.variants, baseName: game.baseName} : game;
  }

  /**
   * Opens a chapter with our ready game: in a room of its own, or in the one of the chapter before. The player's own game gets a real room.
   * `anew`: he was in the middle of it, and it has changed since.
   */
  async start(chapter: string, anew = false): Promise<void> {
    const before = CHAPTERS.findIndex(it => it.key === chapter);
    const [game, {chapterOf, LESSONS, FROM_START}] = await Promise.all([this.readyGame(before), keepsTrying(() => import('./chapters/index'))]);
    if (chapterOf(chapter)!.own) return this.startOwn(chapter, game);
    this.samsRoom.comesTo(null);
    this.handedOut.set(givenAt(LESSONS, chapter, 0, FROM_START));
    this.keep({chapter, at: 0, ...anew ? {anew} : {}});
    this.begun.update(n => n + 1);
    const roomGame = {game, play: false, remember: false, practice: true};
    if (this.room.practice() && this.room.userInfo?.roomId) this.room.openGameInRoom(roomGame);
    else await this.room.createRoomWith(roomGame);
  }

  private async startOwn(chapter: string, game: any): Promise<void> {
    const {asOwn} = await keepsTrying(() => import('./chapters/own'));
    await this.room.createRoomWith({game: asOwn(game), play: false, source: 'built'});
    // (no room now: the server says why, and he can press once more)
    if (this.room.practice() || !this.room.userInfo?.roomId) throw new Error('no room for his own game');
    this.handedOut.set(null);
    this.keep({chapter, at: 0});
    this.samsRoom.comesTo(this.room.userInfo.roomId);
    this.begun.update(n => n + 1);
  }

  keep(lesson: Lesson | null) {
    // (a game of his own can have pictures, and be too big for the tab: then only where he is)
    if (!lesson) sessionStorage.removeItem(LESSON_KEY);
    else try { sessionStorage.setItem(LESSON_KEY, JSON.stringify(lesson)); } catch { sessionStorage.setItem(LESSON_KEY, JSON.stringify({chapter: lesson.chapter, at: lesson.at, steps: lesson.steps, most: lesson.most, answered: lesson.answered})); }
    this.lesson.set(lesson);
  }

  /** Back to the real app: all of it is there. */
  stop() {
    this.keep(null);
    this.samsRoom.comesTo(null);
    this.handedOut.set(null);
  }

  /** `look`: what he made of the table stays in the chapters after it (they start with a game of ours). */
  finish(chapter: string, look?: any) {
    if (Object.values(look ?? {}).some(Boolean)) localStorage.setItem(LOOK_KEY, JSON.stringify(look));
    // (and those he finished in another tab meanwhile)
    this.finished.update(done => new Set([...finishedIn(localStorage.getItem(DONE_KEY)), ...done, chapter]));
    this.keepFinished();
  }

  private keepFinished() {
    try { localStorage.setItem(DONE_KEY, JSON.stringify([...this.finished()])); } catch { /* no room in this browser: known until the page is closed */ }
  }
}
