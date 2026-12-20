import {AfterViewChecked, Component, ElementRef, ViewChild, inject} from '@angular/core';
import {AsyncPipe, NgTemplateOutlet} from "@angular/common";
import {FormulaTextComponent} from "../../shared/components/formula-text/formula-text.component";
import {MatIcon} from "@angular/material/icon";
import {MatTooltip} from "@angular/material/tooltip";
import {Observable, tap} from "rxjs";
import {SignalRService} from "../../shared/services/signalr.service";
import {DebugModeEnum, DebugRule, DebugView, LogKindEnum} from "../namespace/classes/debug";
import {blockHead} from "../../_reusable-components/rule/namespace/rule-items";

type Tab = 'rules' | 'variables' | 'log';

/**
 * The host's debugger (v0.31): stop the rules after every action (Step) or at breakpoints, see what is waiting to
 * run and which rule queued it, every rule's triggers evaluated now with the values they read, every variable
 * (hidden ones too) and the game log. Step back goes to before the last action. While stopped nobody can act.
 */
@Component({
  selector: 'app-debug-panel',
  imports: [AsyncPipe, MatIcon, MatTooltip, NgTemplateOutlet, FormulaTextComponent],
  templateUrl: './debug-panel.component.html',
  styleUrl: './debug-panel.component.scss'
})
export class DebugPanelComponent implements AfterViewChecked {
  private signalr = inject(SignalRService);

  readonly modes = DebugModeEnum;
  readonly kinds = LogKindEnum;
  readonly view$: Observable<DebugView | null>;

  tab: Tab = 'rules';
  /** Only rules whose triggers hold now (or with a breakpoint), to find "what would run" quickly. */
  onlyActive = false;

  /** The tab's scrolling area (the log keeps its newest line in sight there). */
  @ViewChild('tabBody') tabBody?: ElementRef<HTMLElement>;
  private logLength = 0;
  private scrollLog = false;

  private view: DebugView | null = null;

  constructor() {
    this.view$ = this.signalr.debug$.pipe(tap(view => {
      this.view = view;
      if (view && view.log.length !== this.logLength) {
        this.logLength = view.log.length;
        this.scrollLog = true;
      }
    }));
  }

  ngAfterViewChecked() {
    // New log lines: keep the newest in sight.
    if (this.scrollLog && this.tab === 'log' && this.tabBody) {
      this.tabBody.nativeElement.scrollTop = this.tabBody.nativeElement.scrollHeight;
      this.scrollLog = false;
    }
  }

  setMode(mode: DebugModeEnum) {
    this.signalr.debugSetMode(mode);
  }

  step() {
    this.signalr.debugStep();
  }

  continue() {
    this.signalr.debugContinue();
  }

  stepBack() {
    this.signalr.debugStepBack();
  }

  setTab(tab: Tab) {
    this.tab = tab;
    if (tab === 'log') this.scrollLog = true;
  }

  hasBreakpoint(view: DebugView, path: string): boolean {
    return view.ruleBreakpoints.includes(path);
  }

  toggleBreakpoint(view: DebugView, path: string) {
    const rules = this.hasBreakpoint(view, path)
      ? view.ruleBreakpoints.filter(p => p !== path)
      : [...view.ruleBreakpoints, path];
    this.signalr.debugSetBreakpoints(rules, view.watchedVariables);
  }

  isWatched(view: DebugView, id: number): boolean {
    return view.watchedVariables.includes(id);
  }

  toggleWatch(view: DebugView, id: number) {
    const watched = this.isWatched(view, id)
      ? view.watchedVariables.filter(v => v !== id)
      : [...view.watchedVariables, id];
    this.signalr.debugSetBreakpoints(view.ruleBreakpoints, watched);
  }

  /** A rule's triggers hold now (an event trigger never "holds": it waits for its event). */
  isActive(rule: DebugRule): boolean {
    return rule.triggers.some(t => t.holds === true);
  }

  visibleRules(view: DebugView): DebugRule[] {
    if (!this.onlyActive) return view.rules;
    return view.rules.filter(r => this.isActive(r) || this.hasBreakpoint(view, r.path));
  }

  /** The rule the next waiting action belongs to (highlighted in the rule list). */
  get nextRule(): string | null {
    return this.view?.queue[0]?.rulePath ?? null;
  }

  /** v0.53: a block's head, worded as in the rule editor. */
  readonly blockHead = blockHead;

  logClass(kind: LogKindEnum): string {
    return ['event', 'action', 'problem', 'trap', 'pause'][kind] ?? '';
  }
}
