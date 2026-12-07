import {Component, computed, inject, input} from '@angular/core';
import {FormulaNamesService} from "../../services/formula-names.service";
import {formulaParts} from "../../functions/formula-parts";

/**
 * A formula or a rule sentence with the game's own names set apart: variables and what cards have are bold and
 * in their own colours (themes: --var-ink, --card-ink), the engine's words stay plain.
 */
@Component({
  selector: 'app-formula-text',
  template: `@for (part of parts(); track $index) {<span [class]="part.kind === 'plain' ? '' : 'fx-name fx-' + part.kind">{{ part.text }}</span>}`,
  styles: `:host { display: inline; }`,
})
export class FormulaTextComponent {
  private names = inject(FormulaNamesService);
  readonly text = input<string | null | undefined>('');
  readonly parts = computed(() => formulaParts(this.text(), this.names.names));
}
