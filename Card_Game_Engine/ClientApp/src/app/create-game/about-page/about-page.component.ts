import {Component, input} from '@angular/core';
import {FormControl, FormGroup, ReactiveFormsModule} from '@angular/forms';
import {RulesTextComponent} from '../../shared/components/rules-text/rules-text.component';

/** v0.54: the game's own words: what it is, and how it is played. The AI writes them for its games; here anyone can. */
@Component({
  selector: 'app-about-page',
  imports: [ReactiveFormsModule, RulesTextComponent],
  template: `
    <section class="panel">
      <label data-place="about.what">
        What the game is
        <textarea [formControl]="control('description')" maxlength="2000" rows="4"
                  placeholder="Two or three sentences for someone who never heard of it"></textarea>
      </label>
      <label data-place="about.how">
        How to play
        <textarea [formControl]="control('howToPlay')" class="rules" maxlength="12000" rows="18" [placeholder]="example"></textarea>
      </label>
      <p class="hint">A short line ending with ":" is a heading, "- " starts a list, **two stars** make words bold.</p>
    </section>
    <section class="panel preview" data-place="about.preview">
      <div class="title">What players see</div>
      @if (control('description').value?.trim() || control('howToPlay').value?.trim()) {
        @if (control('description').value; as words) { <p class="about">{{ words }}</p> }
        <app-rules-text [text]="control('howToPlay').value"></app-rules-text>
      } @else {
        <p class="hint">Nothing yet: the table then has no "How to play" button.</p>
      }
    </section>
  `,
  styles: `
    :host { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 24px; }
    .panel { display: flex; flex-direction: column; gap: 14px; flex: 1 1 420px; min-width: 0; }
    .preview {
      display: block; flex: 1 1 300px; padding: 16px 20px; border: 1px solid var(--border); border-radius: var(--radius-lg);
      background: var(--surface-1);
    }
    label { display: flex; flex-direction: column; gap: 6px; font-weight: 600; }
    textarea {
      width: 100%; padding: 10px 12px; border: 1px solid var(--border-strong); border-radius: var(--radius-md);
      background: var(--surface-1); color: var(--text); font: inherit; font-weight: 400; line-height: 1.5; resize: vertical;
    }
    textarea:focus-visible { outline: 2px solid var(--accent); outline-offset: 1px; }
    .title { margin-bottom: 10px; font-weight: 700; }
    .about { margin: 0 0 12px; color: var(--text-muted); line-height: 1.5; white-space: pre-line; }
    .hint { margin: 0; font-size: 13px; color: var(--text-muted); }
  `,
})
export class AboutPageComponent {
  readonly form = input.required<FormGroup>();
  readonly example = 'Goal:\n- Be the first to get rid of your cards.\n\nYour turn:\n- Click a card of the same colour or number, then the pile.\n- Can\'t? Press Draw.\n\nThe end:\n- ...';

  control(name: 'description' | 'howToPlay'): FormControl {
    return this.form().get(name) as FormControl;
  }
}
