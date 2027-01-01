import {Component, effect, inject, input, output, signal, untracked} from '@angular/core';
import {FormGroup, FormsModule} from '@angular/forms';
import {MatIconModule} from '@angular/material/icon';
import {GameVariant, GameVariantsService} from '../../shared/services/game-variants.service';
import {MyGamesService} from '../../shared/services/my-games.service';
import {BuilderFeaturesService} from '../features/builder-features.service';
import {WholeTextDirective} from '../../shared/directives/whole-text.directive';

/**
 * The builder's variants bar (v0.43): which game is being edited (the game itself or one of its variants), a new
 * variant, and what the open variant changes. The builder below it always shows one full game.
 */
@Component({
  selector: 'app-variants-bar',
  standalone: true,
  imports: [WholeTextDirective, FormsModule, MatIconModule],
  styleUrls: ['./variants-bar.component.scss'],
  template: `
    @if (features.isOn('variants')) {
    <div [class.picking]="picking()" class="bar" data-focus="variants" role="group" aria-label="Variants of this game">
      @if (list.length > 0) {
        <span class="bar-label">Editing</span>
        <!-- Phones: one chip says which one is open and unfolds the others -->
        <button (click)="picking.set(!picking())" [attr.aria-expanded]="picking()" class="chip on pick" type="button">
          {{ current?.name ?? 'The game (' + (baseName || 'Standard') + ')' }}
          <mat-icon>{{ picking() ? 'expand_less' : 'expand_more' }}</mat-icon>
        </button>
        <div class="choices">
        <button (click)="open('')" data-place="variants.open:game" [attr.aria-pressed]="variants.editing() === ''" [class.on]="variants.editing() === ''"
                [disabled]="variants.busy()" class="chip" type="button">The game ({{ baseName || 'Standard' }})</button>
        @for (variant of list; track variant.id) {
          <button (click)="open(variant.id)" [attr.data-place]="'variants.open:' + variant.id" [attr.aria-pressed]="variants.editing() === variant.id"
                  [class.on]="variants.editing() === variant.id" [disabled]="variants.busy()" class="chip" type="button">{{ variant.name }}</button>
        }
        </div>
      }
      <button (click)="adding.set(!adding()); managing.set(false)" [attr.aria-expanded]="adding()" [class.wordless]="list.length > 0"
              aria-label="Add a variant" class="chip plain" data-place="variants.add" type="button"
              title="Another way to play this game: more players, teams, other rules. Only what differs from the game is saved.">
        <mat-icon>add</mat-icon> <span>Variant</span>
      </button>
      @if (list.length > 0) {
        <button (click)="toggleManage()" [attr.aria-expanded]="managing()" [attr.aria-label]="variants.editing() ? 'This variant' : 'Names'"
                class="chip plain wordless" data-place="variants.this" type="button">
          <mat-icon>tune</mat-icon> <span>{{ variants.editing() ? 'This variant' : 'Names' }}</span>
        </button>
      }
    </div>
    }

    @if (adding()) {
      <form (ngSubmit)="add()" class="panel vrow">
        <input appWholeText [(ngModel)]="newName" aria-label="Name of the new variant" autofocus data-place="variants.new-name" maxlength="40" name="newName"
               placeholder="3 players">
        <button [disabled]="!newName.trim() || variants.busy()" class="chip on" data-place="variants.create" type="submit">Add</button>
        <button (click)="adding.set(false)" class="chip plain" data-place="variants.cancel" type="button">Cancel</button>
        <span class="hint">It starts as a copy of what is on screen. Then change what differs: players, board, rules.</span>
      </form>
    }

    @if (variants.problems().length > 0) {
      <div class="panel bad" role="alert">
        @for (line of variants.problems(); track line) {
          <div>{{ line }}</div>
        }
      </div>
    }

    @if (current; as variant) {
      <div class="note" role="status">
        You are editing the variant "{{ variant.name }}". Edit it like any game: only what differs from the game is saved.
      </div>
      @if (variants.warnings().length > 0) {
        <div class="panel warn" role="status">
          <div>The game was changed where this variant changes it too. Check these:</div>
          @for (line of variants.warnings(); track line) {
            <div class="line">{{ line }}</div>
          }
        </div>
      }
    }

    @if (managing()) {
      <div class="panel">
        <label data-place="variants.names">The choice is called
          <input appWholeText (ngModelChange)="setText('variantsLabel', $event)" [ngModel]="form().get('variantsLabel')?.value" maxlength="24"
                 placeholder="Variant">
        </label>
        <label data-place="variants.game-name">The game itself is called
          <input appWholeText (ngModelChange)="setText('baseName', $event)" [ngModel]="baseName" maxlength="24" placeholder="Standard">
        </label>
        @if (current; as variant) {
          <label data-place="variants.names">This variant is called
            <input appWholeText (ngModelChange)="variants.rename(form(), variant.id, $event, variant.description ?? '')" [ngModel]="variant.name" maxlength="40">
          </label>
          <label data-place="variants.about">In a few words (optional)
            <input appWholeText (ngModelChange)="variants.rename(form(), variant.id, variant.name, $event)" [ngModel]="variant.description ?? ''" maxlength="120"
                   placeholder="Three hands, one more life">
          </label>
          <div class="vrow" data-place="variants.tools">
            <button (click)="showDiffers()" [disabled]="variants.busy()" class="chip plain" type="button"><mat-icon>difference</mat-icon> What differs</button>
            <button (click)="ask('back')" class="chip plain" type="button"><mat-icon>undo</mat-icon> Back to the game's</button>
            <button (click)="ask('independent')" class="chip plain" type="button"><mat-icon>call_split</mat-icon> Make independent</button>
            <button (click)="ask('delete')" class="chip plain" type="button"><mat-icon>delete</mat-icon> Delete variant</button>
          </div>
          @if (asking(); as what) {
            <div class="vrow confirm" role="alertdialog">
              <span>{{ questions[what] }}</span>
              <button (click)="confirm(what)" class="chip on" type="button">Yes</button>
              <button (click)="asking.set(null)" class="chip plain" type="button">No</button>
            </div>
          }
          @if (differs(); as lines) {
            <div class="differs">
              @if (lines.length === 0) {
                <div>Nothing differs yet: this variant plays exactly like the game.</div>
              }
              @for (line of lines; track line.part + line.text) {
                <div class="differs-line">
                  <span>{{ line.text }}</span>
                  <button (click)="backPart(line.part)" [disabled]="variants.busy()" class="chip plain small" type="button">Back to the game's</button>
                </div>
              }
            </div>
          }
        }
      </div>
    }
  `,
})
export class VariantsBarComponent {
  readonly form = input.required<FormGroup>();
  /** Another game is on screen now (a variant was opened, dropped or cut loose): the builder shows it afresh. */
  readonly shown = output<void>();
  /** The variant the room plays was opened (the host picked it in the lobby): shown afresh, nothing was edited. */
  readonly followed = output<void>();
  readonly variants = inject(GameVariantsService);
  private myGames = inject(MyGamesService);
  readonly features = inject(BuilderFeaturesService);

  readonly adding = signal(false);
  readonly managing = signal(false);
  /** Phones: the list of the game and its variants is unfolded. */
  readonly picking = signal(false);
  readonly asking = signal<'back' | 'independent' | 'delete' | null>(null);
  readonly differs = signal<{ part: string, text: string }[] | null>(null);
  newName = '';

  constructor() {
    // Back from the lobby (or after a reload): the builder opens the variant the room plays
    effect(() => {
      // Read busy too: a switch that arrives while a variant is being saved is followed once that is done
      if (this.variants.roomVariant() === null || this.variants.busy()) return;
      untracked(async () => {
        if (await this.variants.followRoom(this.form())) this.followed.emit();
      });
    });
  }

  /** A panel is open under the bar (the builder tucks its floating Board tab away meanwhile). */
  get panelOpen(): boolean {
    return this.adding() || this.managing();
  }

  readonly questions = {
    back: 'Drop everything this variant changes? It will play exactly like the game.',
    independent: 'Make this variant a game of its own? The builder then holds only that game, with no variants; the game it came from stays in My games if you saved it.',
    delete: 'Delete this variant?',
  };

  get list(): GameVariant[] {
    return this.variants.list(this.form());
  }

  get baseName(): string {
    return this.form().get('baseName')?.value ?? '';
  }

  get current(): GameVariant | undefined {
    return this.list.find(v => v.id === this.variants.editing());
  }

  toggleManage() {
    this.managing.set(!this.managing());
    this.adding.set(false);
    this.differs.set(null);
    this.asking.set(null);
  }

  setText(control: string, value: string) {
    this.form().get(control)?.setValue(value);
  }

  async open(id: string) {
    this.differs.set(null);
    this.asking.set(null);
    this.picking.set(false);
    if (await this.variants.open(this.form(), id)) this.shown.emit();
  }

  async add() {
    if (await this.variants.add(this.form(), this.newName)) {
      this.newName = '';
      this.adding.set(false);
      this.shown.emit();
    }
  }

  ask(what: 'back' | 'independent' | 'delete') {
    this.asking.set(this.asking() === what ? null : what);
  }

  async confirm(what: 'back' | 'independent' | 'delete') {
    this.asking.set(null);
    this.differs.set(null);
    if (what === 'back') await this.variants.backToTheGames(this.form());
    if (what === 'independent') {
      this.variants.makeIndependent(this.form());
      // A game of its own is a new entry in My games: the game it came from keeps its own
      this.myGames.startNew('built');
    }
    if (what === 'delete') this.variants.remove(this.form(), this.variants.editing());
    if (what !== 'back') this.managing.set(false);
    this.shown.emit();
  }

  async showDiffers() {
    this.differs.set(await this.variants.whatDiffers(this.form()));
  }

  async backPart(part: string) {
    if (await this.variants.backToTheGames(this.form(), part)) {
      this.shown.emit();
      await this.showDiffers();
    }
  }
}
