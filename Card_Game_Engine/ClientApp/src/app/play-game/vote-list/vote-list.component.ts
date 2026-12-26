import {Component, computed, input} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {VoteGiven} from '../../shared/models/classes/game-message';
import {seatName, votedFor} from './votes';

/**
 * v0.60: who voted what: one name after the other with a thumb up or down, or each choice with who voted for it. Shown where
 * the vote says so: on the question while it runs (`open`), or with the result.
 */
@Component({
  selector: 'app-vote-list',
  imports: [MatIcon],
  template: `
    @if (choices()) {
      @for (group of groups(); track group.key) {
        <span [class.won]="group.won" class="vote choice">
          <b class="name">{{ group.name }}</b>
          <span [attr.aria-label]="group.voters.length === 1 ? '1 vote:' : group.voters.length + ' votes:'" class="count" role="img">{{ group.voters.length }}</span>
          <span class="who">{{ names(group.voters) }}</span>
        </span>
      }
      @if (silent(); as who) {
        <span class="vote choice idle">
          <b class="name">No vote</b>
          <span class="who">{{ who }}</span>
        </span>
      }
    } @else {
      @for (vote of named(); track vote.player) {
        <span [class.no]="vote.yes === false" [class.yes]="vote.yes === true" class="vote">
          <span class="name">{{ vote.name }}</span>
          @if (vote.yes === null) {
            <span [attr.aria-label]="open() ? 'has not voted yet' : 'did not vote'" class="none" role="img">{{ open() ? '…' : '–' }}</span>
          } @else {
            <mat-icon [attr.aria-label]="vote.yes ? 'voted yes' : 'voted no'" aria-hidden="false" role="img">{{ vote.yes ? 'thumb_up' : 'thumb_down' }}</mat-icon>
          }
        </span>
      }
    }
  `,
  styleUrl: './vote-list.component.scss',
})
export class VoteListComponent {
  readonly votes = input.required<VoteGiven[]>();
  /** The game as this viewer has it: the names of who plays. */
  readonly game = input.required<any>();
  readonly mySeat = input<number | null>(null);
  /** The vote still runs. */
  readonly open = input(false);
  /** The vote is on own choices or players, not on a yes or no. */
  readonly choices = input(false);

  readonly named = computed(() => this.votes().map(vote => ({player: vote.player, yes: vote.yes ?? null, name: this.nameOf(vote.player)})));
  readonly groups = computed(() => votedFor(this.votes(), player => this.nameOf(player)));
  /** Who gave no vote, once it is over (while it runs, the question says who is waited for). */
  readonly silent = computed(() => this.open() ? '' : this.names(this.votes().filter(vote => vote.choice == null).map(vote => vote.player)));

  names(players: number[]): string {
    return players.map(player => this.nameOf(player)).join(', ');
  }

  private nameOf(player: number): string {
    return seatName(this.game(), player, this.mySeat());
  }
}
