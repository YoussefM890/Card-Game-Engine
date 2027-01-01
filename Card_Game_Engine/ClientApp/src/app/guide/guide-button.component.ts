import {Component, ElementRef, inject, input} from '@angular/core';
import {MatTooltip} from '@angular/material/tooltip';
import {GuideService} from './guide.service';

/** v0.63: the small ? beside a title: opens the guide at that part (what GuideService.show takes). */
@Component({
  selector: 'app-guide-button',
  imports: [MatTooltip],
  template: `@if (guide.offered()) { <button (click)="guide.show(part(), host)" aria-label="Show in guide" matTooltip="Show in guide" type="button">?</button> }`,
  styles: `
    :host { display: inline-flex; vertical-align: middle; }
    button {
      width: 26px; height: 26px; padding: 0; border: 1px solid var(--border-strong); border-radius: 50%;
      background: var(--surface-2); color: var(--text-muted); font: 700 14px/1 var(--font-body); cursor: pointer;
      &:hover { border-color: var(--accent); color: var(--accent); }
      &:focus-visible { outline: 3px solid var(--focus-ring); outline-offset: 2px; }
      // A finger needs more room than the drawing takes
      @media (pointer: coarse) { position: relative; &::after { content: ''; position: absolute; inset: -9px; } }
    }
  `,
})
export class GuideButtonComponent {
  readonly part = input.required<string>();
  protected readonly guide = inject(GuideService);
  protected readonly host: HTMLElement = inject(ElementRef).nativeElement;
}
