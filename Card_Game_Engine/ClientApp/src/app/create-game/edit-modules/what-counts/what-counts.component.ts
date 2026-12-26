import {Component, ElementRef, OnDestroy, OnInit, inject, input, model, signal} from '@angular/core';
import {NgTemplateOutlet} from '@angular/common';
import {MatIcon} from "@angular/material/icon";
import {FormulaInkDirective} from "../../../shared/directives/formula-ink.directive";
import {BotPracticeService, LineFinding, WhatCountsFindings} from "./bot-practice.service";
import {goalToSave} from "./what-counts";

const ARROWS: Record<string, string> = {more: 'arrow_upward', less: 'arrow_downward'};

/**
 * v0.58: the box "What counts". One line is followed exactly; of several, practice games find out how much each
 * counts, and "Let bots practise now" shows what they found: the same the bots in a room go by.
 * The Features page and the Test page (under "Who plays") show this one box for the game's one value.
 */
@Component({
  selector: 'app-what-counts',
  imports: [FormulaInkDirective, MatIcon, NgTemplateOutlet],
  templateUrl: './what-counts.component.html',
  styleUrl: './what-counts.component.scss'
})
export class WhatCountsComponent implements OnInit, OnDestroy {
  private practice = inject(BotPracticeService);
  private host: HTMLElement = inject(ElementRef).nativeElement;

  readonly lines = model.required<string[]>();
  /** The game as built so far, without what is written here. */
  readonly game = input.required<() => any>();

  readonly practising = signal(false);
  /** What practice found, and the lines it was asked about. */
  readonly found = signal<WhatCountsFindings | null>(null);
  readonly failed = signal('');
  /** What is wrong in a line, by its text. */
  readonly problems = signal<Record<string, string>>({});
  private timer: ReturnType<typeof setTimeout> | undefined;

  ngOnInit() {
    const last = this.practice.last;
    if (this.written.length > 1 && last && last.of === this.practice.printOf(this.withLines())) this.found.set(last.found);
    if (this.written.length) this.look();
  }

  ngOnDestroy() {
    clearTimeout(this.timer);
    if (this.practising()) this.practice.stop();
  }

  get several(): boolean {
    return this.lines().length > 1;
  }

  get written(): string[] {
    return this.lines().map(l => l.trim()).filter(Boolean);
  }

  /** The lines are no longer the ones practice weighed together. */
  get changed(): boolean {
    const asked = this.found()?.lines.map(l => l.line);
    return !!asked && JSON.stringify(asked) !== JSON.stringify(this.written);
  }

  /** What practice found about a line, while it reads the same. */
  finding(line: string): LineFinding | null {
    return this.found()?.lines.find(l => l.line === line.trim()) ?? null;
  }

  arrow(finding: LineFinding): string {
    return ARROWS[finding.effect] ?? 'remove';
  }

  write(at: number, text: string) {
    this.lines.update(lines => lines.map((l, i) => i === at ? text : l));
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.look(), 600);
  }

  add() {
    this.lines.update(lines => [...lines, '']);
    setTimeout(() => Array.from(this.host.querySelectorAll('input')).at(-1)?.focus());
  }

  remove(at: number) {
    this.stop();
    this.lines.update(lines => lines.filter((_, i) => i !== at));
  }

  async practise() {
    this.practising.set(true);
    this.failed.set('');
    try {
      const found = await this.practice.practise(this.withLines());
      if (found) this.found.set(found);
    } catch (e) {
      this.failed.set((e as Error).message);
    } finally {
      this.practising.set(false);
    }
  }

  stop() {
    this.practice.stop();
  }

  /** Asks the engine what is wrong in the lines. */
  private async look() {
    const asked = this.written;
    const answers = asked.length ? await this.practice.problems(this.withLines()) : [];
    this.problems.set(Object.fromEntries(asked.map((line, i) => [line, answers[i] ?? '']).filter(([, p]) => p)));
  }

  private withLines(): any {
    return {...this.game()(), botGoal: goalToSave(this.lines())};
  }
}
