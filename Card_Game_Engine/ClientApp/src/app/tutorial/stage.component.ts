import {
  ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, input, linkedSignal, model, output, untracked, viewChild,
} from '@angular/core';
import {MatIcon} from '@angular/material/icon';
import {OPEN_GUIDE} from '../shared/places/open-guide';
import {Talk} from './chapter';
import {comeFrom} from './gifts';
import {COMMON} from './sam-says';
import {SamComponent} from './sam.component';
import {SamSoundComponent} from './sam-sound.component';
import {SamSoundService} from './sam-sound.service';
import {tellsHim} from './told';
import {WritesDirective} from './writes.directive';

/** v0.63: Sam in the middle, big, the page dimmed behind him: he tells something new, a few short pages at most. */
@Component({
  selector: 'app-sam-stage',
  imports: [SamComponent, SamSoundComponent, MatIcon, WritesDirective],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog #dialog (cancel)="$event.preventDefault()" (close)="stay()" (keydown.escape)="$event.preventDefault(); canSkip() && leave()" aria-labelledby="sam-stage-words" class="stage">
      <div class="stage-row">
        <app-sam #sam [mood]="page().mood ?? 'smile'" class="stage-sam"/>
        <div (click)="line.press($event)" class="bubble">
          @if (page().title; as title) { <h2>{{ title }}</h2> }
          <p #line="samWrites" [samWrites]="words()(page().say)" aria-live="polite" id="sam-stage-words">
            @for (line of lines(); track $index) { <span class="line">@if (line.part) {<b [class]="'of-' + line.part">{{ line.word }}</b>}{{ line.say }}</span> }
          </p>
          @if (page().picture; as picture) {
            <div [class]="'picture ' + picture.kind">
              @switch (picture.kind) {
                @case ('cards') {
                  @for (card of picture.cards; track $index) {
                    <span [class.back]="card === 'back'" [class.red]="card.endsWith('♥') || card.endsWith('♦')" class="playing">{{ card === 'back' ? '' : card }}</span>
                  }
                }
                @case ('list') {
                  @for (line of picture.lines; track line.say) { <div [class]="line.like ?? ''"><mat-icon>{{ line.icon }}</mat-icon>{{ line.say }}</div> }
                }
                @case ('board') {
                  <div [style.grid-template-columns]="'repeat(' + picture.cols + ', 76px)'" class="cells">
                    @for (cell of cellsOf(picture); track cell.id) {
                      <span [class]="'cell ' + (cell.what?.whose ?? '')"><small>{{ cell.id }}</small>{{ cell.what?.say }}</span>
                    }
                  </div>
                }
                @case ('rule') {
                  <div class="when"><b>{{ picture.words?.[0] ?? 'When' }}</b>{{ picture.when }}</div>
                  <mat-icon>arrow_forward</mat-icon>
                  <div class="does"><b>{{ picture.words?.[1] ?? 'Do' }}</b>{{ picture.does }}</div>
                }
                @case ('formula') {
                  @for (part of picture.parts; track $index) { <div class="part"><code>{{ part.code }}</code><span>{{ part.say }}</span></div> }
                }
              }
            </div>
          }
          @if (asksName() && last()) {
            <label class="sam-name">{{ says.nameAsked }}
              <input #typed (input)="name.set(typed.value)" (keydown.enter)="next()" [value]="name()" autocomplete="nickname" maxlength="24">
            </label>
            <p class="seen">{{ says.nameSeen }} <a href="what-we-keep" target="_blank">{{ says.whatWeKeep }}</a></p>
          }
          <div class="stage-buttons">
            <button (click)="next()" [disabled]="waitsForName()" autofocus class="sam-btn main" type="button">{{ says.go }}</button>
            @if (at() || canBack()) { <button (click)="back()" class="sam-btn quiet" type="button">{{ says.back }}</button> }
            @if (canSkip()) { <button (click)="leave()" class="sam-btn quiet" type="button">{{ says.skip }}</button> }
            @if (guide && page().more; as more) {
              <button (click)="guide(more)" class="sam-btn quiet more" type="button"><mat-icon>menu_book</mat-icon>{{ says.readMore }}</button>
            }
            @if (pages().length > 1) { <span class="where">{{ at() + 1 }} / {{ pages().length }}</span> }
          </div>
        </div>
      </div>
      <app-sam-sound/>
    </dialog>`,
  styles: `
    .stage { width: 100vw; height: 100vh; max-width: none; max-height: none; margin: 0; padding: 0; border: 0; background: rgba(8, 5, 3, .62); color: var(--text); }
    .stage[open] { display: grid; place-items: center; }
    .stage::backdrop { background: none; }
    .stage-row { display: flex; align-items: center; gap: 26px; width: min(860px, 94vw); }
    .stage-sam { flex: none; width: 150px; }
    .bubble { position: relative; flex: 1; padding: 26px 30px 22px; border: 1px solid var(--border-strong); border-radius: 22px; background: var(--surface-1); box-shadow: 0 18px 50px rgba(0, 0, 0, .45); }
    .bubble::before {
      content: ''; position: absolute; left: -11px; top: 50%; width: 20px; height: 20px; background: var(--surface-1);
      border: solid var(--border-strong); border-width: 0 0 1px 1px; transform: translateY(-50%) rotate(45deg);
    }
    h2 { margin: 0 0 6px; font: 600 26px/1.2 var(--font-display, serif); }
    p { margin: 0; font-size: 19px; line-height: 1.45; }
    .line { display: block; }
    .line b { color: #1a68b0; }
    .line b.of-do { color: #1e7a3c; }
    :host-context(.dark-theme) .line b { color: #62b4ff; }
    :host-context(.dark-theme) .line b.of-do { color: #7fdc90; }
    .picture { margin: 18px 0 0; }
    .cards { display: flex; gap: 14px; }
    .playing { display: grid; place-content: center; width: 66px; height: 92px; border: 2px solid #534ab7; border-radius: 9px; background: #fffdf8; color: #26215c; font-size: 25px; font-weight: 600; }
    .playing.red { color: #c22f3f; }
    .playing.back { background: repeating-linear-gradient(45deg, #534ab7 0 6px, #6a61cf 6px 12px); border-color: #fffdf8; }
    .list div { display: flex; align-items: center; gap: 12px; padding: 5px 0; font-size: 17px; }
    .list mat-icon { color: var(--accent); }
    .list .error mat-icon { color: #e53935; }
    .list .warning mat-icon { color: #fb8c00; }
    .cells { display: grid; gap: 6px; }
    .cell { position: relative; display: grid; place-content: center; height: 62px; border: 2px solid var(--border-strong); border-radius: 9px; background: var(--surface-2); font-weight: 600; }
    .cell small { position: absolute; left: 7px; top: 4px; color: var(--text-muted); font-weight: 400; }
    .cell.mine { border-color: #62b4ff; } .cell.his { border-color: #ff8595; } .cell.nobody { border-style: dashed; }
    .rule { display: flex; align-items: center; gap: 12px; }
    .when, .does { padding: 10px 16px; border-left: 4px solid #62b4ff; border-radius: 9px; background: var(--surface-2); font-size: 17px; }
    .does { border-color: #7fdc90; }
    .formula { display: flex; flex-wrap: wrap; align-items: stretch; gap: 8px; }
    .part { display: flex; flex-direction: column; align-items: center; gap: 6px; }
    .part code { padding: 10px 14px; border: 2px solid var(--border-strong); border-radius: 9px; background: var(--surface-2); color: var(--text); font: 600 20px/1.2 var(--font-mono, Consolas, monospace); }
    .part span { max-width: 170px; color: var(--text-muted); font-size: 15px; line-height: 1.3; text-align: center; }
    .part:only-child span { max-width: none; }
    .rule b { display: block; font-size: 13px; color: var(--text-muted); }
    .sam-name { margin-top: 18px; }
    .seen { margin-top: 8px; color: var(--text-muted); font-size: 14px; }
    .seen a { color: inherit; }
    .stage-buttons { display: flex; align-items: center; flex-wrap: wrap; gap: 10px; margin-top: 22px; }
    .quiet { background: none; border-color: transparent; color: var(--text-muted); }
    .more { display: inline-flex; align-items: center; gap: 6px; }
    .where { margin-left: auto; color: var(--text-muted); font-size: 14px; }
    @media (max-height: 640px) { .picture { margin-top: 10px; } .stage-sam { width: 110px; } }`,
})
export class SamStageComponent {
  readonly pages = input.required<readonly Talk[]>();
  /** Fills the names in ("{name}"). */
  readonly words = input.required<(text: string) => string>();
  readonly asksName = input(false);
  readonly name = model('');
  /** Where Sam comes from (his strip). */
  readonly from = input<DOMRect | null>(null);
  readonly still = input(false);
  /** There is a step before this one; the player came back from the one after it (to the last page). */
  readonly canBack = input(false);
  readonly atEnd = input(false);
  /** The talk is over, or the player went back from its first page; where Sam stood then. */
  readonly done = output<DOMRect>();
  readonly goesBack = output<DOMRect>();

  protected readonly says = COMMON;
  protected readonly guide = inject(OPEN_GUIDE);
  protected readonly at = linkedSignal(() => this.atEnd() ? this.pages().length - 1 : 0);
  protected readonly page = computed(() => this.pages()[Math.min(this.at(), this.pages().length - 1)]);
  /** What he says, line by line; in front of a rule the words When and Do stand out as they do in it. */
  protected readonly lines = computed(() => this.words()(this.page().say).split('\n').map(line => {
    const [, word, say] = this.page().picture?.kind === 'rule' && line.match(/^(When|Do)(:.*)$/) || ['', '', line];
    return {word, say, part: word.toLowerCase()};
  }));
  protected readonly last = computed(() => this.at() >= this.pages().length - 1);
  protected readonly canSkip = computed(() => !this.last() && !this.asksName());
  protected readonly waitsForName = computed(() => this.asksName() && this.last() && !this.name().trim());

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly sam = viewChild.required('sam', {read: ElementRef});

  private readonly sounds = inject(SamSoundService);

  constructor() {
    effect(() => {
      const {say, mood} = this.page();
      untracked(() => this.sounds.say(this.words()(say), mood ?? 'smile'));
    });
    effect(() => {
      const dialog = this.dialog().nativeElement;
      if (dialog.open) return;
      dialog.showModal();
      comeFrom(this.sam().nativeElement, this.from(), this.still());
    });
  }

  protected cellsOf(picture: Extract<Talk['picture'], { kind: 'board' }>) {
    return Array.from({length: picture.cols * picture.rows}, (_, id) => ({id, what: picture.cells[id]}));
  }

  /** (A browser may close a dialog although nobody agreed.) */
  protected stay() {
    if (!this.gone) this.dialog().nativeElement.showModal();
  }
  private gone = false;

  protected next() {
    if (this.waitsForName()) return;
    if (!this.last()) return this.at.update(at => at + 1);
    this.leave();
  }

  protected back() {
    if (this.at()) this.at.update(at => at - 1); else this.goesBack.emit(this.sitsDown());
  }

  /** (Whoever skips the first talk still gives his name.) */
  protected leave() {
    if (this.asksName() && (!this.last() || this.waitsForName())) return this.at.set(this.pages().length - 1);
    if (this.asksName()) tellsHim();
    this.done.emit(this.sitsDown());
  }

  private sitsDown(): DOMRect {
    const box = this.sam().nativeElement.getBoundingClientRect();
    this.gone = true;
    this.dialog().nativeElement.close();
    return box;
  }
}
