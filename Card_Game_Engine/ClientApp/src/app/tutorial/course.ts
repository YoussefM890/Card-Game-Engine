import {Chapter, Choice, Idea, MIA, SAM, State, Step, Talk} from './chapter';
import {Along, isDone, isHere, isMended, toRedo} from './walk';

/**
 * v0.63: how far the player is in a chapter, what he was told on the way, and when a step is left behind. It knows nothing of the
 * page: the tutorial component asks it several times a second, and a test walks through every chapter with it
 * (tests/tutorial-walks.test.mjs).
 */
export class Course {
  at = 0;
  /** The furthest step he came to: he goes through those before it a second time. */
  most = 0;
  /** The step's question was answered right; of a task: Sam checked it, and all was right. */
  answered = false;
  /** What the player asked about his work. */
  asked: Along['asked'] = null;
  /** The idea he got last, and those he had already. */
  idea: Idea | null = null;
  private had: readonly Idea[] = [];
  /** Sam's button doesn't work, and he needs it here. */
  helpless = false;
  /** He came back to a talk: to its last page. */
  fromEnd = false;
  private here = false;
  private wandered = false;
  private strayed = 0;
  /** The talks that were held (also the line for a step that was repaired already), and the lines told in each step. */
  private readonly heard = new Set<string>();
  private readonly lines = new Map<string, number>();
  /** The steps that were left behind undone, because Sam's button didn't work. */
  private readonly letGo = new Set<string>();
  /** What he had no time to say. */
  private missed: readonly Talk[] = [];

  constructor(readonly chapter: Chapter) {}

  get step(): Step { return this.chapter.steps[this.at]; }

  /** He comes through this step a second time. */
  get again(): boolean { return this.at < this.most; }

  get told(): number { return this.again ? Infinity : this.lines.get(this.step.id) ?? 0; }

  along(): Along {
    const {answered, asked, again, told, wandered, strayed, helpless, idea} = this;
    return {answered, asked, again, told, wandered, strayed, helpless, idea};
  }

  goTo(at: number, answered = false) {
    if (at === this.at + 1 && !this.again) this.missed = [...this.missed, ...(this.step.tells ?? []).slice(this.told).flatMap(tell => tell.missed ? [{say: tell.missed, mood: 'laugh' as const}] : [])];
    if (this.helpless) this.letGo.add(this.step.id);
    this.at = at;
    this.most = Math.max(this.most, at);
    this.answered = answered;
    this.asked = this.idea = null;
    this.here = this.wandered = this.helpless = this.fromEnd = false;
    this.strayed = 0;
  }

  /** The game was put back to how it was at this step: all from here on is new again. */
  goBackTo(at: number) {
    for (const step of this.chapter.steps.slice(at)) {
      this.heard.delete(step.id);
      this.lines.delete(step.id);
    }
    this.missed = [];
    this.helpless = false;
    this.letGo.clear();
    this.goTo(at);
    this.most = at;
  }

  /** One step back: he stands at the last thing Sam says there. (`goBackTo` leads to the first.) */
  standAtEnd() {
    const {step} = this, tells = step.tells?.length ?? 0, more = !!(step.done || step.task || step.next || step.choices);
    this.fromEnd = !more && !tells;
    if (this.fromEnd) return;
    this.heard.add(step.id);
    this.lines.set(step.id, more ? tells : tells - 1);
  }

  /** Within the step Back only turns to what was said before, in lines and in pages: nothing is taken back. (Elsewhere Sam says none of it.) */
  turnsBack(now: State): boolean { return !this.again && isHere(this.step, now) && (this.told > 0 || !!this.step.talk && this.heard.has(this.step.id)); }

  turnBack() {
    const {step, told} = this;
    if (told > 0) return void this.lines.set(step.id, Math.min(told, step.tells?.length ?? 0) - 1);
    this.heard.delete(step.id);
    this.fromEnd = true;
  }

  /** Is he where the step happens? And how often did he leave from there? */
  look(now: State) {
    const here = isHere(this.step, now);
    if (this.here && !here) this.strayed++;
    this.here = here;
    this.wandered ||= here;
  }

  /** What Sam still has to say in the middle before this step. */
  talk(): readonly Talk[] | null {
    const talk = this.step.talk && !this.heard.has(this.step.id) && !this.again ? this.step.talk : [], all = [...this.missed, ...talk];
    return all.length ? all : null;
  }

  /** ... and this before all else. */
  saysFirst(talk: Talk) { this.missed = [talk]; }

  wasHeard() {
    this.heard.add(this.step.id);
    this.missed = [];
    this.fromEnd = false;
  }

  /** The player answered Sam's question, and not wrong. The step it goes on with, when that is another than the next one. */
  answer({to}: Choice): number | null {
    this.answered = !to;
    return to ? this.chapter.steps.findIndex(step => step.id === to) : null;
  }

  /** The next one that fits his game; after the last one they come again. */
  nextIdea({game}: State): Idea | null {
    const all = (this.step.ideas ?? []).filter(it => it.when?.(game) ?? true);
    if (all.every(it => this.had.includes(it))) this.had = this.idea ? [this.idea] : [];
    this.idea = all.find(it => !this.had.includes(it)) ?? null;
    if (this.idea) this.had = [...this.had, this.idea];
    return this.idea;
  }

  tellNext() { this.lines.set(this.step.id, this.told + 1); }

  /** Something was put back: Sam looks at the work again by himself. True: all of it is right, and it goes on as if he had been asked. */
  looksAgain(now: State): boolean {
    if (!this.step.task || this.answered || this.step.task.check(now).length) return false;
    this.answered = true;
    this.asked = null;
    return true;
  }

  /** What was right when Sam checked it isn't any more. */
  recheck(now: State) {
    if (this.step.task && this.answered && this.step.task.check(now).length) this.answered = false;
  }

  isDone(now: State, before: State): boolean {
    return !(this.step.talk && this.talk() && !isMended(this.step, now, before)) && isDone(this.step, now, before, this.along());
  }

  /** The line for a step that is repaired already, once in a chapter. */
  mendedLine(now: State, before: State): string | null {
    const line = this.step.mended?.say, key = 'mended:' + line;
    if (!line || this.heard.has(key) || !isMended(this.step, now, before)) return null;
    this.heard.add(key);
    return line;
  }

  /** Who should come in, or take a seat, by himself now: Sam first, then Mia. */
  comes(now: State): number | null {
    const {samComes, miaComes} = this.step, {table} = now;
    if (now.page !== 'table' || table.old) return null;
    if (samComes && (samComes !== 'again' || this.again) && table.sam?.seat !== SAM && table.seat !== SAM) return SAM;
    return miaComes && table.mia?.seat !== MIA && table.seat !== MIA ? MIA : null;
  }

  /** The step to go back to: what it made is gone. */
  toRedo(now: State): number | null { return toRedo(this.chapter, this.at, now, this.letGo); }

  /** The part of the chapter a step belongs to. */
  partOf(at: number): number {
    return Math.max(0, this.chapter.parts.filter((_, part) => this.partStart(part) <= at).length - 1);
  }

  partStart(part: number): number { return this.chapter.steps.findIndex(step => step.id === this.chapter.parts[part].from); }
}
