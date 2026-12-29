import {Component, ElementRef, inject, OnDestroy, viewChild, ViewEncapsulation} from '@angular/core';
import {shareOf, SHOWN} from '../../shared/card-moves/animations';
import {MoveLook} from '../../shared/card-moves/looks';
import {glide, glow} from '../../shared/card-moves/marks';
import {GLIDE_MS} from '../../shared/card-moves/timing';
import {Move, MovingCard} from '../../shared/card-moves/moves';
import {Spot} from '../../shared/card-moves/path';
import {heardOf, heardStill} from '../../shared/card-moves/sounds';
import {MakerFilesService} from '../../shared/files/maker-files.service';
import {SoundService} from '../../shared/services/sound.service';
import {pause, SMALL_TABLE_STYLES, SmallTable} from './small-table';

const CARDS: [string, number, number, number][] = [['7♣', .13, .32, -7], ['4♦', .28, .66, 5], ['3♠', .42, .3, 8]];

/**
 * v0.56: three cards on a small table that play a step's looks, so a maker sees what a choice does without starting the
 * game. A sound the step names is heard with them, on time. Decoration: hidden from screen readers, the choices say it in
 * words. v0.61: fast, with a glow, or simply there, as the step's animation says.
 */
@Component({
  selector: 'app-look-stage',
  encapsulation: ViewEncapsulation.None,
  template: `<div #table aria-hidden="true" class="look-stage"></div>`,
  styles: SMALL_TABLE_STYLES,
})
export class LookStageComponent implements OnDestroy {
  private readonly element = viewChild.required<ElementRef<HTMLElement>>('table');
  private readonly sounds = inject(SoundService);
  private readonly maker = inject(MakerFilesService);
  private readonly table = new SmallTable(() => this.element().nativeElement);

  ngOnDestroy() {
    this.table.stop();
    this.sounds.hush();
  }

  /** `sound`: the one the step names; `animation`: how it is shown (SHOWN, 0: as the game, played the usual way here). */
  async play(look: MoveLook, sound?: string, animation: number = SHOWN.usual) {
    const {table} = this, going = table.begin(), {room} = table;
    if (!room.width) return;
    const width = Math.min(room.width * .13, room.height * .27);
    const spot = (x: number, y: number, rotate = 0): Spot => ({x: x * room.width, y: y * room.height, width, height: width * 4 / 3, rotate});
    const to = spot(.84, .5);
    table.put(to, 'look-place');
    const lying = CARDS.map(([text, x, y, turn]) => table.put(spot(x, y, turn), 'look-card', table.side(text)));
    await pause(260);
    if (!going()) return;

    const cards: MovingCard[] = CARDS.map(([, x, y, turn]) => ({from: spot(x, y, turn), to, lies: true, lands: true, offPile: false, look}));
    // (three places to one pile, so "automatic" shows the cards meeting first; each card lies open on its place)
    const moves: Move[] = cards.map((card, i) => ({from: i, to: 9, part: 0, swap: false, spread: true, ownPlaces: false, sound, animation, cards: [card]}));
    const lands = (card: MovingCard) => {
      const i = cards.indexOf(card), el = table.put(to, 'look-card', table.side(CARDS[i][0]));
      el.style.zIndex = `${i + 1}`;
      return el;
    };
    lying.forEach(el => el.style.visibility = 'hidden');
    if (sound) this.sounds.hush(true); // (played again before it was over)
    if (!shareOf(animation)) {
      const there = cards.map(lands);
      if (animation === SHOWN.glow) there.forEach(el => glow(el, width, 1));
      if (animation === SHOWN.glide) there.forEach((el, i) => glide(el, cards[i].from, to, GLIDE_MS));
      if (sound) for (const heard of heardStill(moves, () => true)) this.sounds.rehearse(sound, this.maker.files, 0, heard.sound);
      return;
    }
    await table.fly(moves, 1, card => CARDS[cards.indexOf(card)][0], lands, ways => {
      if (sound) for (const heard of heardOf(moves, ways, 1, () => true)) if (heard.named) this.sounds.rehearse(sound, this.maker.files, heard.at, heard.sound, heard.lasts);
    }, going);
  }
}
