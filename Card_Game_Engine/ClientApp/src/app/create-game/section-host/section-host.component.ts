import {Component, EventEmitter, InjectionToken, Injector, Input, OnChanges, Output, Type} from '@angular/core';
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
  standalone: true,
  imports: [NgComponentOutlet],
  template: `
    @if (injector) {
      <ng-container *ngComponentOutlet="component; injector: injector"></ng-container>
    }
  `,
  styles: [`
    :host {
      display: block;
    }

    :host ::ng-deep .mat-mdc-dialog-content {
      max-height: none !important;
      overflow: visible !important;
      padding: 0 !important;
    }

    :host ::ng-deep .mat-mdc-dialog-actions {
      padding: 16px 0 0 !important;
    }
  `]
})
export class SectionHostComponent implements OnChanges {
  @Input({required: true}) component: Type<unknown>;
  @Input() data: unknown;
  /** The component asked to close: `result` is what it returns (undefined = discard). */
  @Output() closed = new EventEmitter<unknown>();

  injector: Injector | null = null;

  constructor(private parent: Injector) {
  }

  ngOnChanges(): void {
    // A new injector makes the outlet build a fresh component.
    this.injector = Injector.create({
      parent: this.parent,
      providers: [
        {provide: MAT_DIALOG_DATA, useValue: this.data},
        {provide: MatDialogRef, useValue: new SectionRef(result => this.closed.emit(result))},
        {provide: EMBEDDED_SECTION, useValue: true},
      ],
    });
  }
}
