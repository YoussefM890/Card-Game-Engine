import {Component, inject, OnInit, signal} from '@angular/core';
import {ActivatedRoute, Router} from "@angular/router";
import {FormsModule} from "@angular/forms";
import {MatButton} from "@angular/material/button";
import {MatFormField, MatLabel, MatPrefix} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatIcon} from "@angular/material/icon";
import {SendNoteService} from "../shared/components/send-note/send-note.service";
import {SignalRService} from "../shared/services/signalr.service";

/**
 * An invite link (/join/<room id>). Someone whose name is already saved joins straight away; someone new types
 * their name first. A room that's gone (or full) is said on this page (SignalRService.roomNotFound).
 */
@Component({
  selector: 'app-join',
  imports: [FormsModule, MatButton, MatFormField, MatLabel, MatPrefix, MatInput, MatIcon],
  template: `
    <div class="join-page">
      <div class="join-card">
        <mat-icon class="logo">style</mat-icon>
        @if (service.roomNotFound(); as problem) {
          <h1>{{ titles[problem.why] }}</h1>
          <p class="muted">{{ problem.why === 'closed' ? 'Ask the host for a new invite link.' : problem.say }}</p>
          <button (click)="home()" class="wide" color="accent" mat-raised-button>
            <mat-icon>home</mat-icon>
            See the games
          </button>
          @if (problem.why !== 'practice') {
            <button (click)="join()" class="wide" mat-stroked-button>Try again</button>
            @if (notes.offered()) { <button (click)="notes.open()" class="wide" mat-button>Send a note about it</button> }
          }
        } @else {
        <h1>You're invited to a card game</h1>
        @if (joining()) {
          <p class="muted">Joining the room…</p>
        } @else {
          <p class="muted">Pick the name the other players will see.</p>
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="name">
            <mat-label>Your name</mat-label>
            <mat-icon matPrefix>badge</mat-icon>
            <input (keydown.enter)="join()" [(ngModel)]="name" matInput maxlength="24" autofocus autocomplete="nickname" enterkeyhint="go">
          </mat-form-field>
          <button (click)="join()" [disabled]="!name.trim()" class="wide" color="accent" mat-raised-button>
            <mat-icon>login</mat-icon>
            Join the game
          </button>
        }
        }
      </div>
    </div>
  `,
  styles: [`
    :host { display: block; height: 100%; background: var(--surface-0); color: var(--text); }
    .join-page { height: 100%; display: flex; align-items: center; justify-content: center; padding: 16px; }
    .join-card {
      width: 100%; max-width: 380px; padding: 32px 28px; border-radius: var(--radius-xl);
      background: var(--surface-1); box-shadow: var(--shadow-xl);
      display: flex; flex-direction: column; align-items: center; gap: 12px; text-align: center;
    }
    .logo { font-size: 48px; width: 48px; height: 48px; color: var(--accent); }
    h1 { margin: 0; font-size: 1.35rem; font-family: var(--font-display, inherit); }
    .muted { margin: 0; color: var(--text-muted); }
    .name { width: 100%; }
    .wide { width: 100%; height: 48px; }
  `]
})
export class JoinComponent implements OnInit {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  readonly service = inject(SignalRService);
  readonly notes = inject(SendNoteService);

  /** Why nobody comes in: the room is gone, it is full, or (v0.63) somebody practises there. */
  readonly titles = {closed: 'This room has closed', full: 'Could not join this room', practice: 'Your friend is still practising'};

  name = this.service.playerName;
  joining = signal(false);
  private roomId = '';

  ngOnInit() {
    this.roomId = this.route.snapshot.paramMap.get('roomId') ?? '';
    if (!this.roomId) {
      this.router.navigate(['/home']);
      return;
    }
    if (this.service.userInfo?.roomId === this.roomId) {
      this.router.navigate([this.service.userInfo.isRoomOwner ? '/create' : '/play']);
      return;
    }
    this.service.roomNotFound.set(null);
    if (this.name.trim()) this.join();
  }

  home() {
    this.router.navigate(['/home']);
  }

  join() {
    if (!this.name.trim()) return;
    this.service.playerName = this.name;
    this.service.roomNotFound.set(null);
    this.joining.set(true);
    this.service.joinRoom(this.roomId).catch(() => this.joining.set(false));
  }
}
