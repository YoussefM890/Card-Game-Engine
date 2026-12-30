import {Component, input} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {StatsFile} from '../shared/services/owner-stats.service';

/** What is wrong with the file of the numbers, when something is. */
@Component({
  selector: 'app-stats-file',
  imports: [MatIcon],
  template: `
    @if (file(); as it) {
      @if (it.problem || it.lost) {
        <p class="note">
          <mat-icon aria-hidden="true">warning_amber</mat-icon>
          <span>{{ it.problem }} @if (it.lost) { {{ it.lost }} {{ it.lost === 1 ? 'thing was' : 'things were' }} not counted since the server started. } Games and the Library are not touched by it.</span>
        </p>
      }
    }
  `,
  styleUrl: './stats.scss',
})
export class StatsFileComponent {
  readonly file = input<StatsFile | null>(null);
}
