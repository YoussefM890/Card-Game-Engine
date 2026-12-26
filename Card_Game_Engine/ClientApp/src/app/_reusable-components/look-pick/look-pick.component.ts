import {CdkConnectedOverlay, CdkOverlayOrigin} from '@angular/cdk/overlay';
import {Component, computed, inject, input, output, signal} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {FigurePickComponent} from '../../create-game/edit-deck/card-shows/figure-pick/figure-pick.component';
import {FIGURES} from '../../shared/card-values/figures';
import {MakerFilesService} from '../../shared/files/maker-files.service';
import {EXTRA_SOUNDS, findSound, NO_SOUND, SOUND_NAMES, SoundService} from '../../shared/services/sound.service';
import {nameOfPicked} from '../../shared/functions/picked-value';
import {isColor} from '../../shared/table-look/table-look';

/** Colors that read well on every table. */
const COLORS = ['#ffffff', '#ffd54f', '#ffb74d', '#ff8a65', '#ef5350', '#f06292', '#ba68c8', '#7986cb', '#4fc3f7', '#4db6ac', '#81c784', '#90a4ae'];
const APP_SOUNDS: Record<string, string> = {...SOUND_NAMES, ...EXTRA_SOUNDS};

/**
 * v0.57: the box of a step's setting that is one of a list: a color, one of the app's icons or a sound. It shows the one
 * picked (or what it is when nothing is picked) and opens the list, which starts with that. In a formula field
 * ("insert") it is only a button that puts a name from the list where the caret is.
 */
@Component({
  selector: 'app-look-pick',
  imports: [CdkConnectedOverlay, CdkOverlayOrigin, MatIcon, MatTooltip, FigurePickComponent],
  templateUrl: './look-pick.component.html',
  styleUrl: './look-pick.component.scss',
  host: {'[class.box]': '!insert()'},
})
export class LookPickComponent {
  readonly kind = input.required<string>();
  readonly value = input<string>('');
  /** What the setting is when nothing is picked ("No icon"); null: something has to be picked. */
  readonly whenLeftOut = input<string | null | undefined>(null);
  readonly insert = input(false);
  readonly picked = output<string>();

  readonly maker = inject(MakerFilesService);
  private sound = inject(SoundService);
  readonly open = signal(false);
  readonly colors = COLORS;
  readonly appSounds = Object.entries(APP_SOUNDS).map(([id, name]) => ({id, name}));

  readonly words = computed(() => {
    const what = {color: 'a color', icon: 'an icon', sound: 'a sound'}[this.kind()] ?? 'one';
    return this.insert() ? `Put ${what} from the list here` : `Pick ${what}`;
  });
  private readonly name = computed(() => {
    const name = this.insert() ? '' : (this.value() ?? '').trim();
    return name === NO_SOUND && this.kind() !== 'sound' ? '' : name; // (none: no icon, the usual color)
  });
  readonly color = computed(() => isColor(this.name()) ? this.name() : null);
  readonly icon = computed(() => FIGURES[this.name()] ? this.name() : null);

  /** What the box says: the name people know it by, or what it is when nothing is picked. */
  get label(): string {
    const name = this.name();
    if (!name) return this.whenLeftOut() ?? `${this.words()}…`;
    return nameOfPicked(this.kind(), name, this.maker.files);
  }

  get isEmpty(): boolean {
    return !this.name();
  }

  private get own() {
    return this.kind() === 'sound' ? findSound(this.maker.files, this.name()) : null;
  }

  /** The sound picked can be heard here. */
  get canListen(): boolean {
    const name = this.name(), own = this.own;
    return this.kind() === 'sound' && (own ? !!this.maker.url(own.file) : name in APP_SOUNDS);
  }

  isCurrent(id: string): boolean {
    return this.name() === id || this.own?.id === id;
  }

  drawing(id: string): string {
    return FIGURES[id].d;
  }

  pick(value: string, close = true) {
    this.picked.emit(value);
    if (close) this.open.set(false);
  }

  listen(name = this.name()) {
    void this.sound.listen(name, this.maker.files);
  }

  async addSound() {
    const id = await this.maker.add('sound');
    if (id) this.pick(id);
  }
}
