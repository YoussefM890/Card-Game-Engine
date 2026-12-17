import {Component, computed, inject, input} from '@angular/core';
import {FormulaNamesService} from "../../services/formula-names.service";
import {formulaParts} from "../../functions/formula-parts";

/**
 * A formula or a rule sentence with the game's own names set apart: bold, in the colour of whose they are (themes:
 * --game-ink, --player-ink, --card-ink, --column-ink; values --value-ink), the engine's words stay plain. v0.49:
 * each says what it is when pointed at ("a player's variable"), so the colour is never the only sign.
 */
@Component({
  selector: 'app-formula-text',
  template: `@for (part of parts(); track $index) {<span [class]="part.kind === 'plain' ? '' : 'fx-name fx-' + part.kind" [attr.title]="part.hint ?? null">{{ part.text }}</span>}`,
  styles: `:host { display: inline; }`,
})
export class FormulaTextComponent {
  private names = inject(FormulaNamesService);
  readonly text = input<string | null | undefined>('');
  readonly parts = computed(() => formulaParts(this.text(), this.names.names));
}
