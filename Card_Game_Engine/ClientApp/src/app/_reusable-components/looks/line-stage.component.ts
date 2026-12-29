import {Component, ElementRef, inject, OnDestroy, viewChild, ViewEncapsulation} from '@angular/core';
import {shareOf, SHOWN} from '../../shared/card-moves/animations';
import {demoOf, demoSpot, shownAs, waitOf} from '../../shared/card-moves/line-demo';
import {glide, glow} from '../../shared/card-moves/marks';
import {Move, MovingCard, weaveWays} from '../../shared/card-moves/moves';
import {AirCard} from '../../shared/card-moves/air-card';
import {heardOf, heardStill, weaveTicks} from '../../shared/card-moves/sounds';
import {GLIDE_MS, MOVE_MS} from '../../shared/card-moves/timing';
import {drawValuesOn} from '../../shared/card-values/card-values';
import {ShownValue} from '../../shared/card-values/model';
import {readyShow} from '../../shared/card-values/settings';
import {MakerFilesService} from '../../shared/files/maker-files.service';
import {CARD_MOMENTS, CardMoment, findSound, isAppSound, SoundEvent, SoundService} from '../../shared/services/sound.service';
import {pause, SMALL_TABLE_STYLES, SmallTable} from './small-table';

const TEXTS = ['7♣', '9♦', 'K♠', '2♣', '7♥', 'J♠', '5♣', '3♦'];
/** Put in order: where each of these lay before. */
const SORTED: [string, number][] = [['3♣', 2], ['5♦', 0], ['8♠', 3], ['K♥', 1]];
/** Before anything happens one sees how it lies. */
const REST_MS = 450;

/** What the game says about a line. */
export interface LinePlay {
  line: string;
  /** One of the line's choices, null: the app's way. */
  choice: string | null;
  /** The game's own sounds (its look). */
  sounds?: Record<string, string> | null;
  /** The speed of all cards as a time multiplier. */
  slower: number;
}

/**
 * v0.61: the small table of Animations & sounds: it plays one thing the cards do, as this game shows it and as it is heard at
 * its table, with the game's own moves and times. Hidden from screen readers: the page says in words what it shows.
 */
@Component({
  selector: 'app-line-stage',
  encapsulation: ViewEncapsulation.None,
  template: `<div #table aria-hidden="true" class="look-stage line-stage" data-values-over></div>`,
  styles: [SMALL_TABLE_STYLES, `.look-stage.line-stage { height: 140px; }`],
})
export class LineStageComponent implements OnDestroy {
  private readonly element = viewChild.required<ElementRef<HTMLElement>>('table');
  private readonly service = inject(SoundService);
  private readonly maker = inject(MakerFilesService);
  private readonly table = new SmallTable(() => this.element().nativeElement);

  ngOnDestroy() {
    this.table.stop();
    this.service.hush(true);
  }

  /** `heard`: with its sounds (off when nobody asked to hear anything yet); `moves`: off, it only shows how the cards lie. */
  async play({line, choice, sounds, slower}: LinePlay, heard = true, moves = true) {
    const {table} = this, going = table.begin(), {room} = table;
    if (!room.width) return;
    this.service.hush(true);
    const share = shareOf(shownAs(choice)), place = (x: number, y = 70) => demoSpot(room, x, y), wait = waitOf(line, choice).ms * slower;
    const has = (name: string) => !!sounds?.[name] || !(name in CARD_MOMENTS) && (isAppSound(name) ? !this.service.isSilent(name) : !!findSound(this.maker.files, name));
    const hear = (event: SoundEvent | CardMoment, at = 0, more: { named?: string, lasts?: number, times?: number[] } = {}) => {
      if (heard) this.service.rehearseEvent(event, at, {...more, sounds, files: this.maker.files});
    };
    // What lies there at first is seen while the sounds get ready, so everything is heard on time
    const ready = !moves ? new Promise<never>(() => undefined) : Promise.all([heard ? Promise.race([this.service.ready(Object.values(sounds ?? {}), this.maker.files), pause(1500)]) : null, pause(REST_MS)]);

    const demo = demoOf(line, choice, room, sounds);
    if (demo) {
      const cards = demo.steps.flat().flatMap(move => move.cards), text = (card: MovingCard) => line === 'card.value' || line === 'card.swap' && cards.indexOf(card) ? 'Q♦' : line === 'card.gather' ? '7♣' : TEXTS[cards.indexOf(card)];
      demo.places.forEach(at => table.put(at, 'look-place'));
      const lie = (card: MovingCard, at = card.from, up = card.lies) => table.put(at, 'look-card', table.side(up ? text(card) : null));
      // (the first card of a deal lies on top, the last one of a stack that moves)
      const lying = new Map((line === 'card.deal' ? [...cards].reverse() : cards).map(card => [card, lie(card)]));
      const health = line === 'card.value' ? this.health(place(54), choice) : null;
      await ready;
      if (!going()) return;
      if (health) {
        health(slower);
        if (sounds?.['card.value']) hear('card.value');
        await pause(wait);
        if (!going()) return;
      }
      for (const step of demo.steps) {
        await this.step(step, lying, card => lie(card, card.to, card.lands), text, slower, demo.places.length - 1, has, (event, at, more) => health ? undefined : hear(event, at, more), going);
        if (!going()) return;
      }
      return;
    }

    if (line === 'card.shuffle') {
      const pile = table.put(place(140), 'look-card', table.side(null)), ways = weaveWays(place(140), 8, room);
      await ready;
      if (!going()) return;
      if (!share) return hear('card.shuffle');
      hear('card.shuffle', 0, {times: weaveTicks(ways, slower * share)});
      pile.style.visibility = 'hidden';
      await Promise.all(ways.flatMap(way => {
        const air = new AirCard(table.el, way.acts[0].start, 0, table.side(null), null, way.over === 0 || way.over === ways.length - 1);
        air.waits(way.over);
        return air.play(way.acts[0], slower * share, way.over).map(run => run.finished);
      })).catch(() => undefined);
      if (!going()) return;
      table.el.replaceChildren(pile);
      pile.style.visibility = '';
      return;
    }
    if (line === 'card.turn') {
      const at = place(140), card = table.put(at, 'look-card', table.side(null));
      await ready;
      if (!going()) return;
      hear(has('card.turn') ? 'card.turn' : 'card.slide');
      card.replaceChildren(table.side('7♣'));
      if (!share) return;
      card.style.visibility = 'hidden';
      const air = new AirCard(table.el, at, 0, table.side(null), table.side('7♣'));
      await Promise.all(air.turnOver(0, MOVE_MS.flip * slower * share).map(run => run.finished)).catch(() => undefined);
      if (!going()) return;
      card.style.visibility = '';
      air.remove();
      return;
    }
    if (line === 'card.sort') {
      const at = (i: number) => place(70 + i * 47), cards = SORTED.map(([text, was]) => table.put(at(was), 'look-card', table.side(text)));
      await ready;
      if (!going()) return;
      if (sounds?.['card.sort']) hear('card.sort');
      cards.forEach((card, i) => {
        const [from, to] = [at(SORTED[i][1]), at(i)];
        card.style.left = `${to.x - to.width / 2}px`;
        // (as the cards of a cell do: cell-cards)
        if (share) card.animate([{transform: `translateX(${from.x - to.x}px)`}, {transform: 'none'}], {duration: MOVE_MS.sort * slower * share, easing: 'ease'});
      });
    }
  }

  /** One step of the cards that move; those that take no time are simply there. */
  private async step(moves: Move[], lying: Map<MovingCard, HTMLElement>, lands: (card: MovingCard) => HTMLElement, text: (card: MovingCard) => string, slower: number, places: number,
                     has: (name: string) => boolean, hear: (event: SoundEvent | CardMoment, at: number, more?: { named?: string, lasts?: number }) => void, going: () => boolean) {
    const cards = moves.flatMap(move => move.cards), {animation} = moves[0];
    cards.forEach(card => lying.get(card)!.remove());
    if (!shareOf(animation)) {
      const there = cards.map(lands);
      if (animation === SHOWN.glow) there.forEach((el, i) => glow(el, cards[i].to.width, slower));
      if (animation === SHOWN.glide) there.forEach((el, i) => glide(el, cards[i].from, cards[i].to, GLIDE_MS * slower * places));
      return heardStill(moves, has).forEach(({sound, named}) => hear(sound, 0, {named}));
    }
    await this.table.fly(moves, slower, text, lands,
      ways => heardOf(moves, ways, slower, has).forEach(({sound, at, lasts, named}) => hear(sound, at, {lasts, named})), going);
  }

  /** A card with a number on it; what is given takes the number down. */
  private health(at: ReturnType<typeof demoSpot>, choice: string | null) {
    const show = readyShow({show: {id: 1, value: '', look: 'badge'}, name: 'Health', animation: choice});
    const value = (number: number): ShownValue => ({id: 1, number, text: null, normal: 8, full: 8});
    const values = drawValuesOn(this.table.put(at, 'look-card', this.table.side('7♣')), [show], [value(8)], at.width);
    return (slower: number) => values.play([show], [value(5)], slower);
  }
}
