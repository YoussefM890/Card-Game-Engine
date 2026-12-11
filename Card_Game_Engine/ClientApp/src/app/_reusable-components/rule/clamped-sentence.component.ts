import {afterNextRender, afterRenderEffect, Component, DestroyRef, ElementRef, inject, input, signal, viewChild} from '@angular/core';
import {FormulaTextComponent} from '../../shared/components/formula-text/formula-text.component';

/**
 * A step's sentence (or a formula) that shows at most three lines, with "Show all" when there is more: a formula of
 * thousands of characters would otherwise push the step's controls out of sight.
 */
@Component({
  selector: 'app-clamped-sentence',
  imports: [FormulaTextComponent],
  template: `
    <div #box [class.clamped]="!open() && tooLong()" class="box"><app-formula-text [text]="text()"></app-formula-text></div>
    @if (tooLong()) {
      <button (click)="open.set(!open())" [attr.aria-expanded]="open()" class="more" type="button">
        {{ open() ? 'Show less' : 'Show all' }}
      </button>
    }
  `,
  styles: `
    :host {
      display: block;
      min-width: 0;
    }

    .clamped {
      display: -webkit-box;
      -webkit-box-orient: vertical;
      -webkit-line-clamp: 3;
      line-clamp: 3;
      overflow: hidden;
    }

    .more {
      margin: 2px 0 0;
      padding: 0;
      border: 0;
      background: transparent;
      color: var(--accent);
      font: 600 12px var(--font-body);
      text-decoration: underline;
      cursor: pointer;
    }
  `,
})
export class ClampedSentenceComponent {
  readonly text = input<string | null | undefined>('');
  readonly open = signal(false);
  readonly tooLong = signal(false);
  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private destroyRef = inject(DestroyRef);

  constructor() {
    afterRenderEffect(() => {
      this.text();
      this.measure();
    });
    afterNextRender(() => {
      const observer = new ResizeObserver(() => this.measure());
      observer.observe(this.box().nativeElement);
      this.destroyRef.onDestroy(() => observer.disconnect());
    });
  }

  /** More than three lines of text (the full height is known even while the box hides the rest). */
  private measure() {
    const el = this.box().nativeElement;
    const style = getComputedStyle(el);
    const line = parseFloat(style.lineHeight) || parseFloat(style.fontSize) * 1.4;
    const long = el.scrollHeight > line * 3 + 2;
    if (long !== this.tooLong()) this.tooLong.set(long);
    if (!long && this.open()) this.open.set(false);
  }
}
