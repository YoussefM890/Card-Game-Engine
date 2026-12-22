import {Component, ElementRef, EventEmitter, Input, Output, inject} from '@angular/core';
import {FormsModule} from "@angular/forms";
import {MatButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {AiMessage} from "./ai-chat.service";
import {AiAnswer, AiQuestion, SettledQuestion, answerOf, answersText, settledAsQuestion} from "./ai-questions";

/** What the person sends: the words of their turn, the questions these answer, and the settled ones they changed. */
export interface AskAnswers {
  text: string;
  questions: AiQuestion[];
  changed: SettledQuestion[];
}

/**
 * v0.54 (PO's testing round 2): the AI's questions, one at a time, with its answers as buttons and a box for the
 * person's own words. The last page sends them; there, "Taken from your rules" shows what the AI settled without
 * asking, and "Change" makes one of those a question again. Once sent, the box only lists what was asked.
 */
@Component({
  selector: 'app-ask-box',
  imports: [FormsModule, MatButton, MatIcon],
  templateUrl: './ask-box.component.html',
  styleUrl: './ask-box.component.scss'
})
export class AskBoxComponent {
  private host = inject<ElementRef<HTMLElement>>(ElementRef);

  @Input({required: true}) message!: AiMessage;
  @Input({required: true}) questions!: AiQuestion[];
  /** The questions wait for the person (the reply is the chat's newest turn). */
  @Input() waiting = false;
  @Input() busy = false;
  @Output() answers = new EventEmitter<AskAnswers>();

  /** Where the person is, what they chose, the settled answers they want to change, and if those are open. */
  state = {at: 0, list: [] as AiAnswer[], changed: [] as { item: SettledQuestion, question: AiQuestion }[], rules: false};

  /** The questions asked, then the settled answers the person chose to change (each a question again). */
  allQuestions(): AiQuestion[] {
    const changed = this.state.changed;
    return changed.length ? [...this.questions, ...changed.map(c => c.question)] : this.questions;
  }

  isChanged(item: SettledQuestion): boolean {
    return this.state.changed.some(c => c.item === item);
  }

  /** "Change" on an answer taken from the person's rules opens it as one more question; "Undo" takes it back out. */
  toggleSettled(item: SettledQuestion) {
    const {state, questions} = this;
    const at = state.changed.findIndex(c => c.item === item);
    if (at >= 0) {
      state.changed.splice(at, 1);
      state.list.splice(questions.length + at, 1);
      state.at = this.allQuestions().length; // still on the Send page
      return;
    }
    state.changed.push({item, question: settledAsQuestion(item)});
    this.goTo(this.allQuestions().length - 1);
  }

  answered(a: AiAnswer | undefined): boolean {
    return !!a && (a.pick !== null || !!a.own?.trim());
  }

  answerShown(q: AiQuestion, a: AiAnswer | undefined): string {
    return this.answered(a) ? answerOf(q, a)
      : q.suggested !== null ? `${q.fromRules ? 'From your rules' : 'Suggested'}: ${q.options[q.suggested]}` : 'Not answered';
  }

  /** Opens a question (or, past the last, the Send page) and scrolls its tab into view. */
  goTo(at: number) {
    this.state.at = Math.max(0, Math.min(at, this.allQuestions().length));
    this.showOpenTab();
  }

  /** The tabs are one row that scrolls sideways: the open one is brought to the middle of it. */
  private showOpenTab() {
    setTimeout(() => {
      const tab = this.host.nativeElement.querySelector<HTMLElement>('.ask-tab.on');
      const row = tab?.parentElement;
      if (tab && row) row.scrollTo({left: tab.offsetLeft - (row.clientWidth - tab.offsetWidth) / 2, behavior: 'smooth'});
    });
  }

  pickAnswer(option: number) {
    this.state.list[this.state.at] = {pick: option, own: ''};
    this.nextQuestion();
  }

  ownAnswer(text: string) {
    const {state} = this;
    state.list[state.at] = {pick: text.trim() ? null : state.list[state.at]?.pick ?? null, own: text};
  }

  /** On to the next question not answered yet, else to the page that sends them. */
  nextQuestion() {
    const {state} = this, all = this.allQuestions();
    const next = all.findIndex((_, i) => i > state.at && !this.answered(state.list[i]));
    this.goTo(next >= 0 ? next : all.length);
  }

  /** Questions skipped take the AI's suggestion, said as such; a settled answer opened but left alone stays settled. */
  sendAnswers() {
    if (this.busy) return;
    const {state, message} = this, first = this.questions.length;
    const changed = state.changed.filter((_, i) => this.answered(state.list[first + i]));
    const questions = [...this.questions, ...changed.map(c => c.question)];
    const list = [...this.questions.map((_, i) => state.list[i]), ...state.list.slice(first).filter(a => this.answered(a))];
    const items = changed.map(c => c.item);
    // The changed ones are plain questions of this box from here on (it lists them, also when the send fails)
    this.questions = message.questions = questions;
    message.settled = message.settled?.filter(x => !items.includes(x));
    this.state = {...state, at: questions.length, list, changed: []};
    this.answers.emit({text: answersText(questions, list), questions, changed: items});
  }
}
