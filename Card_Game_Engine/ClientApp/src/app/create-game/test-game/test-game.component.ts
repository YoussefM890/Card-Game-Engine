import {EachRowComponent} from '../../_reusable-components/each-row/each-row.component';
import {rowTableMark} from '../../shared/functions/row-table';
import {Component, OnDestroy, inject} from '@angular/core';
import {MAT_DIALOG_DATA} from "@angular/material/dialog";
import {DecimalPipe, NgTemplateOutlet} from "@angular/common";
import {FormsModule} from "@angular/forms";
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {MatButton, MatIconButton} from "@angular/material/button";
import {MatProgressSpinner} from "@angular/material/progress-spinner";
import {DialogHeaderComponent} from "../../_reusable-components/dialog-header/dialog-header.component";
import {GameTest, GameTestKindEnum} from "../namespace/classes/game-test";
import {
  CountItem,
  GameExample,
  RuleStat,
  SimulateService,
  SimulationReport,
  TestResult,
  VariableStat
} from "../../shared/services/simulate.service";
import {FormulaInkDirective} from "../../shared/directives/formula-ink.directive";
import {AskFieldComponent} from "../../play-game/ask-field/ask-field.component";
import {AskField} from "../../play-game/namespace/classes/game";
import {askFieldOf, isOptionVariable, VariableDefinition} from "../namespace/classes/variable";

export interface TestGameData {
  /** The game as it is being built (sent to Simulate with the tests below). */
  game: any;
  tests: GameTest[];
  /** Variable names, offered as chips (game.Round, game.players.Score) while writing a formula. */
  variables: string[];
  /** Tests are part of the game: every change is kept right away, like rules. */
  onTestsChange: (tests: GameTest[]) => void;
}

/** One bar of a histogram: the range it covers and how many games fell in it. */
interface Bin {
  label: string;
  count: number;
}

/** What a run asked for, kept with the page while you edit (the report goes when the page closes). */
let lastReport: SimulationReport | null = null;
let lastSettings = {games: 200, maxMoves: 2000, vary: false};

/**
 * The builder's Test page (v0.31): the creator's tests (formulas checked during Simulate) and Simulate itself,
 * which plays the game many times with random bots on the server, then shows problems first and graphs after.
 * The AI is not involved (PO, 2026-12-03).
 */
@Component({
  selector: 'app-test-game',
  imports: [FormulaInkDirective, EachRowComponent, DialogHeaderComponent, FormsModule, MatIcon, MatTooltip, MatButton, MatIconButton, MatProgressSpinner,
  DecimalPipe, NgTemplateOutlet, AskFieldComponent],
  templateUrl: './test-game.component.html',
  styleUrl: './test-game.component.scss'
})
export class TestGameComponent implements OnDestroy {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
  data = inject<TestGameData>(MAT_DIALOG_DATA);
  private simulate = inject(SimulateService);

  readonly kinds = GameTestKindEnum;
  readonly kindOptions: { value: GameTestKindEnum, label: string, hint: string }[] = [
    {value: GameTestKindEnum.Always, label: 'Always true', hint: 'Checked after every move of every game'},
    {value: GameTestKindEnum.Never, label: 'Never true', hint: 'Fails if it is ever true after a move'},
    {value: GameTestKindEnum.Sometimes, label: 'Happens', hint: 'True at least once in some game (it can happen)'},
    {value: GameTestKindEnum.AtEnd, label: 'True at the end', hint: 'Checked when each game ends'},
    {value: GameTestKindEnum.Measure, label: 'Measure', hint: 'Not pass or fail: its value at the end of each game is counted (e.g. who won)'},
  ];

  tests: GameTest[];
  /** The formula field last focused, for the variable chips. */
  editing: number | null = null;

  games = lastSettings.games;
  maxMoves = lastSettings.maxMoves;
  /** v0.41: each simulated game draws its own options (and bots answer questions at random). */
  vary = lastSettings.vary;
  /** The game's options as they are picked for this run (they start at the defaults). */
  options: AskField[] = this.optionFields();
  running = false;
  error: string | null = null;
  report: SimulationReport | null = lastReport;
  /** Example games opened in the report, by key. */
  open = new Set<string>();

  constructor() {
    this.tests = (this.data.tests ?? []).map(t => ({...t}));
  }

  ngOnDestroy() {
    if (this.running) this.simulate.cancel();
  }

  // ---- Tests ----

  addTest(kind = GameTestKindEnum.Always) {
    this.tests = [...this.tests, {name: '', kind, formula: ''}];
    this.editing = this.tests.length - 1;
    this.changed();
  }

  removeTest(index: number) {
    this.tests = this.tests.filter((_, i) => i !== index);
    this.editing = null;
    this.changed();
  }

  insertVariable(name: string) {
    if (this.editing == null) return;
    const test = this.tests[this.editing];
    test.formula = `${test.formula}${test.formula && !test.formula.endsWith(' ') ? ' ' : ''}${name}`;
    this.changed();
  }

  changed() {
    this.data.onTestsChange(this.tests.map(t => ({...t, name: t.name.trim(), formula: t.formula.trim()})));
  }

  kindHint(kind: GameTestKindEnum): string {
    return this.kindOptions.find(k => k.value === kind)?.hint ?? '';
  }

  // ---- Simulate ----

  /** The game's options, each at its default (its starting value). */
  private optionFields(): AskField[] {
    const players = (this.data.game?.players ?? []) as { id: number, role: string }[];
    return ((this.data.game?.variables ?? []) as VariableDefinition[]).filter(isOptionVariable)
      .map(def => askFieldOf(def, String(def.initialValue ?? ''), players));
  }

  pickOption(field: AskField, value: string) {
    this.options = this.options.map(f => f === field ? {...f, value} : f);
  }

  async run() {
    this.running = true;
    this.error = null;
    lastSettings = {games: this.games, maxMoves: this.maxMoves, vary: this.vary};
    const tests = this.tests.filter(t => t.formula.trim());
    // The options picked here go to Simulate as their starting values
    const picked = new Map(this.options.map(f => [f.variableId, f.value]));
    const variables = ((this.data.game?.variables ?? []) as VariableDefinition[]).map(v =>
      picked.has(v.id) ? {...v, initialValue: picked.get(v.id)} : v);
    try {
      this.report = lastReport = await this.simulate.run({...this.data.game, variables, tests},
        {games: this.games, maxMoves: this.maxMoves, vary: this.vary});
      this.open.clear();
    } catch (e) {
      this.error = (e as Error).message;
    } finally {
      this.running = false;
    }
  }

  stop() {
    this.simulate.cancel();
  }

  toggle(key: string) {
    this.open.has(key) ? this.open.delete(key) : this.open.add(key);
  }

  // ---- Report helpers ----

  percent(part: number, whole: number): number {
    return whole ? Math.round(part * 100 / whole) : 0;
  }

  average(values: number[]): number {
    return values.length ? values.reduce((a, b) => a + b, 0) / values.length : 0;
  }

  /** Problems worth reading before any graph: anything that went wrong, plus failed tests. */
  failedTests(report: SimulationReport): TestResult[] {
    return report.tests.filter(t => t.kind !== GameTestKindEnum.Measure && !t.passed);
  }

  passedTests(report: SimulationReport): TestResult[] {
    return report.tests.filter(t => t.kind !== GameTestKindEnum.Measure && t.passed);
  }

  measures(report: SimulationReport): TestResult[] {
    return report.tests.filter(t => t.kind === GameTestKindEnum.Measure);
  }

  hasProblems(report: SimulationReport): boolean {
    return report.stuck + report.hitMoveCap + report.crashed + report.cardProblems > 0
      || report.traps.length > 0 || report.problems.length > 0 || this.failedTests(report).length > 0;
  }

  /** Why a test failed, in words. */
  failure(test: TestResult, games: number): string {
    if (test.error) return `Its formula doesn't work: ${test.error}`;
    switch (test.kind) {
      case GameTestKindEnum.Sometimes:
        return `It never happened in ${games} games.`;
      case GameTestKindEnum.Never:
        return `It was true in ${test.games} of ${games} games.`;
      case GameTestKindEnum.AtEnd:
        return `It was false at the end of ${test.games} of ${games} games.`;
      default:
        return `It was false in ${test.games} of ${games} games.`;
    }
  }

  success(test: TestResult, games: number): string {
    return test.kind === GameTestKindEnum.Sometimes
      ? `Happened in ${test.games} of ${games} games`
      : `Held in all ${games} games`;
  }

  /** The biggest count among items, for bar widths. */
  most(items: { count: number }[]): number {
    return Math.max(1, ...items.map(i => i.count));
  }

  mostFired(rules: RuleStat[]): number {
    return Math.max(1, ...rules.map(r => r.fired));
  }

  barWidth(count: number, most: number): number {
    return Math.max(count ? 2 : 0, Math.round(count * 100 / most));
  }

  rulesFired(report: SimulationReport) {
    return report.rules.filter(r => r.fired > 0);
  }

  rulesNeverFired(report: SimulationReport) {
    return report.rules.filter(r => r.fired === 0);
  }

  /** The buttons bots press whenever they may, each with its text: often why a rule never got its turn (v0.54). */
  randomButtons(): string[] {
    const buttons: any[] = this.data.game?.manualTriggers ?? [];
    return [...new Set(buttons.filter(b => !b.botsPress && !b.startsWith && !b.picks?.length)
      .map(b => String(b.description || b.name || '').trim()).filter(Boolean))];
  }

  /** Up to 12 equal ranges over the numbers (whole numbers when the spread is small). */
  bins(numbers: number[] | null | undefined): Bin[] {
    if (!numbers?.length) return [];
    const low = Math.min(...numbers);
    const high = Math.max(...numbers);
    if (low === high) return [{label: this.short(low), count: numbers.length}];
    const whole = numbers.every(n => Number.isInteger(n));
    const count = whole ? Math.min(12, high - low + 1) : 12;
    const size = (high - low + (whole ? 1 : 0)) / count;
    const bins: Bin[] = Array.from({length: count}, (_, i) => {
      const from = low + i * size;
      const to = from + size - (whole ? 1 : 0);
      const label = whole
        ? (Math.ceil(from) >= Math.floor(to) ? `${Math.ceil(from)}` : `${Math.ceil(from)}–${Math.floor(to)}`)
        : `${this.short(from)}–${this.short(from + size)}`;
      return {label, count: 0};
    });
    for (const n of numbers) bins[Math.min(count - 1, Math.floor((n - low) / size))].count++;
    return bins;
  }

  binMost(bins: Bin[]): number {
    return Math.max(1, ...bins.map(b => b.count));
  }

  private short(n: number): string {
    return Number.isInteger(n) ? String(n) : n.toFixed(1);
  }

  numberVariables(report: SimulationReport): VariableStat[] {
    return report.variables.filter(v => v.endNumbers?.length);
  }

  textVariables(report: SimulationReport): VariableStat[] {
    return report.variables.filter(v => !v.endNumbers?.length && v.endValues.length);
  }

  trackItem(_: number, item: CountItem) {
    return item.text;
  }

  exampleKey(prefix: string, example: GameExample): string {
    return `${prefix}-${example.game}`;
  }
}
