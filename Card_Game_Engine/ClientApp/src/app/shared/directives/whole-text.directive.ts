import {Directive, ElementRef, inject} from '@angular/core';
import {MatTooltip} from '@angular/material/tooltip';

/** What a box holds or a text reads when its end doesn't fit in, else nothing. */
export function cutOffText(element: HTMLElement): string {
  if (element.scrollWidth <= element.clientWidth) return '';
  return ('value' in element ? String(element.value) : element.textContent ?? '').trim();
}

/**
 * v0.63: the name or description of a thing, in a box or as plain text (a folded variable). Where it is cut off, the whole of it
 * shows while the mouse rests on it; never while somebody writes in the box.
 */
@Directive({
  selector: '[appWholeText]',
  hostDirectives: [MatTooltip],
  host: {'(pointerenter)': 'show($event)', '(pointerleave)': 'hide()', '(pointerdown)': 'hide()', '(focus)': 'hide()'},
})
export class WholeTextDirective {
  private readonly element: HTMLElement = inject(ElementRef).nativeElement;
  private readonly tooltip = inject(MatTooltip);

  show(event: PointerEvent) {
    if (event.pointerType !== 'mouse' || this.element === document.activeElement) return;
    this.tooltip.message = cutOffText(this.element);
    this.tooltip.show();
  }

  hide() {
    this.tooltip.hide(0);
    // (empty, the tooltip doesn't come by itself either, as it does when the keyboard gets to what it is on)
    this.tooltip.message = '';
  }
}
