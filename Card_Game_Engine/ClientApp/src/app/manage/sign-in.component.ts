import {Component, inject, signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {MatButton} from '@angular/material/button';
import {MatCheckbox} from '@angular/material/checkbox';
import {MatFormField, MatLabel} from '@angular/material/form-field';
import {MatIcon} from '@angular/material/icon';
import {MatInput} from '@angular/material/input';
import {OwnerService} from '../shared/services/owner.service';

/** The door to the owner's page. */
@Component({
  selector: 'app-sign-in',
  imports: [FormsModule, MatButton, MatCheckbox, MatFormField, MatIcon, MatInput, MatLabel],
  template: `
    <section class="door">
      <h2><mat-icon aria-hidden="true">lock</mat-icon>Manage this app</h2>
      @if (owner.me()?.canSignIn) {
        <!-- (a real form with a user name: that is how password managers know what to fill in) -->
        <form (ngSubmit)="signIn()">
          <p>Only for the owner. Players need no password.</p>
          @if (wrong(); as text) {
            <p class="wrong" role="alert"><mat-icon aria-hidden="true">error_outline</mat-icon>{{ text }}</p>
          }
          <input aria-hidden="true" autocomplete="username" class="name" name="username" readonly tabindex="-1" type="text" value="owner">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Password</mat-label>
            <input [(ngModel)]="password" autocomplete="current-password" enterkeyhint="go" matInput name="password" type="password">
          </mat-form-field>
          <mat-checkbox [(ngModel)]="stay" name="stay">Stay signed in on this device for 30 days</mat-checkbox>
          <div class="go">
            <button [disabled]="!password || trying()" color="accent" mat-raised-button type="submit">{{ trying() ? 'One moment…' : 'Sign in' }}</button>
          </div>
        </form>
      } @else {
        <p class="none">
          @if (owner.me()?.tooShort) {
            The password on this server is too short, so nobody can sign in. <b>OWNER_PASSWORD</b> needs 16 characters or more.
          } @else {
            Nobody can sign in yet: this server has no password. Set the variable <b>OWNER_PASSWORD</b> where the app is hosted
            (16 characters or more), then start it again.
          }
        </p>
      }
    </section>
  `,
  styles: `
    .door {
      width: min(430px, 100%);
      margin: 6vh auto 0;
      border-radius: var(--radius-xl);
      overflow: hidden;
      background: var(--surface-1);
      box-shadow: var(--shadow-md);
    }

    h2 {
      display: flex;
      align-items: center;
      gap: var(--space-3);
      margin: 0;
      padding: var(--space-4) var(--space-5);
      background: var(--surface-2);
      font-family: var(--font-display, inherit);
      font-size: 1.25rem;
    }

    form, .none {
      display: flex;
      flex-direction: column;
      gap: var(--space-3);
      padding: var(--space-4) var(--space-5) var(--space-5);
    }

    .none {
      display: block;
      line-height: 1.5;
    }

    p {
      margin: 0;
      color: var(--text-muted);
    }

    .wrong {
      display: flex;
      align-items: center;
      gap: var(--space-2);
      padding: var(--space-3);
      border-radius: var(--radius-lg);
      background: color-mix(in srgb, var(--danger) 14%, transparent);
      color: var(--text);

      mat-icon {
        flex: none;
        color: var(--danger);
      }
    }

    .name {
      position: absolute;
      width: 1px;
      height: 1px;
      opacity: 0;
      pointer-events: none;
    }

    .go {
      display: flex;
      justify-content: flex-end;
    }
  `,
})
export class SignInComponent {
  readonly owner = inject(OwnerService);
  password = '';
  stay = true;
  readonly trying = signal(false);
  readonly wrong = signal<string | null>(null);

  async signIn() {
    if (!this.password || this.trying()) return;
    this.trying.set(true);
    const why = await this.owner.signIn(this.password, this.stay);
    this.password = '';
    this.wrong.set(why);
    this.trying.set(false);
  }
}
