import {Component, computed, inject, input, output} from '@angular/core';
import {MakerFilesService} from '../../../shared/files/maker-files.service';
import {NO_SOUND, SOUND_GROUPS, SoundService} from '../../../shared/services/sound.service';

/** The value of a list's last row, "Add a sound…" (never a file's id). */
const ADD = '+add';

/** The game's own sounds, and those that wait for a file. */
export interface OwnSounds {
  own: { id: string, name: string }[];
  waiting: { name: string, title: string }[];
}

/**
 * v0.61: one choice of a line of Animations & sounds: an animation, or (with `event`) a sound. It is quiet as long as the app
 * decides and lit once the maker chose something, so what a game changed is seen at a glance.
 */
@Component({
  selector: 'app-line-box',
  template: `
    @if (caption()) {
      <span aria-hidden="true" class="caption">{{ caption() }}</span>
    }
    <select #list (change)="changed(list)" [attr.aria-label]="label()" [class.captioned]="caption()" [class.set]="value()" [disabled]="maker.busy()">
      <option [selected]="!value()" value="">{{ usual() }}</option>
      @for (choice of choices(); track choice.id) {
        <option [selected]="value() === choice.id" [value]="choice.id">{{ choice.name }}</option>
      }
      @if (event(); as event) {
        @if (!silent() || value() === none) {
          <option [selected]="value() === none" [value]="none">No sound</option>
        }
        <optgroup label="Your own">
          @for (file of sounds().own; track file.id) {
            <option [selected]="value() === file.id" [value]="file.id">{{ file.name }}</option>
          }
          @for (one of sounds().waiting; track one.name) {
            <option [selected]="value() === one.name" [value]="one.name">{{ one.title }} (no file yet)</option>
          }
          <option [value]="add">Add a sound…</option>
        </optgroup>
        @for (group of groups(); track group.name) {
          <optgroup [label]="group.name">
            @for (one of group.sounds; track one.id) {
              <option [selected]="value() === one.id" [value]="one.id">{{ one.name }}</option>
            }
          </optgroup>
        }
      }
    </select>
  `,
  styleUrl: './line-box.component.scss',
})
export class LineBoxComponent {
  /** What it is for, in words (screen readers). */
  readonly label = input.required<string>();
  /** Its small name in the box, where no column says it. */
  readonly caption = input('');
  /** What it is when nothing is chosen. */
  readonly usual = input.required<string>();
  /** What is chosen; "": the app's. */
  readonly value = input('');
  readonly choices = input<{ id: string, name: string }[]>([]);
  /** It is about a sound: the one the app plays for this. */
  readonly event = input('');
  /** Without a choice nothing is heard, so there is no "No sound" to choose. */
  readonly silent = input(false);
  readonly sounds = input<OwnSounds>({own: [], waiting: []});
  readonly picked = output<string>();

  readonly maker = inject(MakerFilesService);
  private readonly sound = inject(SoundService);
  readonly add = ADD;
  readonly none = NO_SOUND;

  /** The app's sounds, but the one that is heard anyway and those it has no file for. */
  readonly groups = computed(() => this.event() ? SOUND_GROUPS.map(group =>
    ({...group, sounds: group.sounds.filter(one => one.id !== this.event() && !this.sound.isSilent(one.id))})) : []);

  async changed(list: HTMLSelectElement) {
    const was = this.value(), value = list.value === ADD ? await this.maker.add('sound') : list.value;
    if (value === null) list.value = was; // no file was picked: as before
    else this.picked.emit(value);
  }
}
