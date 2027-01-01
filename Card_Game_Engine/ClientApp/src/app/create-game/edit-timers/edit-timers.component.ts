import {Component, inject} from '@angular/core';
import {DecimalPipe} from '@angular/common';
import {FormsModule} from '@angular/forms';
import {MatCheckbox} from '@angular/material/checkbox';
import {MAT_DIALOG_DATA, MatDialog, MatDialogRef} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {DialogHeaderComponent} from '../../_reusable-components/dialog-header/dialog-header.component';
import {LookPickComponent} from '../../_reusable-components/look-pick/look-pick.component';
import {PositionsSelectorModalComponent} from '../../_reusable-components/parameter/positions-selector-modal/positions-selector-modal.component';
import {everyRule} from '../../_reusable-components/rule/namespace/rule-items';
import {TriggerParameterEnum} from '../../_reusable-components/parameter/namespace/enums/parameter.enums';
import {TriggerEnum} from '../../_reusable-components/trigger/namespace/enums/trigger.enum';
import {LOOKS} from '../../shared/card-values/looks';
import {PALETTES, Palette} from '../../shared/card-values/model';
import {UsedInComponent} from '../../shared/components/used-in/used-in.component';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {NameFormDirective} from '../../shared/directives/name-form.directive';
import {CsvToIntSet} from '../../shared/functions/global';
import {NameUsesService} from '../../shared/services/name-uses.service';
import {NO_SOUND} from '../../shared/services/sound.service';
import {ThemeService} from '../../shared/services/theme.service';
import {TABLE_LOOKS} from '../../shared/table-value/table-value';
import {TIMER_ROOMS, TIMER_SIZES, TimerRoom, roomAt, sizeOf, timerLook} from '../../shared/table-value/draw-timer';
import {placeOf, TimerDefinition, TimerPlace, USUAL_LAST, USUAL_LOOK} from '../../shared/table-value/timers';
import {listed, momentsOf, momentWords, stepsSayTheTime, whyNever} from '../../shared/table-value/time-left';
import {timeWords} from '../../shared/table-value/timer-times';
import {isShort, SHORT_UNDER, shortProblem, shortSays} from '../../shared/table-value/short-timers';
import {FigurePickComponent} from '../edit-deck/card-shows/figure-pick/figure-pick.component';
import {DraftPage, indexOfThing, unchangedSince} from '../namespace/classes/draft-page';
import {copyName} from '../namespace/classes/name-changes';
import {blankTimer, NAME_CREATORS} from '../namespace/classes/name-creators';
import {TimerSampleComponent} from './timer-sample.component';
import {TimerStageComponent} from './timer-stage.component';
import {WholeTextDirective} from '../../shared/directives/whole-text.directive';

export interface EditTimersData {
  timers: TimerDefinition[];
  /** The rules of the game, to say what a timer's end does. */
  rules: any[];
  /** The cells' names, by number. */
  labels: Record<number, string>;
}

export interface EditTimersResult {
  timers: TimerDefinition[];
}

/** Ready-made ones to start from. */
const EXAMPLES: { name: string, about: string, timer: Partial<TimerDefinition> }[] = [
  {name: 'Turn clock', about: 'One clock in the turn bar, started for the player whose turn it is', timer: {name: 'Turn_Clock', time: '30'}},
  {name: 'Chess clock', about: 'Each player has their own time for the whole game', timer: {name: 'Time_Bank', time: '300', each: true, look: 'digital'}},
  {name: 'Sand timer', about: 'An hourglass in the middle of the table', timer: {name: 'Sand', time: '60', place: 'middle', look: 'hourglass'}},
  {name: 'Game step', about: 'A game that goes on by itself: at its end a rule does one step and starts it again', timer: {name: 'Step', time: '0.5'}},
];

const PLACES: { id: TimerPlace, name: string, about: string }[] = [
  {id: 'turn bar', name: 'The turn bar', about: 'Beside whose turn it is.'},
  {id: 'player', name: 'At its player', about: 'Beside the name of the player it runs for, on the table and in the players\' list.'},
  {id: 'middle', name: 'The middle of the table', about: 'Large, over the board. It never takes a click.'},
  {id: 'cell', name: 'A cell', about: 'It lies on one cell of the board.'},
  {id: 'hidden', name: 'Nowhere', about: 'It runs unseen and makes no sound: only its end counts.'},
];

/**
 * v0.60: the game's timers: what each is called, how long it runs, whose it is, where it is shown and how it looks. What
 * starts it and what its end does is written in the rules (Start Timer, and "Runs when: <timer> ends").
 */
@Component({
  selector: 'app-edit-timers',
  imports: [WholeTextDirective, FormsModule, MatCheckbox, MatIcon, MatTooltip, DialogHeaderComponent, LookPickComponent, UsedInComponent, FormulaInkDirective, NameFormDirective,
    FigurePickComponent, TimerSampleComponent, TimerStageComponent, DecimalPipe],
  templateUrl: './edit-timers.component.html',
  styleUrl: './edit-timers.component.scss',
})
export class EditTimersComponent implements DraftPage {
  readonly data = inject<EditTimersData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<EditTimersComponent, EditTimersResult>>(MatDialogRef);
  private readonly dialog = inject(MatDialog);
  private readonly uses = inject(NameUsesService);
  /** Less motion: the pictures stand still. */
  readonly still = inject(ThemeService).still;

  /** What the page edits (the bar under the page watches it for changes that are not applied). */
  readonly settings: { timers: TimerDefinition[] } = {timers: JSON.parse(JSON.stringify(this.data.timers ?? []))};
  readonly examples = EXAMPLES;
  readonly places = PLACES;
  readonly sizes = TIMER_SIZES;
  readonly usualLast = USUAL_LAST;
  readonly palettes = Object.entries(PALETTES).map(([name, colors]) => ({name, colors}));
  readonly looks = TABLE_LOOKS.map(id => ({id, name: LOOKS[id].name, about: LOOKS[id].text}));
  /** The timer whose looks are open to choose from. */
  choosing: TimerDefinition | null = null;

  get timers() {
    return this.settings.timers;
  }

  // ---- What the page says of a timer ----

  /** Its seconds as a plain number (null: a formula says it, or nothing is written). */
  seconds(timer: TimerDefinition): number | null {
    const text = String(timer.time ?? '').trim().replace(',', '.');
    return /^\d+(\.\d+)?$/.test(text) ? Number(text) : null;
  }

  timeSays(timer: TimerDefinition): string {
    const seconds = this.seconds(timer);
    if (!String(timer.time ?? '').trim()) return 'Say how many seconds it runs.';
    if (this.bySteps(timer)) return 'Not used: every step that starts it says how long it runs.';
    if (this.isShort(timer)) return shortSays(seconds!);
    return seconds === null ? 'Seconds, worked out when it starts. "me" is the player it starts for.' : seconds > 0 ? timeWords(seconds)
      : timer.hostSets === false ? 'With 0 seconds it never starts.' : 'No limit: it runs only when the host chooses a time in the lobby.';
  }

  /** Only the steps that start it say how long it runs, so the host has no other time to choose. */
  bySteps = (timer: TimerDefinition): boolean => stepsSayTheTime(timer, this.data.rules);

  /** Whether the host can be asked for another time (v0.61: not of a short timer's own time, which no player knows of). */
  hostHasAWord(timer: TimerDefinition): boolean {
    const seconds = this.seconds(timer);
    return seconds !== null && (seconds === 0 ? !this.bySteps(timer) : seconds >= SHORT_UNDER);
  }

  /** v0.61: it runs less than a second: nobody sees or hears it, and the host isn't asked for another time. */
  isShort = (timer: TimerDefinition): boolean => isShort(timer, this.data.rules);
  /** Too short, or nobody could answer in it. */
  timeProblem = (timer: TimerDefinition): string | null => shortProblem(timer, this.data.rules);

  /** (The picture of a short one shows its look, for when it gets more time.) */
  lengthOf(timer: TimerDefinition): number {
    return !this.isShort(timer) && this.seconds(timer) || 30;
  }

  /** Changes whenever the timer does (its picture is drawn anew). */
  print = (timer: TimerDefinition) => JSON.stringify(timer);

  lookOf = (timer: TimerDefinition) => timerLook(timer).settings.look;
  lookName = (timer: TimerDefinition) => LOOKS[this.lookOf(timer)].name;
  placeOf = (timer: TimerDefinition): TimerPlace => this.isShort(timer) ? 'hidden' : placeOf(timer);
  roomOf = (timer: TimerDefinition): TimerRoom => roomAt(placeOf(timer));
  /** How big it may get where it stands, and how big it is there. */
  mostOf = (timer: TimerDefinition): number => TIMER_ROOMS[this.roomOf(timer)].most;
  sizeOf = (timer: TimerDefinition): number => sizeOf(timer, this.mostOf(timer));
  placeSays = (timer: TimerDefinition) => this.isShort(timer) ? 'With less than a second nobody could read it: it is shown nowhere and makes no sound.'
    : PLACES.find(p => p.id === placeOf(timer))!.about;

  /** What is heard of its last seconds, and by whom. */
  lastSays(timer: TimerDefinition): string {
    const heard = 'heard by the player it runs for, each of these seconds.';
    return placeOf(timer) !== 'hidden' ? `The sound is ${heard}`
      : timer.lastSound && timer.lastSound !== NO_SOUND ? `The sound is ${heard} So they know that something is about to happen.`
      : 'It makes no sound, unless you pick one. (As the limit of a question it is seen, and ticks as usual.)';
  }

  /** Places that make sense for it: one each player has can't all lie on one cell. */
  placesFor(timer: TimerDefinition) {
    return PLACES.filter(p => !timer.each || p.id !== 'cell' || placeOf(timer) === 'cell');
  }

  cellSays(timer: TimerDefinition): string {
    if (timer.cell == null) return 'Pick the cell…';
    const label = this.data.labels?.[timer.cell];
    return `Cell ${timer.cell}${label ? ` (${label})` : ''}`;
  }

  /** The rules that run at its end, by their numbers. */
  endsIn(timer: TimerDefinition): number {
    const named = (value: unknown) => String(value ?? '').trim();
    return [...everyRule(this.data.rules)].filter(rule => (rule?.triggers ?? []).some((t: any) => Number(t?.id) === TriggerEnum.TimerEnds
      && (t.parameters ?? []).some((p: any) => Number(p?.id) === TriggerParameterEnum.Timer
        && (named(p.value) === String(timer.id) || named(p.value).toLowerCase() === timer.name.trim().toLowerCase())))).length;
  }

  /** The moments before its end that start rules, and which of them it never comes to (its time was made shorter). */
  momentsOf(timer: TimerDefinition): { come: string, never: string[] } {
    const moments = momentsOf(timer, this.data.rules).map(m => ({words: momentWords(m), never: whyNever(timer, m, this.data.rules, 'the rule for it')}));
    return {come: listed(moments.filter(m => !m.never).map(m => m.words)), never: moments.flatMap(m => m.never ?? [])};
  }

  has(timer: TimerDefinition, part: 'shape' | 'icon'): boolean {
    return LOOKS[this.lookOf(timer)].parts.includes(part);
  }

  isColorless = (timer: TimerDefinition) => !!LOOKS[this.lookOf(timer)].colorless;
  settingsOf = (timer: TimerDefinition) => timerLook(timer).settings;
  isPalette = (timer: TimerDefinition, colors: Palette) => !!timer.colors && timer.colors.join() === colors.join();

  // ---- What it changes ----

  add(from: Partial<TimerDefinition> = {}) {
    const timer: TimerDefinition = {...blankTimer(''), ...JSON.parse(JSON.stringify(from)), id: this.nextId()};
    if (timer.name && this.names().some(n => n.toLowerCase() === timer.name.toLowerCase())) timer.name = copyName(timer.name, this.names());
    this.timers.push(timer);
  }

  private names = () => [...this.timers.map(t => t.name), ...this.uses.namesInUse(this.layNames)];
  private nextId = () => Math.max(0, ...this.timers.map(t => t.id)) + 1;

  duplicate(timer: TimerDefinition) {
    const copy: TimerDefinition = {...JSON.parse(JSON.stringify(timer)), id: this.nextId(), name: copyName(timer.name, this.names())};
    this.timers.splice(this.timers.indexOf(timer) + 1, 0, copy);
  }

  remove(timer: TimerDefinition) {
    if (this.uses.confirmRemove({kind: 'timer', id: timer.id, name: timer.name}, timer.name || 'This timer'))
      this.timers.splice(this.timers.indexOf(timer), 1);
  }

  move(timer: TimerDefinition, by: number) {
    const i = this.timers.indexOf(timer), j = i + by;
    if (j < 0 || j >= this.timers.length) return;
    [this.timers[i], this.timers[j]] = [this.timers[j], this.timers[i]];
  }

  setEach(timer: TimerDefinition, each: boolean) {
    const place = timer.place ? placeOf(timer) : null;
    timer.each = each;
    if (each && place === 'cell') delete timer.place;
  }

  setPlace(timer: TimerDefinition, place: TimerPlace) {
    timer.place = place;
    if (place === 'cell' && timer.cell == null) this.pickCell(timer);
  }

  pickCell(timer: TimerDefinition) {
    this.dialog.open(PositionsSelectorModalComponent, {
      data: {positions: CsvToIntSet(timer.cell == null ? '' : String(timer.cell)), single: true, pickOnly: true},
    }).afterClosed().subscribe(cells => {
      const cell = parseInt(String(cells ?? ''), 10);
      if (Number.isFinite(cell)) timer.cell = cell;
    });
  }

  setLook(timer: TimerDefinition, look: string) {
    timer.look = look;
    // (a shape or an icon belongs to the look it was picked for)
    delete timer.shape;
    delete timer.icon;
    this.choosing = null;
  }

  setColor(timer: TimerDefinition, index: number, color: string) {
    const colors = [...this.settingsOf(timer).colors];
    colors[index] = color;
    timer.colors = colors;
  }

  setLast(timer: TimerDefinition, text: string) {
    const last = parseFloat(text);
    timer.last = text.trim() === '' || !Number.isFinite(last) ? null : Math.max(0, last);
  }

  // ---- Names ----

  nameProblem(timer: TimerDefinition): string | null {
    return (timer.name ?? '').trim() ? this.nameTaken(timer) : 'Give it a name rules and formulas can call it by.';
  }

  /** One name, one thing: what already has this name. */
  private nameTaken(timer: TimerDefinition): string | null {
    return this.uses.nameTakenBy(timer.name, `/timers/${this.timers.indexOf(timer)}`, this.layNames);
  }

  private readonly layNames = (game: any) => game.timers = this.timers.map(t => ({name: t.name}));

  nameClash(): boolean {
    return this.timers.some(t => (t.name ?? '').trim() && !!this.nameTaken(t));
  }

  // ---- The page's draft ----

  draftGame(game: any) {
    game.timers = this.result().timers;
    if (!game.timers.length) delete game.timers;
  }

  addDraft(kind: string, item: any): string | null {
    if (kind !== 'timer') return null;
    this.timers.push(JSON.parse(JSON.stringify(item)));
    return 'timer:' + (this.timers.length - 1);
  }

  removeDraft(kind: string, item: any): boolean {
    const index = kind === 'timer' ? indexOfThing(this.timers, item) : -1;
    if (index < 0 || !unchangedSince(this.timers[index], item, NAME_CREATORS['timer'].essence!)) return false;
    this.timers.splice(index, 1);
    return true;
  }

  save() {
    if (this.timers.some(t => this.nameProblem(t))) return;
    this.dialogRef.close(this.result());
  }

  /** What Apply gives: what is as usual is left out, so a timer's file says only what the maker chose. */
  private result(): EditTimersResult {
    return {timers: this.timers.map(t => {
      const timer: TimerDefinition = {...t, name: (t.name ?? '').trim(), time: String(t.time ?? '').trim()};
      if (!timer.shownAs?.trim()) delete timer.shownAs;
      if (!timer.each) delete timer.each;
      if (timer.hostSets !== false || this.seconds(timer) === null) delete timer.hostSets;
      if (timer.place && placeOf(timer) === placeOf({...timer, place: null})) delete timer.place;
      if (placeOf(timer) !== 'cell') delete timer.cell;
      if (timer.look === USUAL_LOOK) delete timer.look;
      if (timer.size === 1) delete timer.size;
      if (timer.last === USUAL_LAST) delete timer.last;
      if (timer.lastPulse !== false) delete timer.lastPulse;
      for (const key of Object.keys(timer) as (keyof TimerDefinition)[]) if (timer[key] == null || timer[key] === '') delete timer[key];
      timer.name ??= '';
      return timer;
    })};
  }
}
