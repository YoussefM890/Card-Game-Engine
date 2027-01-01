import {Component, ElementRef, HostListener, inject, Input, viewChild} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {MatIcon} from '@angular/material/icon';
import {ConfigService} from '../../services/config.service';
import {KeptAnswer, LONGEST_NOTE, REASONS, TellThumb} from './kept-answer';

let count = 0;

/**
 * v0.63: "Was this helpful?" under an answer of the AI: two small thumbs, and after "not helpful" a few reasons and a note, in place,
 * never a window. Only for an answer the server has saved (KeptAnswer), where the page has said that thumbs are saved too.
 */
@Component({
  selector: 'app-answer-thumbs',
  imports: [FormsModule, MatIcon],
  templateUrl: './answer-thumbs.component.html',
  styleUrl: './answer-thumbs.component.scss',
})
export class AnswerThumbsComponent {
  private config = inject(ConfigService);
  private readonly down = viewChild.required<ElementRef<HTMLElement>>('down');
  private readonly why = viewChild<ElementRef<HTMLElement>>('why');
  readonly id = `thumbs-${++count}`;
  readonly reasons = REASONS;
  readonly longest = LONGEST_NOTE;
  /** What a screen reader is told, and everybody sees once it is done. */
  said = '';

  @Input({required: true}) kept: KeptAnswer;

  async press(up: boolean) {
    const {kept} = this;
    const sent = kept.press(up, this.tell);
    this.said = '';
    if (kept.open) this.show();
    if (await sent) this.said = kept.now.up === null ? 'Taken back' : 'Thank you!';
  }

  /** The reasons again: to add some, or to change what was sent. */
  reopen() {
    this.said = '';
    this.kept.open = true;
    this.show(true);
  }

  async send() {
    if (!await this.kept.send(this.tell)) return;
    this.said = 'Thank you!';
    this.down().nativeElement.focus();
  }

  /** The thumb stays. (Esc closes only this, not the chat around it.) */
  close(key?: Event) {
    key?.stopPropagation();
    this.kept.open = false;
    this.down().nativeElement.focus();
  }

  /** The phone's keyboard came up: what is being written stays in view, with its button. */
  @HostListener('window:resize') stay() {
    const why = this.why()?.nativeElement;
    if (!why?.contains(document.activeElement)) return;
    why.scrollIntoView({block: 'nearest'});
    why.querySelector('.send')?.scrollIntoView({block: 'nearest'});
  }

  private show(focus = false) {
    setTimeout(() => {
      this.why()?.nativeElement.scrollIntoView({block: 'nearest'});
      if (focus) this.why()?.nativeElement.querySelector('button')?.focus();
    });
  }

  private readonly tell: TellThumb = async thumb => {
    const answer = await fetch(`${this.config.baseUrl}/api/ai/thumb`, {
      method: 'PUT', headers: {'Content-Type': 'application/json'}, credentials: 'omit', body: JSON.stringify(thumb),
    }).catch(() => null);
    if (answer?.ok) return null;
    return (await answer?.json().catch(() => null))?.error ?? 'That didn\'t arrive. Check your connection and try again.';
  };
}
