import {Directive, ElementRef, HostListener, inject} from '@angular/core';
import {asNameForm} from '../functions/names-rule';

/**
 * v0.50: a name field (a variable, table, column, card variable or function name). A space typed becomes _ as the
 * person types (Lead Suit: Lead_Suit), keeping the caret where it was. Works with formControlName and ngModel alike:
 * the field is told again with the corrected text.
 */
@Directive({selector: 'input[appNameForm]'})
export class NameFormDirective {
  private el = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;

  @HostListener('input')
  onInput() {
    const typed = this.el.value;
    if (!typed.includes(' ')) return;
    const caret = this.el.selectionStart;
    this.el.value = asNameForm(typed);
    if (caret !== null) this.el.setSelectionRange(caret, caret);
    this.el.dispatchEvent(new Event('input', {bubbles: true}));
  }
}
