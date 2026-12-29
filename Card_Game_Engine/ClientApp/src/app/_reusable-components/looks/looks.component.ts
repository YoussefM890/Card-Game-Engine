import {Component, DestroyRef, inject, input, signal, viewChild} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {MatDialog} from '@angular/material/dialog';
import {FormArray, FormBuilder, FormGroup, Validators} from '@angular/forms';
import {SelectOption} from '../../shared/models/classes/select-option';
import {ANIMATION_LINES, CHOICE_NAMES, SHOWN} from '../../shared/card-moves/animations';
import {shownAs} from '../../shared/card-moves/line-demo';
import {LANDS, LEAVES, MoveLook} from '../../shared/card-moves/looks';
import {meant} from '../../shared/card-moves/moves';
import {MakerFilesService} from '../../shared/files/maker-files.service';
import {isPickedName, nameOfPicked, namesPicked, PICKED_SETTINGS} from '../../shared/functions/picked-value';
import {EFFECTS, EffectKind, ENDINGS} from '../../shared/effects/library';
import {MakerEffectsService} from '../../shared/effects/maker-effects.service';
import {findEffect, kindOf, kindsOf, nameOfEffect} from '../../shared/effects/own-effects';
import {Ends} from '../../shared/effects/timing';
import {isColor} from '../../shared/table-look/table-look';
import {SignalRService} from '../../shared/services/signalr.service';
import {ThemeService} from '../../shared/services/theme.service';
import {Parameter} from '../parameter/namespace/classes/parameter';
import {ActionParameterEnum} from '../parameter/namespace/enums/parameter.enums';
import {ParameterComponent} from '../parameter/parameter.component';
import {cellLabelsOf, describeCells} from '../_namespace/sentence';
import {EffectEditorComponent, EffectEditorData, EffectEditorResult} from './effect-editor.component';
import {EffectStageComponent} from './effect-stage.component';
import {LineStageComponent} from './line-stage.component';
import {LookStageComponent} from './look-stage.component';

/** How a step's cards leave, travel and land: only for cards one sees moving. */
const WAYS: unknown[] = [ActionParameterEnum.Leaves, ActionParameterEnum.Travels, ActionParameterEnum.Lands];

/**
 * v0.56: a step's looks (the settings the engine marks as "look": they never change the rules) as one quiet chip,
 * "Look & sound: automatic", beside + Option. Opened, one row of choices per setting, each played on a small table. What
 * there is to choose comes from the engine's catalog, so a step or a look added there shows here by itself.
 *
 * v0.57: a look that is one of a long list, or a formula (a message's color, icon and sound), has its own box in its row.
 *
 * v0.59: a step that changes a value may have an effect: "+ Effect" until it has one. The effect's own rows come with it,
 * each only where it means something (who attacks, for an attack), and it plays on the game's own cards.
 *
 * v0.61: a step of the cards first says how it is shown: as the whole game (Look & sound, Animations & sounds), or in a way of
 * its own. One that says how its cards leave, travel or land has a way of its own too, so it reads as Normal.
 */
@Component({
  selector: 'app-looks',
  imports: [LookStageComponent, LineStageComponent, EffectStageComponent, ParameterComponent],
  template: `
    <button (click)="toggle()" [attr.aria-expanded]="open()" [class.set]="chosen.length" class="looks-chip" type="button"
            [title]="title">@if (plus) {+ Effect} @else {{{ heading }}: @for (one of chosen; track one.of) {@if (!$first) {<span> · </span>}@if (one.color) {<i [style.background]="one.color" class="dot"></i>}{{ one.words }}} @empty { {{ usualWord }} }}</button>
    @if (open()) {
      <div class="looks-panel">
        <div [class.no-stage]="!movesCards && !effect && !line()" class="looks-layout">
          <div class="rows">
            @for (row of rows; track row.id) {
              <div [attr.aria-label]="row.display" class="look-row" role="group">
                <span class="look-name">{{ row.display }}</span>
                @if (row.picker || !optionsOf(row).length) {
                  <app-parameter [availableParameters]="one(row)" asks="" [parameterForm]="boxOf(row)" [siblings]="settings()" class="look-box"></app-parameter>
                } @else {
                  <span class="look-choices">
                    @for (option of optionsOf(row); track option.value) {
                      <button (click)="choose(row, option)" [attr.aria-pressed]="isChosen(row, option)" [title]="option.description ?? ''"
                              type="button">{{ option.display }}</button>
                    }
                  </span>
                }
                <span class="look-says">{{ says(row) }}</span>
              </div>
            }
          </div>
          @if (movesCards) {
            <app-look-stage></app-look-stage>
          } @else if (line()) {
            <app-line-stage></app-line-stage>
          }
          @if (effect; as kind) {
            <app-effect-stage [kind]="kind.id" class="effect-stage"></app-effect-stage>
          }
          <div class="look-buttons">
            @if (movesCards || effect || line()) {
              <button (click)="play()" type="button">Play it</button>
            }
            @if (own; as one) {
              <button (click)="edit(one.id)" class="quiet" type="button">{{ 'Change ' + one.effect.name }}</button>
            } @else if (canKeep) {
              <button (click)="edit()" class="quiet" title="Give it a name, so other steps can use it too" type="button">Keep as my own</button>
            }
            @if (chosen.length) {
              <button (click)="clear()" class="quiet" type="button">{{ onValue ? 'No effect' : line() ? 'As the game' : 'Back to ' + usualWord }}</button>
            }
            <button (click)="open.set(false)" class="quiet" type="button">Close</button>
          </div>
        </div>
      </div>
    }
  `,
  styles: `
    :host { display: contents; }

    button {
      min-height: 30px;
      padding: 3px 11px;
      border: 1px solid var(--chip-border);
      border-radius: 15px;
      background: var(--chip-bg);
      color: var(--chip-text);
      font: 600 12px var(--font-body);
      cursor: pointer;

      &:hover { border-color: var(--accent); }

      &[aria-pressed=true] {
        border-color: var(--accent);
        background: var(--accent);
        color: var(--on-accent, #fff);
      }
    }

    // Beside "+ Option", drawn like it (themes/_rules.scss)
    .looks-chip {
      order: 2;
      border: 1px dashed color-mix(in srgb, var(--cat-block-text) 50%, transparent);
      background: transparent;
      color: var(--cat-block-text);
      opacity: .8;

      &:hover, &.set, &[aria-expanded=true] { opacity: 1; }
      &.set { border-style: solid; border-color: var(--accent); }
    }

    .looks-panel {
      order: 2;
      flex: 0 0 100%;
      min-width: 0;
      box-sizing: border-box;
      padding: 12px;
      border: 1px solid color-mix(in srgb, var(--cat-block-text) 22%, transparent);
      border-radius: 12px;
      container: looks-panel / inline-size;
    }

    .looks-layout { display: grid; grid-template-columns: minmax(0, 1fr) minmax(190px, 300px); gap: 10px 16px; }
    .looks-layout.no-stage { grid-template-columns: minmax(0, 1fr); }
    .look-box { max-width: 460px; }
    .dot { display: inline-block; width: 10px; height: 10px; margin-right: 4px; border-radius: 50%; vertical-align: -1px; }
    .rows { display: grid; gap: 10px; align-content: start; min-width: 0; }
    .look-row { display: grid; gap: 4px; }
    .look-name { color: var(--cat-block-text); font: 700 12px var(--font-body); }
    .look-says { color: var(--cat-block-text); font: 12px/1.35 var(--font-body); opacity: .75; }
    .look-choices, .look-buttons { display: flex; flex-wrap: wrap; gap: 6px; }
    .look-buttons { grid-column: 1 / -1; }
    .quiet { background: transparent; border-color: transparent; color: var(--cat-block-text); }

    // By the panel's own width: a step deep inside other blocks is narrow in a wide window too
    @container looks-panel (max-width: 520px) {
      .looks-layout { grid-template-columns: minmax(0, 1fr); }
      app-look-stage, app-line-stage, .effect-stage { order: -1; } // in sight while choosing
    }

    @media (pointer: coarse) {
      button { min-height: 40px; border-radius: 20px; padding: 6px 14px; }
    }
  `,
})
export class LooksComponent {
  private fb = inject(FormBuilder);
  private readonly theme = inject(ThemeService);
  private readonly signalr = inject(SignalRService);

  /** The step's settings that are looks, from the catalog. */
  readonly looks = input.required<Parameter[]>();
  /** The step's settings as the form keeps them (automatic = not there). */
  readonly settings = input.required<FormArray>();
  /** v0.61: what its cards do, as Look & sound names it (card.move); null: they do nothing. */
  readonly line = input<string | null>(null);

  private readonly maker = inject(MakerFilesService);
  private readonly destroyRef = inject(DestroyRef);

  readonly open = signal(false);
  private readonly stage = viewChild(LookStageComponent);
  private readonly lineStage = viewChild(LineStageComponent);
  private readonly effectStage = viewChild(EffectStageComponent);
  private readonly effects = inject(MakerEffectsService);
  private readonly dialog = inject(MatDialog);

  /** v0.59: this step changes a value and may have an effect. */
  get onValue(): boolean {
    return this.looks().some(p => p.key === 'effect');
  }

  /** The step's effect as written; Show Animation has it as a setting of its own. */
  private get effectValue(): string {
    return String(this.settings().controls.find(c => c.value?.id === PICKED_SETTINGS.effect || c.value?.id === PICKED_SETTINGS.animation)?.value?.value ?? '').trim();
  }

  /** What it plays (the first of those a formula may give); null: no effect. */
  get effect(): EffectKind | null {
    return this.effectValue ? kindsOf(this.effects.effects, this.effectValue)?.[0] ?? null : null;
  }

  /** The game's own effect it has. */
  get own() {
    return isPickedName(this.effectValue) ? findEffect(this.effects.effects, this.effectValue) : null;
  }

  /** A color, words, a sound or a speed of its own is worth a name. */
  get canKeep(): boolean {
    return !!this.effect && isPickedName(this.effectValue) && this.looks().some(p => this.ofOwn(p) && this.valueOf(p) !== this.usual(p));
  }

  private ofOwn = (look: Parameter): boolean => ['color', 'sound', 'effectText', 'speed'].includes(look.key ?? '');

  /** Nothing is chosen yet on a step that changes a value: the chip only offers it. */
  get plus(): boolean {
    return this.onValue && !this.chosen.length;
  }

  /** The rows that mean something now; one that is set stays, so it can be taken away. */
  get rows(): Parameter[] {
    const kinds = this.effectValue && this.effectValue !== 'none' ? kindsOf(this.effects.effects, this.effectValue) : [];
    const flies = !this.line() || ([SHOWN.usual, SHOWN.fast] as number[]).includes(this.shownNow);
    const next = this.looks().filter(look => WAYS.includes(look.id) ? flies : !look.ofEffect || this.valueOf(look) !== this.usual(look) || (kinds === null
      ? true : kinds.length > 0 && (look.key === 'attacker' ? kinds.some(k => k.from) : look.key === 'ends' ? kinds.some(k => k.ends) : true)));
    if (next.length !== this.shown.length || next.some((look, i) => look !== this.shown[i])) this.shown = next;
    return this.shown;
  }

  private shown: Parameter[] = [];

  /** Only a step that moves cards has something to play on the small table. */
  get movesCards(): boolean {
    return this.looks().some(p => p.key === 'travels');
  }

  /** What the chip is called: most steps have a sound beside their looks, two cards that swap have only that. */
  get heading(): string {
    const sounds = this.looks().filter(p => p.picker === 'sound').length;
    return this.onValue ? 'Effect' : !sounds ? 'Looks' : sounds === this.looks().length ? 'Sound' : 'Look & sound';
  }

  /** What the cards of a step do is shown as in the whole game when nothing is chosen; how a message looks is as usual. */
  get usualWord(): string {
    return this.line() ? 'as the game' : 'usual';
  }

  /** v0.61: how it is shown (SHOWN; 0: as the game). */
  private get shownNow(): number {
    const own = this.looks().find(look => look.id === ActionParameterEnum.CardAnimation);
    return own ? Number(this.valueOf(own)) || 0 : 0;
  }

  /** What the game chose for what this step's cards do (null: the app's way). */
  private get byGame(): string | null {
    const line = ANIMATION_LINES.find(one => one.id === this.line()), choice = this.signalr.createGameForm?.get('appearance')?.value?.animations?.[this.line() ?? ''];
    return line?.choices.includes(choice) ? choice : null;
  }

  get title(): string {
    return (this.onValue ? 'What the change looks like: an attack, a hit, a heal.' : this.movesCards ? 'How the cards move on the table and what is heard.'
      : this.line() ? 'What one sees and hears of it.' : this.heading === 'Sound' ? 'What is heard.' : 'How it looks.') + ' The rules don\'t change.';
  }

  optionsOf(look: Parameter): SelectOption[] {
    return Array.isArray(look.args) ? look.args : [];
  }

  /** What is chosen, in words, for the chip. */
  get chosen(): { of: number, words: string, color?: string }[] {
    return this.looks().map(look => {
      const value = this.valueOf(look);
      return {of: look.id, words: this.wordsFor(look, value), color: look.picker === 'color' && isColor(value) ? value : undefined};
    }).filter(one => one.words);
  }

  private wordsFor(look: Parameter, value: string): string {
    if (value === this.usual(look)) return '';
    // (a way to leave, travel or land says it already)
    if (look.id === ActionParameterEnum.CardAnimation && Number(value) === SHOWN.usual && this.looks().some(one => WAYS.includes(one.id) && this.valueOf(one) !== this.usual(one))) return '';
    if (look.key === 'effect') return isPickedName(value) ? nameOfEffect(this.effects.effects, value) : 'effect by a formula';
    if (look.key === 'ends' && isPickedName(value)) return ENDINGS.find(one => one.id === value)?.name.toLowerCase() ?? value;
    if (look.key === 'attacker') return `from ${/^[\d,\s]+$/.test(value) ? describeCells(value, cellLabelsOf(this.signalr.createGameForm?.value?.grid)) : value}`;
    if (look.key === 'effectText') return value === 'none' ? 'no words' : `“${value}”`;
    if (look.picker) return isPickedName(value) ? nameOfPicked(look.picker, value, this.maker.files) : `${look.display.toLowerCase()} by a formula`;
    const words = this.optionsOf(look).find(o => String(o.value) === value)?.display.toLowerCase() ?? value;
    return words === 'yes' || words === 'no' ? `${look.display.toLowerCase()}: ${words}` : words;
  }

  /**
   * What the choice of a row does, in one line (a phone shows no tooltips): the engine's words for it. "Automatic" says
   * what it comes to beside the other rows' choices.
   */
  says(look: Parameter): string {
    if (look.key === 'effect' && this.effect) return this.effect.text + '. The number changes as it touches.';
    if (look.picker || !this.optionsOf(look).length) return look.description ?? '';
    if (look.id === ActionParameterEnum.CardAnimation && !this.shownNow)
      return `As the whole game does it (Look & sound): ${this.byGame ? CHOICE_NAMES[this.byGame] : 'the app\'s way'}.`;
    const text = (value: string) => this.optionsOf(look).find(o => String(o.value) === value)?.description || look.description || '';
    const value = this.valueOf(look), comesTo = String(meant(this.look())[look.key as keyof MoveLook] ?? value);
    return comesTo === value ? text(value) : `What fits: ${text(comesTo).replace(/^./, first => first.toLowerCase())}`;
  }

  isChosen(look: Parameter, option: SelectOption): boolean {
    return String(option.value) === this.valueOf(look);
  }

  /** What a box of its own offers: just this setting (the same list each time, so the box isn't set up anew). */
  one(look: Parameter): Parameter[] {
    if (!this.alone.has(look)) this.alone.set(look, [look]);
    return this.alone.get(look)!;
  }

  private readonly alone = new WeakMap<Parameter, Parameter[]>();
  private readonly watched = new WeakSet<FormGroup>();
  /** The boxes with nothing in them: not among the step's settings, so a message nobody dressed up stays as it was. */
  private readonly empty = new Map<number, FormGroup>();

  /** The setting behind a box: the step's own one, or an empty one that joins the step as soon as something is in it. */
  boxOf(look: Parameter): FormGroup {
    const own = this.settings().controls.find(c => c.value?.id === look.id) as FormGroup | undefined;
    const box: FormGroup = own ?? this.empty.get(look.id) ?? this.fb.group({id: [look.id, Validators.required], value: ['', Validators.required]});
    if (own) this.empty.delete(look.id);
    else this.empty.set(look.id, box);
    if (!this.watched.has(box)) {
      this.watched.add(box);
      box.get('value')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(value => {
        this.keep(box, value);
        if (this.open() && look.key !== 'effectText' && look.key !== 'attacker') setTimeout(() => this.show());
      });
    }
    return box;
  }

  private keep(box: FormGroup, value: unknown) {
    const settings = this.settings(), at = settings.controls.indexOf(box), empty = value == null || String(value).trim() === '';
    if (empty === at < 0) return;
    if (empty) {
      this.empty.set(box.value.id, box);
      settings.removeAt(at);
    } else {
      settings.push(box);
    }
    settings.markAsDirty();
  }

  /** How the cards left, travelled and landed before an animation without all that was tried. */
  private waysBefore: string[] | null = null;

  choose(look: Parameter, option: SelectOption) {
    const value = String(option.value), animation = this.looks().find(one => one.id === ActionParameterEnum.CardAnimation);
    const flies = (animation: number) => ([SHOWN.usual, SHOWN.fast] as number[]).includes(animation), ways = this.looks().filter(one => WAYS.includes(one.id));
    if (look === animation && !flies(Number(value))) {
      // Nothing flies, or it is the game's way: how its cards leave, travel and land isn't its own any more (but is known
      // again when the maker only tried this)
      if (ways.some(one => this.valueOf(one) !== this.usual(one))) this.waysBefore = ways.map(one => this.valueOf(one));
      ways.forEach(one => this.set(one, this.usual(one)));
    } else if (look === animation && !flies(this.shownNow) && this.waysBefore) {
      ways.forEach((one, i) => this.set(one, this.waysBefore![i]));
    } else if (animation && WAYS.includes(look.id)) this.set(animation, String(this.shownNow || SHOWN.usual));
    this.set(look, value);
    this.show();
  }

  clear() {
    this.waysBefore = null;
    this.looks().forEach(look => this.set(look, this.usual(look)));
    this.show();
  }

  toggle() {
    this.open.update(open => !open);
    if (this.open()) setTimeout(() => this.show(false)); // once the table is there (nobody asked to hear it yet)
  }

  /** What was chosen plays by itself, unless this person wants nothing to move (then only when they ask for it). */
  private show(heard = true) {
    if (!this.theme.still) this.play(heard);
  }

  play(heard = true) {
    const shown = this.shownNow, sound = heard ? this.sound : undefined, choice = shown ? null : this.byGame;
    // (as the game: what the whole game shows, as the server works it out: Staging.cs)
    const look = choice === 'slams_down' ? {lands: LANDS.slams} : choice === 'fades' ? {leaves: LEAVES.fades, lands: LANDS.appears} : this.look();
    void this.stage()?.play(look, sound, shown || shownAs(choice));
    const line = this.line(), {sounds} = this.signalr.createGameForm?.get('appearance')?.value ?? {};
    if (line) void this.lineStage()?.play({
      line, choice: shown ? {[SHOWN.fast]: 'fast', [SHOWN.none]: 'none'}[shown] ?? null : choice, sounds: this.sound ? {...sounds, [line]: this.sound} : sounds, slower: 1,
    }, heard);
    const kind = this.effect, {own} = this;
    if (!kind) return;
    const said = (key: string) => {
      const look = this.looks().find(p => p.key === key), value = look ? this.valueOf(look) : '';
      return look && value !== this.usual(look) ? value : null;
    };
    const change = String(this.settings().controls.find(c => c.value?.id === 9)?.value?.value ?? ''), amount = /^\s*-?\d+\s*$/.test(change) ? change.trim().replace(/^(?=[1-9])/, '+') : kind.fits === 1 ? '+2' : '-2';
    const text = said('effectText') ?? own?.effect.text, ends = said('ends');
    void this.effectStage()?.play({
      kind: kind.id, color: said('color') ?? own?.effect.color, speed: said('speed') ?? own?.effect.speed, ends: (ends ? namesPicked(ends)[0] : null) as Ends | null,
      text: text === 'none' ? null : text?.replace(/\{\s*amount\s*\}/gi, amount).replace(/\{[^{}]*\}/g, '…') ?? (kind.only ? null : amount),
    });
  }

  /** v0.59: this step's effect gets a name, or the game's own one it has is changed (everywhere). */
  edit(id?: string) {
    const said = (key: string) => {
      const look = this.looks().find(p => p.key === key), value = look ? this.valueOf(look) : '';
      return look && value !== this.usual(look) ? value : null;
    };
    const was = this.own?.effect, looks = kindOf(this.effects.effects, this.effectValue)?.id ?? EFFECTS[0].id;
    const effect = id ? was! : {looks, color: said('color'), sound: said('sound'), text: said('effectText'), speed: said('speed')};
    this.dialog.open<EffectEditorComponent, EffectEditorData, EffectEditorResult>(EffectEditorComponent, {
      data: {id, effect, picker: this.onValue ? 'effect' : 'animation', amount: ''}, maxWidth: '96vw', autoFocus: false,
    }).afterClosed().subscribe(done => {
      if (!done?.id || id) return;
      // The step names it now: what it brings along isn't said twice
      const box = this.settings().controls.find(c => c.value?.id === PICKED_SETTINGS.effect || c.value?.id === PICKED_SETTINGS.animation);
      box?.get('value')!.setValue(done.id);
      this.looks().filter(this.ofOwn).forEach(look => this.set(look, this.usual(look)));
    });
  }

  /** What is chosen, as the moves read it. */
  private look(): MoveLook {
    return Object.fromEntries(this.looks().filter(one => !one.picker).map(one => [one.key!, Number(this.valueOf(one)) || 0]));
  }

  /** The sound it names (the first of those a formula may give). */
  private get sound(): string | undefined {
    const look = this.looks().find(p => p.picker === 'sound');
    return look && namesPicked(this.valueOf(look))[0];
  }

  private usual(look: Parameter): string {
    return look.picker || !this.optionsOf(look).length ? '' : String(look.defaultValue ?? '0');
  }

  private valueOf(look: Parameter): string {
    const given = (id: number) => this.settings().controls.find(c => c.value?.id === id)?.value?.value, value = given(look.id);
    if (value != null && value !== '') return String(value);
    // v0.61: one that says how its cards leave, travel or land has its own way (as every such step before had)
    if (look.id === ActionParameterEnum.CardAnimation && this.looks().some(one => WAYS.includes(one.id) && !['', '0'].includes(String(given(one.id) ?? '')))) return String(SHOWN.usual);
    return this.usual(look);
  }

  /** The engine's own choice is not written down, so a step nobody touched stays as it was. */
  private set(look: Parameter, value: string) {
    const settings = this.settings(), at = settings.controls.findIndex(c => c.value?.id === look.id);
    if (value === this.usual(look)) {
      if (at >= 0) settings.removeAt(at);
    } else if (at >= 0) settings.at(at).get('value')!.setValue(value);
    else settings.push(this.fb.group({id: [look.id, Validators.required], value: [value, Validators.required]}));
    settings.markAsDirty();
  }
}
