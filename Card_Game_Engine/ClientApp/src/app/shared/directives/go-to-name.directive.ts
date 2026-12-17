import {Directive, ElementRef, NgZone, OnDestroy, OnInit, inject, input} from '@angular/core';
import {NameUsesService} from "../services/name-uses.service";
import {NamedThing} from "../services/game-variants.service";

/**
 * A box that shows a name picked from a list (v0.48): a middle click or a Ctrl/Cmd+click on it goes to where that
 * name is defined, as the box's ↗ button does, instead of opening the list. A middle click never starts the
 * browser's scrolling circle over it, whether or not it names something. Back returns here.
 */
@Directive({selector: '[appGoToName]'})
export class GoToNameDirective implements OnInit, OnDestroy {
  /** What the box names now; nothing: clicks behave as usual. */
  readonly appGoToName = input<NamedThing | null | undefined>(undefined);

  private host: HTMLElement = inject(ElementRef).nativeElement;
  private uses = inject(NameUsesService);
  private zone = inject(NgZone);

  private readonly onMouseDown = (event: MouseEvent) => {
    if (event.button === 1) {
      event.preventDefault(); // no scrolling circle
      if (this.appGoToName()?.at) event.stopPropagation();
    } else if (this.wantsGo(event)) {
      event.preventDefault();
      event.stopPropagation();
    }
  };

  private readonly onClick = (event: MouseEvent) => {
    if (!this.wantsGo(event)) return;
    event.preventDefault();
    event.stopPropagation();
    this.go();
  };

  private readonly onAuxClick = (event: MouseEvent) => {
    if (event.button !== 1) return;
    event.preventDefault();
    if (!this.appGoToName()?.at) return;
    event.stopPropagation();
    this.go();
  };

  ngOnInit() {
    // Capture: the list must not open on the click that goes
    this.zone.runOutsideAngular(() => {
      this.host.addEventListener('mousedown', this.onMouseDown, true);
      this.host.addEventListener('click', this.onClick, true);
      this.host.addEventListener('auxclick', this.onAuxClick, true);
    });
  }

  ngOnDestroy() {
    this.host.removeEventListener('mousedown', this.onMouseDown, true);
    this.host.removeEventListener('click', this.onClick, true);
    this.host.removeEventListener('auxclick', this.onAuxClick, true);
  }

  private wantsGo(event: MouseEvent): boolean {
    return event.button === 0 && (event.ctrlKey || event.metaKey) && !!this.appGoToName()?.at;
  }

  private go() {
    const thing = this.appGoToName();
    if (!thing) return;
    const from = this.host.closest('[data-focus]')?.getAttribute('data-focus') ?? undefined;
    this.zone.run(() => this.uses.goToDefinition(thing, from?.startsWith('/') ? from : undefined));
  }
}
