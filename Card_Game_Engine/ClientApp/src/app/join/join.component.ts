import {Component, inject, OnInit, signal} from '@angular/core';
import {ActivatedRoute, Router} from "@angular/router";
import {FormsModule} from "@angular/forms";
import {MatButton} from "@angular/material/button";
import {MatFormField, MatLabel, MatPrefix} from "@angular/material/form-field";
import {MatInput} from "@angular/material/input";
import {MatIcon} from "@angular/material/icon";
import {SignalRService} from "../shared/services/signalr.service";

/**
 * An invite link (/join/<room id>). Someone whose name is already saved joins straight away; someone new types
 * their name first. A room that's gone sends them home with a message (see SignalRService).
 */
@Component({
  selector: 'app-join',
  imports: [FormsModule, MatButton, MatFormField, MatLabel, MatPrefix, MatInput, MatIcon],
  template: `
    <div class="join-page">
      <div class="join-card">
        <mat-icon class="logo">style</mat-icon>
        <h1>You're invited to a card game</h1>
        @if (joining()) {
          <p class="muted">Joining the room…</p>
        } @else {
          <p class="muted">Pick the name the other players will see.</p>
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="name">
            <mat-label>Your name</mat-label>
            <mat-icon matPrefix>badge</mat-icon>
            <input (keydown.enter)="join()" [(ngModel)]="name" matInput maxlength="24" autofocus>
          </mat-form-field>
          <button (click)="join()" [disabled]="!name.trim()" color="accent" mat-raised-button>
            <mat-icon>login</mat-icon>
            Join the game
          </button>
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
  `]
})
export class JoinComponent implements OnInit {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private service = inject(SignalRService);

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
    if (this.name.trim()) this.join();
  }

  join() {
    if (!this.name.trim()) return;
    this.service.playerName = this.name;
    this.joining.set(true);
    this.service.joinRoom(this.roomId).catch(() => this.joining.set(false));
  }
}
