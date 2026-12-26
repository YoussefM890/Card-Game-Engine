import {Component, ElementRef, inject, OnDestroy, viewChild, ViewEncapsulation} from '@angular/core';
import {AirCard} from '../../shared/card-moves/air-card';
import {MoveLook} from '../../shared/card-moves/looks';
import {darken, impact, shake} from '../../shared/card-moves/marks';
import {darkness, Move, MovingCard, planStep, waiting} from '../../shared/card-moves/moves';
import {Spot, widestOf} from '../../shared/card-moves/path';
import {heardOf} from '../../shared/card-moves/sounds';
import {MakerFilesService} from '../../shared/files/maker-files.service';
import {SoundService} from '../../shared/services/sound.service';

const CARDS: [string, boolean, number, number, number][] = [['7♣', false, .13, .32, -7], ['4♦', true, .28, .66, 5], ['3♠', false, .42, .3, 8]];

/**
 * v0.56: three cards on a small table that play a step's looks, so a maker sees what a choice does without starting the
 * game. The moves are the game's own (shared/card-moves), only the cards are drawn simply. A sound the step names is heard
 * with them, on time. Decoration: hidden from screen readers, the choices say it in words.
 */
@Component({
  selector: 'app-look-stage',
  encapsulation: ViewEncapsulation.None,
  template: `<div #table aria-hidden="true" class="look-stage"></div>`,
  styles: `
    .look-stage {
      position: relative;
      overflow: hidden;
      width: 100%;
      height: 150px;
      border-radius: 10px;
      background: radial-gradient(120% 130% at 50% 40%, #2b4c5e, #16293a);

      .look-card, .look-side { position: absolute; }
      .look-card { inset: auto; }

      .look-side {
        inset: 0;
        display: grid;
        place-items: center;
        border-radius: 8% / 6%;
        background: #fdfaf2;
        color: #1d2233;
        font: 700 15px/1 var(--font-body);
        container-type: inline-size;

        &.red { color: #cf2440; }
        span { font-size: 38cqw; } // (a card shown big has big letters)
      }

      .look-place {
        position: absolute;
        border: 2px dashed rgba(255, 255, 255, .28);
        border-radius: 6px;
      }
    }
  `,
})
export class LookStageComponent implements OnDestroy {
  private readonly table = viewChild.required<ElementRef<HTMLElement>>('table');
  private readonly sounds = inject(SoundService);
  private readonly maker = inject(MakerFilesService);
  private run = 0;

  ngOnDestroy() {
    this.run++;
    this.sounds.hush();
  }

  /** `sound`: the one the step names. */
  async play(look: MoveLook, sound?: string) {
    const run = ++this.run, table = this.table().nativeElement;
    table.replaceChildren();
    const room = {x: 0, y: 0, width: table.clientWidth, height: table.clientHeight};
    if (!room.width) return;
    const width = Math.min(room.width * .13, room.height * .27);
    const spot = (x: number, y: number, rotate = 0): Spot => ({x: x * room.width, y: y * room.height, width, height: width * 4 / 3, rotate});
    const to = spot(.84, .5);
    this.put(table, to, 'look-place');
    const lying = CARDS.map(([, , x, y, turn], i) => this.put(table, spot(x, y, turn), 'look-card', this.side(i)));
    await pause(260);
    if (run !== this.run) return;

    const cards: MovingCard[] = CARDS.map(([, , x, y, turn]) => ({from: spot(x, y, turn), to, lies: true, lands: true, offPile: false, look}));
    // (three places to one pile, so "automatic" shows the cards meeting first; each card lies open on its place)
    const moves: Move[] = cards.map((card, i) => ({from: i, to: 9, part: 0, swap: false, spread: true, ownPlaces: false, sound, cards: [card]}));
    const plan = planStep(moves, room), waits = waiting(moves, plan);
    lying.forEach(el => el.style.visibility = 'hidden');
    if (sound) {
      this.sounds.hush(true); // (played again before it was over)
      for (const heard of heardOf(moves, plan, 1, () => true)) if (heard.named) this.sounds.rehearse(sound, this.maker.files, heard.at, heard.sound, heard.lasts);
    }
    const dark = darkness(plan.values());
    if (dark) darken(table, room, dark, 1);
    await Promise.all(cards.map(async (card, i) => {
      const way = plan.get(card)!;
      await Promise.all(way.acts.map(async (act, n) => {
        const air = new AirCard(table, act.start, widestOf(act.start, act.legs), this.side(i));
        air.waits(n ? null : waits.get(card)!);
        const plays = air.play(act, 1, way.over);
        if (act.hits !== null) {
          impact(table, to.x, to.y, to.width, act.wait + act.hits, 1);
          shake(table, 2, act.wait + act.hits, 220);
        }
        await Promise.all(plays.map(a => a.finished)).catch(() => undefined);
        if (run !== this.run) return;
        if (n === way.acts.length - 1) this.put(table, to, 'look-card', this.side(i)).style.zIndex = `${i + 1}`;
        air.remove();
      }));
    }));
  }

  private put(table: HTMLElement, at: Spot, name: string, side?: HTMLElement): HTMLElement {
    const el = document.createElement('div');
    el.className = name;
    Object.assign(el.style, {
      left: `${at.x - at.width / 2}px`, top: `${at.y - at.height / 2}px`, width: `${at.width}px`, height: `${at.height}px`, rotate: `${at.rotate}deg`,
    });
    if (side) el.append(side);
    table.append(el);
    return el;
  }

  private side(i: number): HTMLElement {
    const el = document.createElement('div'), [text, red] = CARDS[i];
    el.className = red ? 'look-side red' : 'look-side';
    const words = document.createElement('span');
    words.textContent = `${text}\uFE0E`;
    el.append(words);
    return el;
  }
}

const pause = (ms: number) => new Promise<void>(done => setTimeout(done, ms));
