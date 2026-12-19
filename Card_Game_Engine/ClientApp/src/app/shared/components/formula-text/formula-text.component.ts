import {ruleWordsAt} from "../../functions/rule-words";
import {Component, ElementRef, computed, inject, input} from '@angular/core';
import {FormulaNamesService} from "../../services/formula-names.service";
import {FormulaPart, NAME_CLOSE, NAME_OPEN} from "../../functions/formula-parts";
import {FormulaReadService, partsOfReading} from "../../services/formula-read.service";
import {rowNamesAt, rowTableAt} from "../../functions/row-table";

/**
 * A formula or a rule sentence with the game's own names set apart: bold, in the colour of whose they are (themes:
 * --game-ink, --player-ink, --card-ink, --column-ink; values --value-ink), the engine's words stay plain. v0.49:
 * each says what it is when pointed at ("a player's variable"), so the colour is never the only sign.
 *
 * v0.50 (PO finding 20): the colours come from the engine's reading (FormulaReadService), as in formula fields, with
 * row. read against the part's table (`table`, else the "for each row" part it sits in). A name a picker chose
 * (asName) is the variable it names. Until the reading comes, the text is plain.
 */
@Component({
  selector: 'app-formula-text',
  template: `@for (part of parts(); track $index) {<span [class]="part.kind === 'plain' ? '' : 'fx-name fx-' + part.kind" [attr.title]="part.hint ?? null">{{ part.text }}</span>}`,
  styles: `:host { display: inline; }`,
})
export class FormulaTextComponent {
  private names = inject(FormulaNamesService);
  private read = inject(FormulaReadService);
  private host = inject(ElementRef<HTMLElement>);
  readonly text = input<string | null | undefined>('');
  /** The table row. is a row of (a table's own formulas); none: the part the text sits in. */
  readonly table = input<string | null | undefined>(null);

  readonly parts = computed((): FormulaPart[] => {
    this.read.version();
    const text = this.text() ?? '';
    // A name a picker chose is marked around (asName): its marks become spaces, so every letter keeps its place
    const picked: { start: number, end: number }[] = [];
    const open = new RegExp(`${NAME_OPEN}([^${NAME_CLOSE}]*)${NAME_CLOSE}`, 'g');
    for (const m of text.matchAll(open)) picked.push({start: m.index! + 1, end: m.index! + m[0].length - 1});
    const spaced = text.replace(new RegExp(`[${NAME_OPEN}${NAME_CLOSE}]`, 'g'), ' ');
    const reading = /[\p{L}_]/u.test(spaced) ? this.read.known(spaced, this.table() || rowTableAt(this.host.nativeElement), this.table() ? null : rowNamesAt(this.host.nativeElement), ruleWordsAt(this.host.nativeElement)) : [];
    const parts = partsOfReading(spaced, (reading ?? []).filter(p => !picked.some(k => p.start < k.end && k.start < p.end))
      .concat(picked.map(k => {
        const info = this.names.names.owners.get(text.slice(k.start, k.end).trim().toLowerCase());
        return {start: k.start, end: k.end, kind: info?.owner ?? 'game', hint: info?.hint ?? "the game's variable"};
      })));
    // The marks themselves are not shown
    let at = 0;
    const shown: FormulaPart[] = [];
    for (const part of parts) {
      const kept = part.text.split('').filter((_, i) => !picked.some(k => at + i === k.start - 1 || at + i === k.end)).join('');
      at += part.text.length;
      if (kept) shown.push({...part, text: kept});
    }
    return shown;
  });
}
