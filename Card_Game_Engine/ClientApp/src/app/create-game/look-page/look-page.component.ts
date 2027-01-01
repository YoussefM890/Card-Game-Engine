import {Component, computed, effect, inject, input, OnDestroy, signal} from '@angular/core';
import {FormGroup} from '@angular/forms';
import {MatCheckbox} from '@angular/material/checkbox';
import {MatIcon} from '@angular/material/icon';
import {CardLinesComponent} from './card-lines/card-lines.component';
import {OwnSounds} from './card-lines/line-box.component';
import {OwnPlace, ownPlaces} from './card-lines/own-steps';
import {MomentPickComponent} from './moment-pick/moment-pick.component';
import {AppearancePickerComponent} from '../../shared/components/appearance-settings/appearance-picker.component';
import {GOES_ON} from '../../shared/card-moves/sounds';
import {fileSizeText, findFile, GameFile, secondsText} from '../../shared/files/file-rules';
import {MakerFilesService} from '../../shared/files/maker-files.service';
import {CARD_MOMENTS, findSound, NO_SOUND, SOUND_EVENTS, SoundService} from '../../shared/services/sound.service';
import {Appearance, isAppTable, ThemeService} from '../../shared/services/theme.service';
import {isColor, PictureTone, shadeFor, toneOf} from '../../shared/table-look/table-look';
import {TableLookDirective} from '../../shared/table-look/table-look.directive';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {BuilderFeaturesService} from '../features/builder-features.service';
import {WholeTextDirective} from '../../shared/directives/whole-text.directive';
import {ThemeSampleComponent} from './theme-sample/theme-sample.component';

type Tab = 'table' | 'sounds' | 'music';

/** Everything a game may choose a sound for. */
const HEARD: string[] = [...SOUND_EVENTS, ...Object.keys(CARD_MOMENTS)];

/**
 * v0.57: everything about how a game looks and sounds, in one place: the table and the cards, the sounds, the music. v0.61:
 * the sounds and what cards do share a page (card-lines), so what one sees and what one hears of it are chosen together.
 * v0.63: those two and the music come with the feature "Effects and own sounds"; without it the page is the table and cards.
 */
@Component({
  selector: 'app-look-page',
  imports: [WholeTextDirective, AppearancePickerComponent, CardLinesComponent, MatCheckbox, MatIcon, MomentPickComponent, TableLookDirective, ThemeSampleComponent],
  templateUrl: './look-page.component.html',
  styleUrl: './look-page.component.scss',
})
export class LookPageComponent implements OnDestroy {
  readonly form = input.required<FormGroup>();

  readonly maker = inject(MakerFilesService);
  readonly sound = inject(SoundService);

  private features = inject(BuilderFeaturesService);
  private places = inject(NameUsesService);
  readonly more = computed(() => this.features.isOn('effects'));
  private readonly picked = signal<Tab>('table');
  readonly tab = computed<Tab>(() => this.more() ? this.picked() : 'table');
  readonly tabs: { id: Tab, name: string, short?: string, icon: string }[] = [
    {id: 'table', name: 'Table and cards', short: 'Table', icon: 'table_restaurant'},
    {id: 'sounds', name: 'Animations & sounds', icon: 'animation'},
    {id: 'music', name: 'Music', icon: 'music_note'},
  ];

  /** "0:02, used 3 times" */
  aboutSound = (seconds: number | undefined, used: string) =>
    [secondsText(seconds), used ? `used ${used}` : 'not used yet'].filter(Boolean).join(', ');

  /** "2:41, 3.1 MB, starts again at its end" (a file of the app's own may not say how long or big it is). */
  aboutTune = (tune: GameFile) =>
    [secondsText(tune.seconds), tune.size ? fileSizeText(tune.size) : '', 'starts again at its end'].filter(Boolean).join(', ').replace(/^s/, 'S');

  constructor() {
    // Which of its sounds the app has is known once they are here
    effect(() => this.tab() === 'sounds' && void this.sound.prepare());
    // Brought here for the effects, or to a place on this page ("In use: music" on the Features page): its part opens
    effect(() => this.features.isShown('effects') && this.open('sounds'));
    effect(() => {
      const [, page, part] = this.places.focus()?.pointer.split('/') ?? [];
      if (page === 'appearance') this.open(part === 'music' ? 'music' : ['sounds', 'animations'].includes(part) ? 'sounds' : 'table');
    });
  }

  open(tab: Tab) {
    this.picked.set(tab);
  }

  ngOnDestroy() {
    this.stopTune();
  }

  // ---- The look ----

  get look(): Appearance {
    return this.form().get('appearance')!.value ?? {};
  }

  /** The table, back and face this game shows a player who picked nothing. */
  get preview() {
    return ThemeService.resolveFor(this.look);
  }

  setLook(change: Appearance) {
    const look: any = {...this.look, ...change};
    // What says nothing is left out, so a game nobody gave a look or a sound stays as it was
    if (!this.pictureOf(look.table)) delete look.tableShade;
    if (look.cardZoom !== false) delete look.cardZoom;
    for (const key of ['tableShade', 'music', 'sounds', 'animations'])
      if (look[key] == null || (['sounds', 'animations'].includes(key) && !Object.keys(look[key]).length)) delete look[key];
    const control = this.form().get('appearance')!;
    control.setValue(look);
    control.markAsDirty();
  }

  // ---- The table ----

  /** The table's own color, or null. */
  get tableColor(): string | null {
    return isColor(this.look.table) ? this.look.table : null;
  }

  private pictureOf(table: string | null | undefined): (GameFile & { id: string }) | null {
    const found = isColor(table) ? null : findFile(this.maker.files, table, isAppTable);
    return found?.file.kind === 'picture' ? {...found.file, id: found.id} : null;
  }

  get tablePicture() {
    return this.pictureOf(this.look.table);
  }

  /** The pictures the game holds, also while another table is picked: one click brings one back. */
  get pictures() {
    return this.maker.of('picture');
  }

  async usePicture(held?: string) {
    const id = held ?? await this.maker.add('picture');
    if (id && id !== this.tablePicture?.id) this.setLook({table: id, tableShade: null});
  }

  async anotherPicture() {
    const id = await this.maker.add('picture', this.tablePicture?.id);
    if (id) this.setLook({table: id, tableShade: null});
  }

  removePicture() {
    const id = this.tablePicture?.id, {table, tableShade} = this.look;
    if (!id) return;
    this.setLook({table: null});
    this.maker.remove(id, () => this.setLook({table, tableShade}));
  }

  private tone = signal<{ url: string, tone: PictureTone } | null>(null);

  /** How dark the picture is drawn now: as picked, or as much as the words on it need. */
  get shade(): number {
    if (this.look.tableShade != null) return this.look.tableShade;
    const url = this.maker.url(this.tablePicture);
    if (!url) return 0;
    const known = this.tone();
    if (known?.url === url) return shadeFor(known.tone);
    void toneOf(url).then(tone => tone && this.tone()?.url !== url && this.tone.set({url, tone}));
    return 0;
  }

  // ---- Sounds ----

  /** What plays for an event, as the list's value: "" is the app's own sound. */
  chosen(event: string): string {
    const name = this.look.sounds?.[event];
    return !name ? '' : findSound(this.maker.files, name)?.id ?? name;
  }

  listen(name: string) {
    this.stopTune();
    void this.sound.listen(name, this.maker.files);
  }

  volume(id: string, slider: HTMLInputElement) {
    const volume = Number(slider.value);
    this.maker.change(id, {volume: volume >= 100 ? undefined : volume});
    if (this.tune && id === this.music?.id) this.tune.volume = volume / 100;
  }

  rename(id: string, box: HTMLInputElement) {
    const name = box.value.trim().slice(0, 60);
    if (name) this.maker.change(id, {name});
    else box.value = this.maker.files[id]?.name ?? id;
  }

  /** The game's own sounds and where each is used, and the names that wait for a file. */
  get sounds() {
    const named = this.maker.namedSounds();
    const steps = (id: string) => [...named].reduce((sum, [name, count]) => sum + (findSound(this.maker.files, name)?.id === id ? count : 0), 0);
    const events = (id: string) => HEARD.filter(event => this.chosen(event) === id).length;
    const waiting = this.maker.missingSounds(named);
    return {
      own: this.maker.of('sound').filter(file => !waiting.includes(file.id)).map(file => ({...file, used: usedIn(steps(file.id), events(file.id))})),
      waiting: waiting.map(name => ({name, title: this.maker.files[name]?.name ?? name, used: usedIn(named.get(name) ?? steps(name), events(name))})),
    };
  }

  /** The same ones as the lists of the page offer them (the same object as long as nothing changed: it is an input). */
  names({own, waiting}: LookPageComponent['sounds']): OwnSounds {
    const next: OwnSounds = {own: own.map(({id, name}) => ({id, name: name ?? id})), waiting: waiting.map(({name, title}) => ({name, title}))};
    return this.offered = JSON.stringify(next) === JSON.stringify(this.offered) ? this.offered : next;
  }

  private offered: OwnSounds = {own: [], waiting: []};

  /** The steps and values with a look or sound of their own, by what their cards do; looked for again when the rules change. */
  get ownPlaces(): Record<string, OwnPlace[]> {
    const parts = ['rules', 'functions', 'manualTriggers', 'cardShows'].map(part => [part, this.form().get(part)?.value]);
    if (parts.some(([, value], i) => value !== this.searched[i])) {
      this.searched = parts.map(([, value]) => value);
      this.found = ownPlaces(Object.fromEntries(parts));
    }
    return this.found;
  }

  private searched: unknown[] = [];
  private found: Record<string, OwnPlace[]> = {};

  /** The sound whose moment is open below it. */
  readonly timed = signal<string | null>(null);

  /** It is there for cards that set off, are shuffled, swap or burn, not for one that lands. */
  takesOff(id: string): boolean {
    return !this.plays(id, 'card.place', 'card.slam', 'card.shatter') && this.plays(id, 'card.slide', 'card.gather', 'card.shuffle', ...GOES_ON);
  }

  /** It is there only for what lasts: it is heard from its start. */
  goesOn(id: string): boolean {
    return this.takesOff(id) && !this.plays(id, 'card.slide', 'card.gather', 'card.shuffle');
  }

  private plays(id: string, ...events: string[]): boolean {
    return events.some(event => this.chosen(event) === id);
  }

  addFor(name: string) {
    return this.maker.add('sound', this.maker.files[name] ? name : undefined, name);
  }

  // ---- Music ----

  get music(): (GameFile & { id: string }) | null {
    const found = findFile(this.maker.files, this.look.music);
    return found && found.file.kind === 'music' ? {...found.file, id: found.id} : null;
  }

  /** The tune the game holds, also while another choice is picked. */
  get heldMusic() {
    return this.music ?? this.maker.of('music')[0] ?? null;
  }

  /** Tunes the game holds and doesn't play (a game somebody else wrote may bring several). */
  get otherTunes() {
    return this.maker.of('music').filter(tune => tune.id !== this.music?.id);
  }

  useTune(id: string) {
    this.stopTune();
    this.setLook({music: id});
  }

  get musicChoice(): 'own' | 'app' | 'none' {
    return this.look.music === NO_SOUND ? 'none' : this.look.music ? 'own' : 'app';
  }

  async pickMusic(choice: 'own' | 'app' | 'none') {
    this.stopTune();
    if (choice !== 'own') return this.setLook({music: choice === 'none' ? NO_SOUND : null});
    const id = this.heldMusic?.id ?? await this.maker.add('music');
    if (id) this.setLook({music: id});
  }

  async anotherTune() {
    this.stopTune();
    const was = this.music;
    // (a tune's name is its file's: another tune, another name)
    const id = await this.maker.add('music', was?.id);
    if (id) this.setLook({music: id});
  }

  removeTune() {
    const id = this.music?.id;
    if (!id) return;
    this.stopTune();
    this.setLook({music: null});
    this.maker.remove(id, () => this.setLook({music: id}));
  }

  private tune: HTMLAudioElement | null = null;
  readonly playing = signal(false);

  toggleTune() {
    if (this.tune) return this.stopTune();
    const url = this.maker.url(this.music);
    if (!url) return;
    this.tune = new Audio(url);
    this.tune.volume = (this.music!.volume ?? 100) / 100;
    this.tune.onended = () => this.stopTune();
    this.playing.set(true);
    this.tune.play().catch(() => this.stopTune());
  }

  private stopTune() {
    this.tune?.pause();
    this.tune = null;
    this.playing.set(false);
  }
}

const usedIn = (steps: number, events: number): string => [
  steps ? `in ${steps} ${steps === 1 ? 'step' : 'steps'}` : '',
  events ? `for ${events} ${events === 1 ? 'thing' : 'things'} above` : '',
].filter(text => text).join(', ');
