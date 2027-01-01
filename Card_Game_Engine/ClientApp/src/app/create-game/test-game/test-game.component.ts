import {EachRowComponent} from '../../_reusable-components/each-row/each-row.component';
import {rowTableMark} from '../../shared/functions/row-table';
import {Component, ElementRef, OnDestroy, inject} from '@angular/core';
import {MAT_DIALOG_DATA} from "@angular/material/dialog";
import {DatePipe, DecimalPipe, NgTemplateOutlet} from "@angular/common";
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
import {toSignal} from "@angular/core/rxjs-interop";
import {map} from "rxjs";
import {CatalogService} from "../../shared/services/catalog.service";
import {WhatCountsComponent} from "../what-counts/what-counts.component";
import {goalLines, goalToSave} from "../what-counts/what-counts";
import {LevelChoiceComponent} from "../../play-game/level-choice/level-choice.component";
import {SeatWinsComponent} from "./seat-wins/seat-wins.component";
import {GameNow, notThisGame, SimRunsComponent} from "./sim-runs/sim-runs.component";
import {playedPrint, SimulateRun, SimulateRunsService} from "./sim-runs/simulate-runs.service";
import {AskFieldComponent} from "../../play-game/ask-field/ask-field.component";
import {AskField} from "../../play-game/namespace/classes/game";
import {askFieldOf, isOptionVariable, VariableDefinition} from "../namespace/classes/variable";
import {BuilderFeaturesService} from "../features/builder-features.service";
import {WholeTextDirective} from "../../shared/directives/whole-text.directive";

export interface TestGameData {
  /** The game as it is being built (sent to Simulate with the tests below). */
  game: any;
  tests: GameTest[];
  /** The way to play that is open ("3 players"); empty: the game itself. */
  way?: string;
  /** Variable names, offered as chips (game.Round, game.players.Score) while writing a formula. */
  variables: string[];
  /** Tests are part of the game: every change is kept right away, like rules. */
  onTestsChange: (tests: GameTest[]) => void;
  /** v0.58: what counts for bots, kept right away too (the same value as on the Features page). */
  onGoalChange: (goal: string | string[]) => void;
}

/** One bar of a histogram: the range it covers and how many games fell in it. */
interface Bin {
  label: string;
  count: number;
}

/** What the last run asked for, for the next one (its report is kept in SimulateRunsService). */
let lastSettings = {games: 200, maxMoves: 2000, vary: false, level: 'easy', timeRunsOut: true};

/**
 * The builder's Test page (v0.31): the creator's tests (formulas checked during Simulate) and Simulate itself,
 * which plays the game many times with bots on the server, then shows problems first and graphs after.
 * The AI is not involved (PO, 2026-12-03).
 */
@Component({
  selector: 'app-test-game',
  imports: [WholeTextDirective, FormulaInkDirective, EachRowComponent, DialogHeaderComponent, FormsModule, MatIcon, MatTooltip, MatButton, MatIconButton, MatProgressSpinner,
  DecimalPipe, DatePipe, NgTemplateOutlet, SimRunsComponent, AskFieldComponent, LevelChoiceComponent, SeatWinsComponent, WhatCountsComponent],
  templateUrl: './test-game.component.html',
  styleUrl: './test-game.component.scss'
})
export class TestGameComponent implements OnDestroy {
  /** v0.50: the part's "For each row of" table, for its formula fields (rowTableAt). */
  readonly rowTableMark = rowTableMark;
  data = inject<TestGameData>(MAT_DIALOG_DATA);
  private simulate = inject(SimulateService);
  readonly features = inject(BuilderFeaturesService);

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
  /** v0.60: in a game with timers, somebody is too slow now and then. */
  timeRunsOut = lastSettings.timeRunsOut;
  readonly hasTimers = !!this.data.game?.timers?.length;
  /** v0.58: who plays: random bots, or ones that think ahead. */
  level = lastSettings.level;
  readonly levels = toSignal(inject(CatalogService).catalog$.pipe(map(c => c.botLevels ?? [])), {initialValue: []});
  /** How long this run has been going (shown while it plays). */
  seconds = 0;
  /** The game's options as they are picked for this run (they start at the defaults). */
  options: AskField[] = this.optionFields();
  running = false;
  error: string | null = null;
  /** v0.58: every run since the builder was opened. */
  readonly kept = inject(SimulateRunsService);
  /** The game as it is now, to tell which runs were played before it was changed. */
  now: GameNow;
  /** v0.58: what counts for bots, beside who plays: folded where there is little room. */
  goal: string[] = goalLines(this.data.game?.botGoal);
  goalOpen = window.innerWidth > 700;
  readonly game = () => this.data.game;
  private host = inject<ElementRef<HTMLElement>>(ElementRef);
  /** Example games opened in the report, by key. */
  open = new Set<string>();

  constructor() {
    this.tests = (this.data.tests ?? []).map(t => ({...t}));
    this.now = this.gameNow();
  }

  private gameNow(): GameNow {
    return {name: String(this.data.game?.name ?? '').trim(), way: this.data.way ?? '', print: playedPrint(this.data.game)};
  }

  /** What counts was written here: the game has it at once, for the next run too. */
  writeGoal(lines: string[]) {
    this.goal = lines;
    const goal = goalToSave(lines);
    if (JSON.stringify(goal) === JSON.stringify(this.data.game.botGoal ?? '')) return;
    this.data.game.botGoal = goal;
    this.data.onGoalChange(goal);
    this.now = this.gameNow();
  }

  /** What is written, for the folded box. */
  get goalInWords(): string {
    const written = this.goal.filter(l => l.trim());
    return written.length > 1 ? `${written.length} lines` : written[0]?.trim() ?? 'nothing written';
  }

  ngOnDestroy() {
    if (this.running) this.simulate.cancel();
  }

  // ---- Runs ----

  /** The run whose report is shown. */
  get shown(): SimulateRun | null {
    return this.kept.runs().find(r => r.id === this.kept.openId()) ?? null;
  }

  /** Why the report shown isn't about the game as it is now (empty: it is). */
  oldReport(run: SimulateRun): string {
    return notThisGame(run, this.now);
  }

  /** A run was opened in the list: its report starts at the top of the screen. */
  showReport() {
    this.open.clear();
    setTimeout(() => this.host.nativeElement.querySelector('.report-of')?.scrollIntoView({block: 'start', behavior: 'smooth'}));
  }

  /** The options picked for this run, in words. */
  private optionsInWords(): string {
    if (!this.options.length) return '';
    if (this.vary) return 'Every game drew its own options';
    return this.options.map(f => `${f.name.replace(/_/g, ' ')}: ${f.choices.find(c => c.value === f.value)?.label ?? f.value}`).join(', ');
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
    lastSettings = {games: this.games, maxMoves: this.maxMoves, vary: this.vary, level: this.level, timeRunsOut: this.timeRunsOut};
    this.seconds = 0;
    const clock = setInterval(() => this.seconds++, 1000);
    const tests = this.tests.filter(t => t.formula.trim());
    // The options picked here go to Simulate as their starting values
    const picked = new Map(this.options.map(f => [f.variableId, f.value]));
    const variables = ((this.data.game?.variables ?? []) as VariableDefinition[]).map(v =>
      picked.has(v.id) ? {...v, initialValue: picked.get(v.id)} : v);
    try {
      // (the game as it is played: What counts, on this page, may be changed while the run goes on)
      const [at, options, played] = [new Date(), this.optionsInWords(), this.now];
      const report = await this.simulate.run({...this.data.game, variables, tests},
        {games: this.games, maxMoves: this.maxMoves, vary: this.vary, timeRunsOut: this.timeRunsOut, bots: this.level, timeLimit: this.thinks ? 180 : 60});
      this.kept.add({
        at, report, options, bots: this.levels().find(l => l.key === lastSettings.level)?.name ?? '', maxMoves: lastSettings.maxMoves,
        game: played.name, way: played.way, print: played.print,
      });
      this.open.clear();
    } catch (e) {
      this.error = (e as Error).message;
    } finally {
      clearInterval(clock);
      this.running = false;
    }
  }

  /** Bots that think play fewer games in the same time: the number follows, until someone writes their own. */
  pickLevel(level: string) {
    const before = this.thinks;
    this.level = level;
    if (this.thinks && !before && this.games === 200) this.games = 60;
    if (!this.thinks && before && this.games === 60) this.games = 200;
  }

  /** The bots picked think before each move (every level but the weakest). */
  get thinks(): boolean {
    return this.level !== this.levels()[0]?.key;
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
