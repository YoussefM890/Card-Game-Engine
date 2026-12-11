import {Injectable, inject} from '@angular/core';
import {toCanvas} from 'html-to-image';
import {MyGamesService} from "./my-games.service";

/**
 * Board updates, counted from the first deal (cards in two or more cells), at which a picture is taken:
 * 0 = the first deal has landed, then twice more as the game goes on. The end of the game always gets one.
 */
const SHOT_AT_UPDATES = [0, 6, 16];
const MAX_PICTURES = 4;
const WIDTH = 480;

/**
 * Takes pictures of the play table while a game from My games is played: when the first deal has landed, twice
 * more as the game goes on, and when it ends (at most 4). They are saved with the game and shown on its card,
 * flipping through them on hover. A new play replaces the last play's pictures. Each picture is the player's own
 * view, so other players' hidden cards stay face down.
 */
@Injectable({providedIn: 'root'})
export class GamePicturesService {
  private myGames = inject(MyGamesService);

  private entryId: string | null = null;
  /** Whether the last update showed a started game (null: none seen yet since the page loaded). */
  private wasStarted: boolean | null = null;
  /** Taking pictures of this play. Not for a game already running when the page loaded (a reload mid-game):
   *  its saved pictures stay until the next Start game / Play again. */
  private recording = false;
  /** Settled updates since the first deal (-1: not dealt yet). */
  private sinceDeal = -1;
  private endTaken = false;
  private pictures: Blob[] = [];
  /** Pictures are taken one after another: a moment that settles while one is being taken waits its turn. */
  private queue: Promise<unknown> = Promise.resolve();

  /**
   * The play screen calls this whenever the board has settled (every move has landed).
   * `started` / `ended` are the game's own flags; `cellsWithCards` how many cells hold cards now.
   */
  settled(table: HTMLElement | null, started: boolean, ended: boolean, cellsWithCards: number) {
    const entryId = this.myGames.currentEntryId;
    if (!table || !entryId) return;

    if (!started) {
      this.wasStarted = false;
      return;
    }
    if (this.wasStarted === null) {
      // The page (re)loaded into a game that was already running
      this.wasStarted = true;
      this.entryId = entryId;
      this.recording = false;
    } else if (!this.wasStarted || entryId !== this.entryId) {
      // A new play (Start game, Play again, Restart): a fresh set of pictures
      this.wasStarted = true;
      this.entryId = entryId;
      this.recording = true;
      this.sinceDeal = -1;
      this.endTaken = false;
      this.pictures = [];
    }
    if (!this.recording) return;
    // Games that deal with a button start on a table holding only the deck: count from the first real deal.
    if (this.sinceDeal >= 0 || cellsWithCards >= 2) this.sinceDeal++;

    const takeNow = ended ? !this.endTaken : SHOT_AT_UPDATES.includes(this.sinceDeal);
    if (!takeNow) return;
    if (ended) this.endTaken = true;
    this.queue = this.queue.then(() => this.take(table, entryId));
  }

  private async take(table: HTMLElement, entryId: string) {
    if (this.entryId !== entryId || this.pictures.length >= MAX_PICTURES) return;
    // A tab in the background has no layout to draw (and no idle time): the picture waits until it's shown
    await whenVisible();
    // After the browser has painted the settled board, and without holding up the next move
    await new Promise(resolve => setTimeout(() => 'requestIdleCallback' in window
      ? (window as any).requestIdleCallback(resolve, {timeout: 2000}) : resolve(undefined), 250));
    try {
      const blob = await this.capture(table);
      if (!blob || this.entryId !== entryId) return;
      this.pictures = [...this.pictures, blob].slice(0, MAX_PICTURES);
      await this.myGames.setPictures(entryId, this.pictures);
    } catch (e) {
      console.warn('Could not take a picture of the table', e);
    }
  }

  private async capture(table: HTMLElement): Promise<Blob | null> {
    const rect = table.getBoundingClientRect();
    if (rect.width < 50 || rect.height < 50) return null;
    const canvas = await toCanvas(table, {
      pixelRatio: Math.min(1, WIDTH / rect.width),
      cacheBust: false,
      skipFonts: true,
      // The end-of-game card would hide the final table; tooltips and menus would look odd; a message (toast,
      // banner, speech bubble) is of one moment and not part of how the game looks
      filter: node => !(node instanceof HTMLElement &&
        (node.classList?.contains('cdk-overlay-container') || node.classList?.contains('win-backdrop')
          || node.tagName === 'APP-GAME-MESSAGES')),
    });
    return new Promise(resolve => canvas.toBlob(resolve, 'image/webp', 0.8));
  }
}

function whenVisible(): Promise<void> {
  if (!document.hidden) return Promise.resolve();
  return new Promise(resolve => {
    const shown = () => {
      if (document.hidden) return;
      document.removeEventListener('visibilitychange', shown);
      resolve();
    };
    document.addEventListener('visibilitychange', shown);
  });
}
