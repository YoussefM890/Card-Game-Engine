import {AfterViewInit, ChangeDetectionStrategy, Component, ElementRef, inject, input, NgZone, OnDestroy, output} from '@angular/core';
import {ThemeService} from '../../shared/services/theme.service';
import {Ending, playEnding} from './ending';

/**
 * v0.59: the whole screen at the end of a game, right behind the end card, its next neighbor (put there only for those who
 * saw the game end).
 */
@Component({
  selector: 'app-ending',
  template: '',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {'aria-hidden': 'true'},
  styles: `:host { position: fixed; inset: 0; overflow: hidden; pointer-events: none; }`,
})
export class EndingComponent implements AfterViewInit, OnDestroy {
  readonly kind = input.required<Ending>();
  /** It is over: every piece went away. */
  readonly over = output();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly theme = inject(ThemeService);
  private readonly zone = inject(NgZone);
  private stop?: () => void;

  ngAfterViewInit() {
    // With less motion only the light, which doesn't move
    const kind = this.theme.still ? 'calm' : this.kind();
    const card = this.host.nextElementSibling?.getBoundingClientRect() ?? null;
    this.zone.runOutsideAngular(() => this.stop = playEnding(kind, this.host, card, () => this.zone.run(() => this.over.emit())));
  }

  ngOnDestroy() {
    this.stop?.();
  }
}
