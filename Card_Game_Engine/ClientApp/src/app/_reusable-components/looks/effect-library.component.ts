import {AfterViewInit, Component, DestroyRef, ElementRef, inject, signal, viewChildren} from '@angular/core';
import {MAT_DIALOG_DATA, MatDialog, MatDialogContent, MatDialogRef} from '@angular/material/dialog';
import {MatIcon} from '@angular/material/icon';
import {EFFECTS, EffectName} from '../../shared/effects/library';
import {MakerEffectsService} from '../../shared/effects/maker-effects.service';
import {GameEffect, kindOf} from '../../shared/effects/own-effects';
import {ThemeService} from '../../shared/services/theme.service';
import {DialogHeaderComponent} from '../dialog-header/dialog-header.component';
import {EffectEditorComponent, EffectEditorData, EffectEditorResult} from './effect-editor.component';
import {EffectStageComponent, TriedEffect} from './effect-stage.component';

export interface EffectLibraryData {
  /** For a step that changes a value, or (animation) for Show Animation. */
  picker: string;
  value: string;
  /** How much the step changes ("-2"); empty: not known here. */
  amount: string;
}

interface Tile {
  id: string;
  name: string;
  text: string;
  tried: TriedEffect;
  own?: { effect: GameEffect, uses: number };
}

const EVERY_MS = 2600;

/**
 * v0.59: the library a step's effect is picked from: every tile plays on the game's own cards while it is on screen. First
 * what fits the step, then the game's own effects, then the rest.
 */
@Component({
  selector: 'app-effect-library',
  imports: [MatDialogContent, MatIcon, DialogHeaderComponent, EffectStageComponent],
  template: `
    <app-dialog-header [title]="data.picker === 'animation' ? 'Pick an animation' : 'Pick an effect'" icon="auto_awesome"></app-dialog-header>
    <mat-dialog-content class="content">
      <p class="muted">Only how it looks: the rules don't change. {{ data.picker === 'animation' ? '' : 'The number changes at the moment it touches.' }}</p>
      @for (group of groups(); track group.name) {
        <section>
          <h3>{{ group.name }}</h3>
          <div class="tiles">
            @for (tile of group.tiles; track tile.id) {
              <div [class.picked]="tile.id === data.value" class="tile">
                <button (click)="pick(tile.id)" [attr.aria-pressed]="tile.id === data.value" [attr.data-tile]="tile.id" class="pick" type="button">
                  <app-effect-stage [attr.data-of]="tile.id" [kind]="tile.tried.kind"></app-effect-stage>
                  <span class="name">{{ tile.name }}</span>
                  <span class="text">{{ tile.text }}</span>
                </button>
                @if (tile.own; as own) {
                  <button (click)="edit(tile.id, own.effect)" class="edit" type="button"><mat-icon>edit</mat-icon>{{ usedWords(own.uses) }}</button>
                }
              </div>
            }
            @if (group.own) {
              <button (click)="edit()" class="tile new" type="button"><mat-icon>add</mat-icon><span class="name">Make your own</span><span class="text">Your color, words, sound and speed, with a name</span></button>
            }
          </div>
        </section>
      }
    </mat-dialog-content>`,
  styles: `
    .content { display: grid; gap: 18px; width: 860px; max-width: 100%; }
    .muted { margin: 0; color: var(--text-muted); font-size: 13px; }
    h3 { margin: 0 0 8px; color: var(--text-faint); font: 700 12px var(--font-body); letter-spacing: .08em; text-transform: uppercase; }
    .tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(180px, 1fr)); gap: 12px; }
    .tile { display: flex; flex-direction: column; min-width: 0; border: 1px solid var(--border); border-radius: var(--radius-lg); background: var(--surface-1); color: var(--text); overflow: hidden; }
    .tile:hover, .tile.picked { border-color: var(--accent); }
    .tile.picked { background: color-mix(in srgb, var(--accent) 12%, var(--surface-1)); }
    .pick { display: grid; gap: 4px; align-content: start; flex: 1; padding: 8px 8px 12px; border: 0; background: none; color: inherit; font: inherit; text-align: center; cursor: pointer; }
    app-effect-stage { --stage-height: 112px; margin-bottom: 6px; }
    .name { font: 700 14px var(--font-body); }
    .text { color: var(--text-muted); font: 12px/1.35 var(--font-body); }
    .edit { display: flex; align-items: center; justify-content: center; gap: 6px; min-height: 36px; border: 0; border-top: 1px solid var(--border); background: none; color: var(--accent); font: 600 12px var(--font-body); cursor: pointer; }
    .edit mat-icon { width: 16px; height: 16px; font-size: 16px; }
    .new { align-items: center; justify-content: center; gap: 4px; min-height: 120px; padding: 12px; border-style: dashed; text-align: center; font: inherit; cursor: pointer; }
    .new mat-icon { color: var(--accent); }
    button:focus-visible { outline: 2px solid var(--accent); outline-offset: -2px; }
    @media (max-width: 600px) { .tiles { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
  `,
})
export class EffectLibraryComponent implements AfterViewInit {
  readonly data = inject<EffectLibraryData>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<EffectLibraryComponent, string>);
  private readonly dialog = inject(MatDialog);
  private readonly maker = inject(MakerEffectsService);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly destroyRef = inject(DestroyRef);
  private readonly still = inject(ThemeService).still;
  private readonly stages = viewChildren(EffectStageComponent, {read: EffectStageComponent});
  private readonly seen = new Set<string>();
  private watcher: IntersectionObserver | null = null;

  readonly groups = signal(this.sorted());

  /** What fits first: a loss is a blow, a gain is a heal; a step of its own points at something. */
  private sorted(): { name: string, tiles: Tile[], own?: boolean }[] {
    const {picker, amount} = this.data, only = picker === 'animation', gain = /^\s*[1-9]/.test(amount), loss = /^\s*-/.test(amount);
    const shown = amount && /^\s*-?\d+\s*$/.test(amount) ? amount.trim().replace(/^(?=\d)/, '+') : null;
    const tile = (id: EffectName, name: string, text: string): Tile => ({id, name, text, tried: {kind: id, text: only ? null : shown ?? (id === 'heal' ? '+2' : '-2')}});
    const all = EFFECTS.filter(kind => only || !kind.only), fits = all.filter(kind => only ? kind.only : gain ? kind.fits === 1 : loss ? kind.fits === -1 : true);
    const own = Object.entries(this.maker.effects).flatMap(([id, effect]): Tile[] => {
      const kind = kindOf(this.maker.effects, id);
      return kind && (only || !kind.only) ? [{
        id, name: effect.name ?? id, text: `Made of ${kind.name}`, own: {effect, uses: this.maker.uses(id)},
        tried: {kind: kind.id, color: effect.color, speed: effect.speed, text: effect.text?.replace(/\{\s*amount\s*\}/gi, shown ?? '-2').replace(/\{[^{}]*\}/g, '…')},
      }] : [];
    });
    const rest = all.filter(kind => !fits.includes(kind)), tiles = (kinds: typeof all) => kinds.map(kind => tile(kind.id, kind.name, kind.text));
    return [
      {name: only ? 'Look here' : gain || loss ? 'Fits this step' : 'For a change', tiles: tiles(fits)},
      {name: 'Your own', tiles: own, own: true},
      ...(rest.length ? [{name: only ? 'Without changing anything' : 'The others', tiles: tiles(rest)}] : []),
    ];
  }

  ngAfterViewInit() {
    if (this.still) return;
    // Only what is on screen plays, one after the other: a phone stays smooth
    this.watcher = new IntersectionObserver(entries => entries.forEach(({target, isIntersecting}) => {
      const id = (target as HTMLElement).dataset['tile']!;
      if (isIntersecting) this.seen.add(id); else this.seen.delete(id);
    }));
    this.watch();
    let turn = 0;
    const timer = setInterval(() => {
      const tiles = this.groups().flatMap(group => group.tiles), at = turn++ % tiles.length;
      if (this.seen.has(tiles[at].id)) void this.stages()[at]?.play(tiles[at].tried);
    }, Math.max(180, EVERY_MS / Math.max(6, this.groups().flatMap(group => group.tiles).length)));
    this.destroyRef.onDestroy(() => {
      clearInterval(timer);
      this.watcher!.disconnect();
    });
  }

  private watch() {
    this.watcher?.disconnect();
    this.host.querySelectorAll('[data-tile]').forEach(tile => this.watcher?.observe(tile));
  }

  usedWords = (uses: number) => uses ? `Used in ${uses} step${uses === 1 ? '' : 's'}` : 'Change it';

  pick(id: string) {
    this.ref.close(id);
  }

  edit(id?: string, effect?: GameEffect) {
    const fits = this.groups()[0].tiles[0].tried.kind;
    this.dialog.open<EffectEditorComponent, EffectEditorData, EffectEditorResult>(EffectEditorComponent, {
      data: {id, effect: effect ?? {looks: fits}, picker: this.data.picker, amount: this.data.amount}, maxWidth: '96vw', autoFocus: false,
    }).afterClosed().subscribe(done => {
      if (!done) return;
      if (done.id && !id) return this.pick(done.id); // (made for this step)
      this.groups.set(this.sorted());
      setTimeout(() => this.watch());
    });
  }
}
