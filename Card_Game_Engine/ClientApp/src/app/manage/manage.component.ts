import {NgComponentOutlet} from '@angular/common';
import {afterRenderEffect, Component, computed, effect, ElementRef, inject, signal, Type} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {MatMenu, MatMenuItem, MatMenuTrigger} from '@angular/material/menu';
import {MatProgressSpinner} from '@angular/material/progress-spinner';
import {ActivatedRoute, RouterLink} from '@angular/router';
import {toSignal} from '@angular/core/rxjs-interop';
import {ServerMarkComponent} from '../shared/components/server-mark.component';
import {LibraryService} from '../shared/services/library.service';
import {OwnerService} from '../shared/services/owner.service';
import {SignalRService} from '../shared/services/signalr.service';
import {PARTS} from './parts';
import {SignInComponent} from './sign-in.component';

/** v0.62: the owner's page: the sign-in, the list of its parts (parts.ts) and the open one. The server decides about everything on it. */
@Component({
  selector: 'app-manage',
  imports: [MatIcon, MatMenu, MatMenuItem, MatMenuTrigger, MatProgressSpinner, NgComponentOutlet, RouterLink, ServerMarkComponent, SignInComponent],
  template: `
    <header>
      <mat-icon aria-hidden="true" class="logo">style</mat-icon>
      <h1>Card Game Engine<app-server-mark/></h1>
      <span class="space"></span>
      @if (owner.signedIn()) {
        <span class="hint">Only you can open this page</span>
      }
      <a class="btn" routerLink="/"><mat-icon aria-hidden="true">{{ inRoom ? 'meeting_room' : 'home' }}</mat-icon><span>{{ inRoom ? 'Back to your room' : 'Back to the games' }}</span></a>
      @if (owner.signedIn() && owner.me()?.needsPassword) {
        <button [matMenuTriggerFor]="leave" aria-label="Sign out" class="btn" type="button"><mat-icon aria-hidden="true">logout</mat-icon><span>Sign out</span></button>
        <mat-menu #leave="matMenu" xPosition="before">
          <button (click)="signOut(false)" mat-menu-item>On this device</button>
          <button (click)="signOut(true)" mat-menu-item>On every device</button>
        </mat-menu>
      }
    </header>

    @if (!owner.me()) {
      <mat-spinner class="wait" diameter="36"></mat-spinner>
    } @else if (!owner.signedIn()) {
      <main><app-sign-in></app-sign-in></main>
    } @else {
      <div class="body">
        <nav aria-label="Parts of this page">
          @for (one of parts; track one.path) {
            <a [attr.aria-current]="one === part() ? 'page' : null" [class.on]="one === part()" [routerLink]="['/manage', one.path]">
              <mat-icon aria-hidden="true">{{ one.icon }}</mat-icon>{{ one.name }}
            </a>
          }
        </nav>
        <main>
          @if (page(); as open) {
            <ng-container *ngComponentOutlet="open"></ng-container>
          } @else if (failed()) {
            <p>This part could not be opened. Load the page again.</p>
          } @else {
            <mat-spinner class="wait" diameter="36"></mat-spinner>
          }
        </main>
      </div>
    }
  `,
  styleUrls: ['./manage.scss', './manage.component.scss'],
})
export class ManageComponent {
  readonly owner = inject(OwnerService);
  private library = inject(LibraryService);
  private signalr = inject(SignalRService);
  readonly parts = PARTS;
  private readonly address = toSignal(inject(ActivatedRoute).paramMap);
  readonly part = computed(() => PARTS.find(p => p.path === this.address()?.get('part')) ?? PARTS[0]);
  readonly page = signal<Type<unknown> | null>(null);
  readonly failed = signal(false);

  /** The room this tab sits in stays open meanwhile, with the game in the builder. */
  get inRoom(): boolean {
    return !!this.signalr.userInfo;
  }

  constructor() {
    this.owner.load();
    // On a phone the parts are one row that scrolls: the open one is in sight
    const page = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterRenderEffect(() => {
      if (this.part() && this.owner.signedIn()) page.querySelector('nav .on')?.scrollIntoView({block: 'nearest', inline: 'center'});
    });
    effect(() => {
      const part = this.part();
      if (!this.owner.signedIn()) return;
      this.page.set(null);
      this.failed.set(false);
      part.load().then(page => { if (part === this.part()) this.page.set(page); }, () => this.failed.set(true));
    });
  }

  async signOut(everywhere: boolean) {
    await this.owner.signOut(everywhere);
    this.library.reload(); // (without the games only the owner sees)
  }
}
