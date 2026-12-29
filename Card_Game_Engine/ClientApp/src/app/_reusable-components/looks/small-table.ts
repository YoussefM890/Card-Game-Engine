import {AirCard} from '../../shared/card-moves/air-card';
import {darken, impact, shake} from '../../shared/card-moves/marks';
import {darkness, Move, MovingCard, planStep, Room, waiting, Way} from '../../shared/card-moves/moves';
import {Spot, widestOf} from '../../shared/card-moves/path';

/** How the small tables of the builder look (used by each of their components, with ViewEncapsulation.None). */
export const SMALL_TABLE_STYLES = `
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
      &.back { box-sizing: border-box; border: 3px solid #fdfaf2; background: #7b2036; }
      span { font-size: 38cqw; }
    }

    .look-place {
      position: absolute;
      border: 2px dashed rgba(255, 255, 255, .28);
      border-radius: 6px;
    }
  }
`;

/**
 * A small table a maker sees a look or an animation on, without starting the game: the moves are the game's own
 * (shared/card-moves), only the cards are drawn simply. What a card shows is its text ("7♣", "4♦" in red), or null: its back.
 */
export class SmallTable {
  private run = 0;

  constructor(private readonly element: () => HTMLElement) {
  }

  get el(): HTMLElement {
    return this.element();
  }

  get room(): Room {
    return {x: 0, y: 0, width: this.el.clientWidth, height: this.el.clientHeight};
  }

  /** Clears the table for something new; what is given says whether that is still what plays. */
  begin(): () => boolean {
    const run = ++this.run;
    this.el.replaceChildren();
    return () => run === this.run;
  }

  stop() {
    this.run++;
  }

  put(at: Spot, name: string, side?: HTMLElement): HTMLElement {
    const el = document.createElement('div');
    el.className = name;
    Object.assign(el.style, {
      left: `${at.x - at.width / 2}px`, top: `${at.y - at.height / 2}px`, width: `${at.width}px`, height: `${at.height}px`, rotate: `${at.rotate}deg`,
    });
    if (side) el.append(side);
    this.el.append(el);
    return el;
  }

  side(text: string | null): HTMLElement {
    const el = document.createElement('div');
    el.className = text === null ? 'look-side back' : /[♦♥]/.test(text) ? 'look-side red' : 'look-side';
    if (text === null) return el;
    const words = document.createElement('span');
    words.textContent = `${text}\uFE0E`;
    el.append(words);
    return el;
  }

  /**
   * One step's moves fly. `text`: what each card shows (its back where it lies or lands face down); `lands`: it lies there
   * now; `planned`: every card's way is known, nothing has begun yet (the sounds are asked for here).
   */
  async fly(moves: Move[], slower: number, text: (card: MovingCard) => string, lands: (card: MovingCard) => void, planned: (ways: Map<MovingCard, Way>) => void, going: () => boolean) {
    const {el, room} = this, ways = planStep(moves, room), waits = waiting(moves, ways), dark = darkness(ways.values());
    if (dark) darken(el, room, dark, slower);
    planned(ways);
    await Promise.all(moves.flatMap(move => move.cards).map(async card => {
      const way = ways.get(card)!, side = (up: boolean) => this.side(up ? text(card) : null);
      await Promise.all(way.acts.map(async (act, n) => {
        const air = new AirCard(el, act.start, widestOf(act.start, act.legs), side(card.lies), card.lies === card.lands ? null : side(card.lands));
        air.waits(n ? null : waits.get(card)!);
        const plays = air.play(act, slower, way.over);
        if (act.hits !== null) {
          const at = (act.wait + act.hits) * slower;
          impact(el, card.to.x, card.to.y, card.to.width, at, slower);
          shake(el, 2, at, 220);
        }
        await Promise.all(plays.map(a => a.finished)).catch(() => undefined);
        if (!going()) return;
        if (n === way.acts.length - 1) lands(card);
        air.remove();
      }));
    }));
  }
}

export const pause = (ms: number) => new Promise<void>(done => setTimeout(done, ms));
