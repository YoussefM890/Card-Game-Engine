import {Component, DestroyRef, DoCheck, HostListener, InjectionToken, Injector, OnChanges, Type, input, output, inject, viewChild} from '@angular/core';
import {NgComponentOutlet} from '@angular/common';
import {MAT_DIALOG_DATA, MatDialogRef} from '@angular/material/dialog';
import {Subject} from 'rxjs';

/** Set when a dialog component is shown as a builder page: its own header hides itself. */
export const EMBEDDED_SECTION = new InjectionToken<boolean>('EMBEDDED_SECTION');

/**
 * Stands in for MatDialogRef when a dialog component is shown inline: "closing" with a result hands the result to
 * the host (which applies it to the game), closing without one means "discard my changes".
 */
class SectionRef {
  readonly _containerInstance = undefined;
  readonly id = 'section';
  private closed$ = new Subject<unknown>();

  constructor(private onClose: (result: unknown) => void) {
  }

  close(result?: unknown) {
    this.onClose(result);
    this.closed$.next(result);
  }

  afterClosed() {
    return this.closed$.asObservable();
  }

  beforeClosed() {
    return this.closed$.asObservable();
  }

  backdropClick() {
    return new Subject<MouseEvent>().asObservable();
  }

  keydownEvents() {
    return new Subject<KeyboardEvent>().asObservable();
  }

  updateSize() {
    return this;
  }

  updatePosition() {
    return this;
  }

  addPanelClass() {
    return this;
  }

  removePanelClass() {
    return this;
  }

  getState() {
    return 0;
  }
}

/**
 * Shows a builder dialog component (players, variables, permissions...) as a page. It is rebuilt with fresh data
 * whenever `data` changes, so after Apply or Discard it shows what the game now holds.
 */
@Component({
  selector: 'app-section-host',
  imports: [NgComponentOutlet],
  template: `
    @if (injector) {
      <ng-container [ngComponentOutlet]="component()" [ngComponentOutletInjector]="injector"></ng-container>
    }
  `,
  host: {'[class.has-bar]': 'track()'},
  styles: [`
    :host {
      display: block;
    }

    // The page's own Apply button gives way to the bar under the page (it holds Discard and Apply together).
    :host(.has-bar) ::ng-deep .apply-btn,
    :host(.has-bar) ::ng-deep .modules-actions {
      display: none !important;
    }

    :host ::ng-deep .mat-mdc-dialog-content {
      max-height: none !important;
      overflow: visible !important;
      padding: 0 !important;
    }

    :host ::ng-deep .mat-mdc-dialog-actions {
      padding: 16px 0 0 !important;
    }
  `],
})
export class SectionHostComponent implements OnChanges, DoCheck {
  private parent = inject(Injector);

  readonly component = input.required<Type<unknown>>();
  readonly data = input<unknown>(undefined);
  /** The component asked to close: `result` is what it returns (undefined = discard). */
  readonly closed = output<unknown>();

  /** Watch the page for edits that are not applied yet (the pages with an Apply and Discard bar). */
  readonly track = input(false);
  /** The page has edits that were not applied (true), or none (false). */
  readonly dirty = output<boolean>();
  /** v0.49: the page has a name another thing of the game has, so Apply waits (the page's `nameClash()`). */
  readonly blocked = output<boolean>();

  injector: Injector | null = null;

  private readonly outlet = viewChild(NgComponentOutlet);
  private baseline: string | null = null;
  private touched = false;
  private isDirty = false;
  private lastSeen: string | null = null;
  private isBlocked = false;
  private gone = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.gone = true);
  }

  /** A person started editing: from here on, a change from the state the page was built with counts. */
  @HostListener('pointerdown')
  @HostListener('keydown')
  @HostListener('focusin')
  onTouch() {
    this.touched = true;
  }

  /** v0.49: the page shown (the builder asks it for its draft, and puts things made for a missing name in it). */
  page(): unknown {
    return this.outlet()?.componentInstance ?? null;
  }

  /** Press the page's own Apply (it checks its form, and closes with the result when all is well). */
  apply() {
    const page = this.outlet()?.componentInstance as Record<string, unknown> | null | undefined;
    const apply = (page?.['save'] ?? page?.['onSubmit']) as (() => void) | undefined;
    apply?.call(page);
  }

  /** Tells the parent after this change detection pass (its menu is drawn before this page is checked). */
  private tell(dirty: boolean) {
    Promise.resolve().then(() => {
      if (!this.gone) this.dirty.emit(dirty);
    });
  }

  private tellBlocked(blocked: boolean) {
    Promise.resolve().then(() => {
      if (!this.gone) this.blocked.emit(blocked);
    });
  }

  ngDoCheck(): void {
    if (!this.track()) return;
    const page = this.outlet()?.componentInstance as any;
    if (!page) return;
    let now: string;
    try {
      now = JSON.stringify([page.form?.getRawValue?.(), page.settings, page.chosen ? [...page.chosen] : null, page.allowUndo]);
    } catch {
      return;
    }
    // Until the first touch the page may still be filling itself: that is its starting state.
    if (!this.touched || this.baseline === null) this.baseline = now;
    const changed = now !== this.baseline;
    if (changed !== this.isDirty) {
      this.isDirty = changed;
      this.tell(changed);
    }
    // Asked only when the page changed: the name rule reads the whole game
    if (now !== this.lastSeen) {
      this.lastSeen = now;
      const blocked = changed && !!page.nameClash?.();
      if (blocked !== this.isBlocked) {
        this.isBlocked = blocked;
        this.tellBlocked(blocked);
      }
    }
  }

  ngOnChanges(): void {
    this.baseline = null;
    this.touched = false;
    if (this.isDirty) {
      this.isDirty = false;
      this.tell(false);
    }
    this.lastSeen = null;
    if (this.isBlocked) {
      this.isBlocked = false;
      this.tellBlocked(false);
    }
    // A new injector makes the outlet build a fresh component.
    this.injector = Injector.create({
      parent: this.parent,
      providers: [
        {provide: MAT_DIALOG_DATA, useValue: this.data()},
        {provide: MatDialogRef, useValue: new SectionRef(result => this.closed.emit(result))},
        {provide: EMBEDDED_SECTION, useValue: true},
      ],
    });
  }
}
