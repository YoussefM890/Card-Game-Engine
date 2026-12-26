import {Component, DestroyRef, ElementRef, inject, input, OnInit, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {debounceTime, startWith} from 'rxjs';
import {atPointer} from '../../create-game/namespace/classes/name-creators';
import {GameCheckService} from '../../shared/services/game-check.service';
import {MissingNameService} from '../../shared/services/missing-name.service';
import {SignalRService} from '../../shared/services/signalr.service';

/**
 * v0.59: what the engine's checks say about one setting of a step, under the setting itself, asked again a moment after each
 * change of the game (what stands before the step may decide it). For a setting that only works at some places.
 */
@Component({
  selector: 'app-setting-check',
  template: `@if (says(); as text) {<p role="status">{{ text }}</p>}`,
  styles: `
    p {
      margin: 2px 0 0;
      padding: 6px 10px;
      border-left: 3px solid var(--warning, #d9a441);
      border-radius: var(--radius-sm);
      background: var(--surface-1);
      font-size: 13px;
      line-height: 1.45;
    }
  `,
})
export class SettingCheckComponent implements OnInit {
  /** The setting's id. */
  readonly setting = input.required<number>();
  readonly says = signal<string | null>(null);

  private host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private checker = inject(GameCheckService);
  private names = inject(MissingNameService);
  private signalr = inject(SignalRService);
  private destroyRef = inject(DestroyRef);
  private asked = 0;

  ngOnInit() {
    this.signalr.createGameForm?.valueChanges
      .pipe(startWith(null), debounceTime(500), takeUntilDestroyed(this.destroyRef)).subscribe(() => this.ask());
  }

  private async ask() {
    const now = ++this.asked, game = this.names.host?.game();
    const step = this.host.closest('[data-focus]')?.getAttribute('data-focus');
    if (!game || !step) return;
    const at = `${step}/parameters/${(atPointer(game, step)?.parameters ?? []).findIndex((p: any) => Number(p.id) === this.setting())}`;
    const found = (await this.checker.check(game)).find(check => check.at === at && !check.safe);
    // (changed again meanwhile: a newer answer is on its way)
    if (now !== this.asked) return;
    // (which rule and step it is needn't be said here)
    const said = found?.message.replace(/^.*: Ask(?: \([^)]*\))?: /, '');
    this.says.set(said ? said[0].toUpperCase() + said.slice(1) : null);
  }
}
