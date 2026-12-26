import {Component, ElementRef, OnDestroy, computed, inject, input, viewChild} from '@angular/core';
import {EFFECT_COLORS, EffectName} from '../../shared/effects/library';
import {Place, playEffect, Stage} from '../../shared/effects/effects';
import {MakerEffectsService} from '../../shared/effects/maker-effects.service';
import {Ends, SLOWER} from '../../shared/effects/timing';
import {isColor} from '../../shared/table-look/table-look';
import {CardComponent} from '../card/card.component';

/** What is tried on the small table. */
export interface TriedEffect {
  kind: EffectName;
  color?: string | null;
  ends?: Ends | null;
  /** The words over each target. */
  text?: string | null;
  speed?: string | null;
}

interface Spot {
  x: number;
  y: number;
  from?: boolean;
}

/** Where the cards lie for each effect: the one it comes from, and those it goes to. */
const SPOTS: Partial<Record<EffectName, Spot[]>> = {
  hit: [{x: .5, y: .54}],
  area: [{x: .24, y: .54}, {x: .5, y: .54}, {x: .76, y: .54}],
  heal: [{x: .34, y: .54}, {x: .66, y: .54}],
  arrow: [{x: .16, y: .6, from: true}, {x: .58, y: .5}, {x: .86, y: .5}],
  pulse: [{x: .5, y: .54}],
  screen_shake: [{x: .24, y: .54}, {x: .5, y: .54}, {x: .76, y: .54}],
  in_front: [{x: .2, y: .6}, {x: .8, y: .6}],
};
const TWO: Spot[] = [{x: .2, y: .6, from: true}, {x: .78, y: .5}];

/**
 * v0.59: a few of the game's own cards on a small table that play an effect, so a maker sees it without starting the game.
 * The effects are the game's own (shared/effects). Decoration: hidden from screen readers, the words beside it say it.
 */
@Component({
  selector: 'app-effect-stage',
  imports: [CardComponent],
  template: `
    <div #table aria-hidden="true" class="table">
      <div #screen class="screen">
        @for (spot of spots(); track $index) {
          <span #lying [style.left.%]="spot.x * 100" [style.top.%]="spot.y * 100" class="spot"><app-card [card]="cards()[$index]"></app-card></span>
        }
      </div>
      <div #air class="air"></div>
    </div>`,
  styles: `
    :host { display: block; }
    .table { position: relative; overflow: hidden; width: 100%; height: var(--stage-height, 150px); border-radius: 10px; background: radial-gradient(120% 130% at 50% 40%, #2b4c5e, #16293a); container-type: size; }
    .screen, .air { position: absolute; inset: 0; pointer-events: none; }
    .spot { position: absolute; width: min(24cqw, 44cqh); height: calc(min(24cqw, 44cqh) * 4 / 3); margin: calc(min(24cqw, 44cqh) * -2 / 3) 0 0 calc(min(24cqw, 44cqh) * -.5); }
    .spot app-card { width: 100%; height: 100%; }
  `,
})
export class EffectStageComponent implements OnDestroy {
  private readonly maker = inject(MakerEffectsService);
  readonly kind = input.required<EffectName>();
  readonly spots = computed(() => SPOTS[this.kind()] ?? TWO);
  readonly cards = computed(() => this.maker.cards(this.spots().length));

  private readonly table = viewChild.required<ElementRef<HTMLElement>>('table');
  private readonly screen = viewChild.required<ElementRef<HTMLElement>>('screen');
  private readonly air = viewChild.required<ElementRef<HTMLElement>>('air');
  private runs: Animation[] = [];

  ngOnDestroy() {
    this.stop();
  }

  private stop() {
    this.runs.forEach(run => run.cancel());
    this.runs = [];
    this.air().nativeElement.replaceChildren();
  }

  /** Plays it once; resolves when all of it is over. */
  async play(tried: TriedEffect): Promise<void> {
    this.stop();
    const room = this.table().nativeElement, cards = Array.from(this.screen().nativeElement.children) as HTMLElement[];
    if (!room.clientWidth || cards.length !== this.spots().length) return;
    const place = (el: HTMLElement): Place => ({x: el.offsetLeft + el.offsetWidth / 2, y: el.offsetTop + el.offsetHeight / 2, width: el.offsetWidth, height: el.offsetHeight, el});
    const from = this.spots().findIndex(spot => spot.from), targets = cards.filter((_, i) => i !== from).map(place);
    const stage: Stage = {
      layer: this.air().nativeElement, screen: this.screen().nativeElement, room: {width: room.clientWidth, height: room.clientHeight},
      take: ({el}) => el ? {el, back: () => el.style.zIndex = ''} : null,
    };
    const {runs} = playEffect(tried.kind, stage, from < 0 ? null : place(cards[from]), tried.kind === 'in_front' ? targets.slice(0, 1) : targets, {
      color: isColor(tried.color ?? '') ? tried.color! : EFFECT_COLORS[tried.kind], ends: tried.ends ?? 'hits', slower: SLOWER[tried.speed ?? 'normal'] ?? 1, texts: targets.map(() => tried.text),
    });
    this.runs = runs;
    await Promise.all(runs.map(run => run.finished)).catch(() => undefined);
  }
}
