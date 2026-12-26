import {Component, ElementRef, OnInit, DestroyRef, inject, input} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormArray, FormBuilder, FormGroup, Validators} from '@angular/forms';
import {MatIcon} from '@angular/material/icon';
import {MatTooltip} from '@angular/material/tooltip';
import {ActionParameterEnum, TriggerParameterEnum} from '../../parameter/namespace/enums/parameter.enums';
import {TriggerEnum} from '../../trigger/namespace/enums/trigger.enum';
import {Parameter} from '../../parameter/namespace/classes/parameter';
import {SignalRService} from '../../../shared/services/signalr.service';
import {MissingNameService} from '../../../shared/services/missing-name.service';
import {VariableTypeEnum} from '../../../create-game/namespace/classes/variable';
import {createItemFormGroup} from '../../../create-game/import-rules/game-json';
import {everyRule, itemKind} from '../../rule/namespace/rule-items';
import {listParts, nameAsWritten} from '../../../shared/functions/pick-or-formula';
import {FormulaInkDirective} from '../../../shared/directives/formula-ink.directive';
import {canHold, choiceOf, onOf, ONLY_YES_NO, resultOf, settingOf, toVoteOn, VOTE_RESULTS, voteOnOf, VoteOn} from './vote-step';

/** One thing that can come out of a vote: its steps ask for it with a condition. */
interface Outcome {
  /** In "Add steps for Attack and Tie". */
  name: string;
  /** What the rule for it is called. */
  rule: string;
  condition: string;
  /** The same, however somebody wrote it, or picked it from the lists. */
  written: RegExp;
  picked?: string;
}

/** One answer of a question: a chip. */
interface Chip {
  value: string;
  display: string;
  description?: string;
}

const HOW_WON: Chip[] = [
  {value: 'most', display: 'the most votes', description: 'As many votes for another one is a tie: then none of them won.'},
  {value: 'all', display: 'every vote', description: 'Everybody has to vote for the same one, else none of them won.'},
];
/** The Condition trigger, a formula that is true or false. */
const CONDITION = 8;

/**
 * v0.60: what everybody votes on, how it is counted and who sees the votes, as questions with every answer in sight, and one
 * button that adds the steps for each result after the vote (IF it passed, OTHERWISE IF it is declined, OTHERWISE IF it is a tie).
 * What it is on and the variable of the result always go together: choosing one that doesn't fit makes or asks for one that does.
 */
@Component({
  selector: 'app-vote-settings',
  imports: [MatIcon, MatTooltip, FormulaInkDirective],
  template: `
    @if (part() === 'on') {
      @if (setting(VOTE_ON); as kinds) {
        <div class="line">
          <span class="name">{{ kinds.display }}</span>
          <div [attr.aria-label]="kinds.display" class="chips" role="group">
            @for (option of kinds.args; track option.value) {
              <button (click)="voteOn($any(option.value))" [attr.aria-pressed]="on === option.value" [matTooltip]="option.description ?? ''"
                      class="chip" type="button">{{ option.display }}</button>
            }
          </div>
        </div>
      }
    } @else {
      @if (needsTie) {
        <p class="needs">{{ variable.name }} needs the choice Tie as well, for when none of the others won. <button (click)="addTie()" type="button">Add Tie</button></p>
      }
      @if (on === 'choices' && variable) {
        <div class="line">
          <span class="name">They can vote for</span>
          <div aria-label="They can vote for" class="chips" role="group">
            @for (choice of choices; track choice.id) {
              <button (click)="allow(choice)" [attr.aria-pressed]="choice.allowed" [disabled]="choice.allowed && lastTwo"
                      [matTooltip]="choice.allowed ? (lastTwo ? 'A vote needs two choices or more' : 'Click: nobody can vote for it') : 'Nobody can vote for it. Click: they can'"
                      class="chip" type="button">{{ choice.name }}</button>
            }
            <button (click)="openBox(!boxOpen)" [attr.aria-pressed]="boxOpen" class="chip" matTooltip="A choice nobody can vote for this time, by a formula, e.g. game.Last_Plan"
                    type="button">less some, by a formula</button>
          </div>
        </div>
      } @else if (on === 'player') {
        <div class="line">
          <span class="name">They can vote for</span>
          <div aria-label="They can vote for" class="chips" role="group">
            <button (click)="anyPlayer(null)" [attr.aria-pressed]="!boxOpen && leftOut === null" class="chip" type="button">everybody</button>
            <button (click)="anyPlayer('me')" [attr.aria-pressed]="!boxOpen && leftOut === 'me'" class="chip" type="button">everybody but themselves</button>
            <button (click)="openBox(true)" [attr.aria-pressed]="boxOpen" class="chip"
                    matTooltip="Players nobody can vote for: names, me (the one who votes) or a formula" type="button">not some players</button>
          </div>
        </div>
      }
      @if (boxOpen) {
        <div class="line">
          <span class="name">Nobody can vote for</span>
          <input #box (blur)="typed = null" (input)="leaveOut(box.value)" [inkTakes]="on === 'player' ? 'players' : null" [placeholder]="on === 'player' ? 'e.g. me, game.players.where(p => p.Out)' : 'e.g. game.Last_Plan'"
                 [value]="typed ?? written" appFormulaInk aria-label="Nobody can vote for" class="written" type="text">
        </div>
      }
      @for (setting of questions; track setting.id) {
        <div class="line">
          <span class="name">{{ setting.display }}</span>
          <div [attr.aria-label]="setting.display" class="chips" role="group">
            @for (option of setting.args; track option.value) {
              <button (click)="choose(setting, option.value)" [attr.aria-pressed]="valueOf(setting) === option.value" [matTooltip]="option.description ?? ''"
                      class="chip" type="button">{{ option.display }}</button>
            }
          </div>
        </div>
      }
      @if (missing; as results) {
        <button (click)="addSteps()" class="steps" type="button"
                matTooltip="What happens after the vote: one IF for each result, right after this step">
          <mat-icon>call_split</mat-icon>Add steps for {{ results }}</button>
      }
    }
  `,
  styleUrl: './vote-settings.component.scss',
})
export class VoteSettingsComponent implements OnInit {
  private fb = inject(FormBuilder);
  private signalr = inject(SignalRService);
  private names = inject(MissingNameService);
  private destroyRef = inject(DestroyRef);
  private host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly TIE = ActionParameterEnum.Tie;
  readonly VOTE_ON = ActionParameterEnum.VoteOn;

  /** The step itself, in its rule's list. */
  readonly step = input.required<FormGroup>();
  /** What the step takes (the engine's catalog). */
  readonly definitions = input<Parameter[]>([]);
  /** What they vote on, asked before the variable it goes into; or all the rest, after the question. */
  readonly part = input<'on' | 'rest'>('rest');

  private before: {variable: string | null, on: VoteOn} | null = null;

  ngOnInit() {
    if (this.part() === 'on') return;
    this.before = {variable: this.read(ActionParameterEnum.Variable), on: this.on};
    // Another variable: what they vote on follows it, and what it can't hold is said no more (never a mix that can't work)
    this.parameters.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      const variable = this.read(ActionParameterEnum.Variable), before = this.before!;
      if (variable === before.variable && this.on === before.on) return;
      this.before = {variable, on: this.on};
      if (variable !== before.variable && this.variable) queueMicrotask(() => this.follow(before.on));
    });
  }

  private follow(before: VoteOn) {
    const said = this.read(this.VOTE_ON), variable = this.variable;
    if (!variable) return;
    if (said && (said === onOf(variable) || !canHold(variable, said as VoteOn) && canHold(variable, onOf(variable)))) this.write(this.VOTE_ON, null);
    if (this.on !== before || this.on === 'choices') this.write(ActionParameterEnum.LeaveOut, null);
    if (this.on !== 'yesno') this.onlyYesNoGoes();
    else if (!this.holdsTie && this.read(this.TIE) === 'tie') this.write(this.TIE, null);
  }

  private onlyYesNoGoes() {
    for (const id of ONLY_YES_NO) this.write(id, null);
  }

  setting(id: number): (Parameter & {args: any[]}) | null {
    return this.definitions().find(p => Number(p.id) === id) as any ?? null;
  }

  /** How it is counted and who sees the votes, as they are asked for this kind of vote. */
  get questions(): {id: number, display: string, args: Chip[], defaultValue?: string}[] {
    const passes = this.setting(ActionParameterEnum.Passes), tie = this.setting(this.TIE), seen = this.setting(ActionParameterEnum.ShowVotes);
    return [
      passes && (this.on === 'yesno' ? passes : this.howWon ??= {...passes, display: 'It is won with', args: HOW_WON}),
      this.on === 'yesno' && !this.everyVote ? tie : null, seen,
    ].filter(q => !!q) as any;
  }

  private howWon: any = null;

  private get parameters(): FormArray {
    return this.step().get('parameters') as FormArray;
  }

  private get variables(): any[] {
    return this.signalr.createGameForm?.value.variables ?? [];
  }

  private read(id: number): string | null {
    return settingOf(this.parameters.value, id);
  }

  private write(id: number, value: unknown) {
    const boxes = this.parameters;
    const at = boxes.controls.findIndex(b => Number(b.value.id) === id);
    if (value == null) {
      if (at < 0) return;
      boxes.removeAt(at);
    } else if (at >= 0) boxes.at(at).get('value')!.setValue(value);
    else boxes.push(this.fb.group({id: [id, Validators.required], value: [value, Validators.required]}));
    boxes.markAsDirty();
  }

  get on(): VoteOn {
    return voteOnOf(this.parameters.value, this.variables);
  }

  /** The variable the result goes into (null: none picked yet). */
  get variable(): any {
    return resultOf(this.parameters.value, this.variables);
  }

  private get holdsTie(): boolean {
    return Number(this.variable?.type) === VariableTypeEnum.Enum && !!choiceOf(this.variable, 'Tie');
  }

  get needsTie(): boolean {
    return this.on === 'choices' && !!this.variable && !this.holdsTie;
  }

  private get everyVote(): boolean {
    return this.read(ActionParameterEnum.Passes)?.toLowerCase() === 'all';
  }

  /** What is chosen, or what the engine does when it isn't said (a tie: what the variable can hold; none yet: nothing). */
  valueOf(setting: {id: number, defaultValue?: string}): string | null {
    const said = this.read(Number(setting.id))?.toLowerCase();
    if (said) return said;
    if (Number(setting.id) !== this.TIE) return setting.defaultValue ?? null;
    return !this.variable ? null : this.holdsTie ? 'tie' : 'declined';
  }

  choose(setting: {id: number, defaultValue?: string}, value: string): void {
    const id = Number(setting.id);
    if (id === this.TIE && value === 'tie') {
      this.tieOfItsOwn(() => this.write(id, value));
      return;
    }
    // What it is anyway isn't written, so the file stays small
    this.write(id, value === setting.defaultValue ? null : value);
    if (id === ActionParameterEnum.Passes && value === 'all') this.write(this.TIE, null);
  }

  // ---- what they vote on

  /** The variable has to hold it: the one picked, else one the game has for it (the list asks which), else a new one. */
  voteOn(on: VoteOn): void {
    if (on === this.on && (!this.variable || canHold(this.variable, on))) return;
    const set = () => {
      if (on !== 'yesno') this.onlyYesNoGoes();
      this.write(ActionParameterEnum.LeaveOut, null);
      this.write(this.VOTE_ON, on === onOf(this.variable) ? null : on);
    };
    if (canHold(this.variable, on)) {
      set();
      if (this.needsTie) this.addTie();
    } else if (!this.variable && on === 'yesno' || this.variables.some(v => canHold(v, on) && (on !== 'choices' || choiceOf(v, 'Tie') && onOf(v) === on))) {
      if (this.variable || on !== 'yesno') this.write(ActionParameterEnum.Variable, ''); // (its box asks which)
      set();
    } else this.newVariable(on, set);
  }

  addTie(): void {
    void this.names.make('choice', {name: 'Tie'}, this.variable.name);
  }

  // ---- who or what can be voted for

  /** The box for names and formulas is open though nothing is written in it yet. */
  private opened = false;
  /** What is being typed there (null: what the step holds). */
  typed: string | null = null;

  get leftOut(): string | null {
    return this.read(ActionParameterEnum.LeaveOut);
  }

  private isChoice(part: string, option: any): boolean {
    return part.toLowerCase() === String(option.name ?? '').trim().toLowerCase() || part === String(option.id) && !choiceOf(this.variable, part);
  }

  get choices(): {id: number, name: string, allowed: boolean}[] {
    const parts = listParts(this.leftOut);
    return toVoteOn(this.variable).map(o => ({id: o.id, name: o.name, allowed: !parts.some(part => this.isChoice(part, o))}));
  }

  get lastTwo(): boolean {
    return this.choices.filter(c => c.allowed).length <= 2;
  }

  /** What the box holds: all that is left out, without the choices that have a chip of their own. */
  get written(): string {
    if (this.on === 'player') return this.leftOut ?? '';
    const options = this.variable?.options ?? [];
    return listParts(this.leftOut).filter(part => !options.some((o: any) => this.isChoice(part, o))).join(', ');
  }

  get boxOpen(): boolean {
    return this.on !== 'yesno' && !!(this.opened || this.typed !== null || (this.on === 'player' ? this.leftOut !== null && this.leftOut !== 'me' : this.written));
  }

  openBox(open: boolean): void {
    if (open) this.opened = true;
    else {
      this.leaveOut('');
      this.typed = null;
      this.opened = false;
    }
  }

  anyPlayer(leftOut: string | null): void {
    this.opened = false;
    this.typed = null;
    this.write(ActionParameterEnum.LeaveOut, leftOut);
  }

  /** A choice can be voted for, or not any more. Its name is written, which follows when the choice gets another one. */
  allow(choice: {id: number, allowed: boolean}): void {
    this.leave(this.choices.filter(c => c.id === choice.id ? choice.allowed : !c.allowed), this.written);
  }

  leaveOut(text: string): void {
    this.typed = text;
    this.opened = true;
    if (this.on === 'player') this.write(ActionParameterEnum.LeaveOut, text.trim() || null);
    else this.leave(this.choices.filter(c => !c.allowed), text);
  }

  private leave(choices: {id: number, name: string}[], more: string): void {
    const parts = [...choices.map(c => c.name.includes(',') ? String(c.id) : c.name.trim()), ...listParts(more)];
    this.write(ActionParameterEnum.LeaveOut, parts.join(', ') || null);
  }

  // ---- the variable of the result

  /** Makes sure the result goes where a tie can lie: a Choice variable gets the choice, else a new variable takes it. */
  private async tieOfItsOwn(then: () => void): Promise<void> {
    if (this.holdsTie) return then();
    const variable = this.variable;
    if (Number(variable?.type) === VariableTypeEnum.Enum && choiceOf(variable, 'Passed') && choiceOf(variable, 'Declined')) {
      if (await this.names.make('choice', {name: 'Tie'}, variable.name)) then();
      return;
    }
    this.newVariable('yesno', then);
  }

  private newVariable(on: VoteOn, then: () => void) {
    const start = VOTE_RESULTS[on];
    const taken = new Set(this.variables.map((v: any) => nameAsWritten(String(v.name ?? '')).toLowerCase()));
    let name = start.name;
    for (let n = 2; taken.has(name.toLowerCase()); n++) name = `${start.name}_${n}`;
    this.names.openNew('variable', this.host.nativeElement, {...structuredClone(start), name}, created => {
      this.write(ActionParameterEnum.Variable, created.item.id);
      then();
    });
  }

  // ---- the steps for each result

  /** What can come out, as it is counted now (no variable yet: a yes or no, without conditions). */
  private get outcomes(): Outcome[] {
    const variable = this.variable, type = Number(variable?.type);
    const name = `game.${nameAsWritten(String(variable?.name ?? ''))}`;
    const read = `${name.replace(/[^\p{L}\p{N}_]/gu, '\\$&')}(?![\\p{L}\\p{N}_])`;
    if (this.on === 'player') return [
      {name: 'who won', rule: 'Somebody won', condition: `${name} <> ""`, written: new RegExp(`${read}\\s*(<>|!=)\\s*""`, 'iu')},
      {name: 'a tie', rule: 'Nobody won', condition: `${name} = ""`, written: new RegExp(`${read}\\s*==?\\s*""`, 'iu')},
    ];
    const tie = this.on === 'choices' ? this.holdsTie : !this.everyVote && (!variable || this.holdsTie && [null, 'tie'].includes(this.read(this.TIE)));
    const results = [...this.on === 'choices' ? this.choices.filter(c => c.allowed).map(c => c.name) : ['Passed', 'Declined'], ...tie ? ['Tie'] : []];
    return results.map(result => {
      const rule = result === 'Tie' ? 'A tie' : result, passed = result === 'Passed';
      if (type === VariableTypeEnum.Boolean) return {
        name: result, rule, condition: passed ? name : `not ${name}`, picked: String(passed),
        written: new RegExp(passed ? `(?<!not\\s+)${read}(?!\\s*=\\s*(no|false))` : `not\\s+${read}|${read}\\s*=\\s*(no|false)`, 'iu'),
      };
      const word = result.replace(/[^\p{L}\p{N}_\s]/gu, '\\$&');
      return {
        name: result, rule, condition: `${name} = "${result}"`, picked: String(choiceOf(variable, result)?.id),
        written: new RegExp(`${read}\\s*==?\\s*("${word}"|${word}(?![\\p{L}\\p{N}_]))`, 'iu'),
      };
    });
  }

  /** Whether an inner rule asks for this result, as a condition or picked from the lists. */
  private asks(rule: any, outcome: Outcome): boolean {
    return (rule?.triggers ?? []).some((trigger: any) => {
      const of = (id: number) => String(trigger.parameters?.find((p: any) => Number(p.id) === id)?.value ?? '');
      return Number(trigger.id) === TriggerEnum.Variable
        ? of(TriggerParameterEnum.Variable) === String(this.variable.id) && of(TriggerParameterEnum.EqualTo).toLowerCase() === outcome.picked
        : (trigger.parameters ?? []).some((p: any) => outcome.written.test(String(p.value ?? '')));
    });
  }

  /** The steps after this one in its list. */
  private get after(): any[] {
    const list = this.step().parent as FormArray;
    return list.controls.slice(list.controls.indexOf(this.step()) + 1).map(c => c.value);
  }

  /** The results no step after the vote asks about yet, so nothing is offered twice. */
  private get left(): Outcome[] {
    if (!this.variable) return this.outcomes;
    const rules = this.after.filter(item => itemKind(item) === 'rule').flatMap(item => everyRule([item.rule]));
    return this.outcomes.filter(outcome => !rules.some(rule => this.asks(rule, outcome)));
  }

  /** "Passed, Declined and Tie" (null: every result has its steps, the step is in no list, or its choices aren't known yet). */
  get missing(): string | null {
    if (!(this.step().parent instanceof FormArray) || !this.variable && this.on !== 'yesno') return null;
    const left = this.left;
    return left.length ? left.map(o => o.name).join(', ').replace(/, ([^,]*)$/, ' and $1') : null;
  }

  addSteps(): void {
    if (!this.variable) {
      this.newVariable('yesno', () => {
        if (!this.everyVote) this.write(this.TIE, 'tie');
        this.addSteps();
      });
      return;
    }
    // Right after the vote, and after what already asks for one of its results: a tie added later comes last
    const list = this.step().parent as FormArray, left = this.left, after = this.after, all = this.outcomes;
    let there = 0;
    while (there < after.length && itemKind(after[there]) === 'rule' && all.some(outcome => this.asks(after[there].rule, outcome))) there++;
    const at = list.controls.indexOf(this.step()) + 1 + there;
    left.forEach((outcome, i) => list.insert(at + i, createItemFormGroup(this.fb, {
      rule: {
        description: outcome.rule,
        triggers: [{id: CONDITION, parameters: [{id: TriggerParameterEnum.Condition, value: outcome.condition}]}], actions: [],
        ...(there + i > 0 ? {otherwise: true} : {}),
      },
    })));
    list.markAsDirty();
  }
}
