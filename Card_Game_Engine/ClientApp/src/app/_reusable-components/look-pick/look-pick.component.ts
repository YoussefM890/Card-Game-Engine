import {CdkConnectedOverlay, CdkOverlayOrigin} from '@angular/cdk/overlay';
import {Component, computed, inject, input, output, signal} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {FigurePickComponent} from '../../create-game/edit-deck/card-shows/figure-pick/figure-pick.component';
import {FIGURES} from '../../shared/card-values/figures';
import {MakerFilesService} from '../../shared/files/maker-files.service';
import {MatDialog} from '@angular/material/dialog';
import {ENDINGS} from '../../shared/effects/library';
import {MakerEffectsService} from '../../shared/effects/maker-effects.service';
import {nameOfEffect} from '../../shared/effects/own-effects';
import type {EffectLibraryComponent, EffectLibraryData} from '../looks/effect-library.component';
import {findSound, isAppSound, NO_SOUND, SOUND_GROUPS, SoundService} from '../../shared/services/sound.service';
import {nameOfPicked} from '../../shared/functions/picked-value';
import {isColor} from '../../shared/table-look/table-look';

/** Colors that read well on every table. */
const COLORS = ['#ffffff', '#ffd54f', '#ffb74d', '#ff8a65', '#ef5350', '#f06292', '#ba68c8', '#7986cb', '#4fc3f7', '#4db6ac', '#81c784', '#90a4ae'];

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
  /** v0.59: how much the step changes, for the library of effects. */
  readonly amount = input('');
  readonly picked = output<string>();

  readonly maker = inject(MakerFilesService);
  readonly sound = inject(SoundService);
  private readonly effects = inject(MakerEffectsService);
  private readonly dialog = inject(MatDialog);
  readonly endings = ENDINGS;
  /** v0.59: effects are picked from a window of their own, where each one plays. */
  readonly ofEffects = computed(() => this.kind() === 'effect' || this.kind() === 'animation');
  readonly sign = computed(() => ({icon: 'emoji_symbols', effect: 'auto_awesome', animation: 'auto_awesome', ends: 'shield'})[this.kind()] ?? (this.value() === 'none' ? 'volume_off' : 'volume_up'));
  readonly open = signal(false);
  readonly colors = COLORS;
  readonly soundGroups = SOUND_GROUPS;

  readonly words = computed(() => {
    const what = {color: 'a color', icon: 'an icon', sound: 'a sound', effect: 'an effect', animation: 'an animation', ends: 'how it ends'}[this.kind()] ?? 'one';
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
    if (this.ofEffects()) return nameOfEffect(this.effects.effects, name);
    if (this.kind() === 'ends') return ENDINGS.find(one => one.id === name)?.name ?? name;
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
    return this.kind() === 'sound' && (own ? !!this.maker.url(own.file) : isAppSound(name));
  }

  /** The list, or for an effect its library. */
  async show() {
    if (this.kind() === 'sound') void this.sound.prepare();
    if (!this.ofEffects()) return this.open.set(!this.open());
    // (loaded when it is asked for: the editor in it has boxes like this one)
    const {EffectLibraryComponent} = await import('../looks/effect-library.component');
    this.dialog.open<EffectLibraryComponent, EffectLibraryData, string>(EffectLibraryComponent, {
      data: {picker: this.kind(), value: this.name(), amount: this.amount()}, maxWidth: '96vw', autoFocus: false,
    }).afterClosed().subscribe(id => id && this.pick(id));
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
