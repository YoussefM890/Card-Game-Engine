import {Injectable, inject, signal} from '@angular/core';
import {Subject, Subscription, debounceTime} from 'rxjs';
import {ConfigService} from './config.service';
import {withoutPictures} from '../../create-game/namespace/classes/card-pictures';
import {SignalRService} from './signalr.service';
import {
  CreatorContext,
  CreatorField,
  draftOver,
  NAME_CREATORS,
  NameCreator
} from '../../create-game/namespace/classes/name-creators';
import {nameTakenProblem, sameName} from '../functions/names-rule';

/** What a formula box takes (POST api/names/missing "takes"): its guess of a missing name's type starts there. */
export type Takes = 'number' | 'condition' | 'text' | 'player' | 'players' | 'cells' | 'cards'
  | 'color' | 'icon' | 'sound' // v0.57: one of a list
  | 'effect' | 'animation' | 'ends' | 'spots' | 'effectText'; // v0.59: an effect, where it comes from or goes to, and its words

/** A name the engine offers instead ("Did you mean"): nearest first. */
export interface CloseName {
  kind: string;
  name: string;
  of?: string | null;
}

/** One thing a missing name could be, with the thing ready to add (the game file's own shape, no id). */
export interface NameCandidate {
  kind: string;
  /** A column's table, a choice's variable. */
  of?: string | null;
  /** Plain words for the strip ("a number each player has"). */
  words: string;
  /** Create automatically may be offered (one kind fits, all is told, no close name). */
  sure: boolean;
  draft: any;
}

/** A name written in a formula that names nothing of the game (the contract of v0.49, POST api/names/missing). */
export interface MissingName {
  name: string;
  /** Its place in the text as written (end one past). */
  start: number;
  end: number;
  /** v0.50: reference = after game., table = after tables., member = after any other dot. */
  writtenAs: 'reference' | 'table' | 'member' | 'call' | 'word' | 'text';
  close: CloseName[];
  /** The name exists as another kind: one line saying how to write it ("Total is a function: write Total(...)"). */
  otherKind?: string | null;
  candidates: NameCandidate[];
}

/** Where a missing name was typed, to come back to ("Back to Rule 2.1"), with the caret after the name. */
export interface ReturnPlace {
  section: string;
  /** The place in the game file that holds the field (rules), or null. */
  pointer: string | null;
  /** What the page marks the holder with (data-focus) when it is no pointer ("function:2"). */
  key: string | null;
  words: string;
  /** The field's text when it was left, to find the field again. */
  text: string;
  caret: number;
}

/** A thing made for a missing name: what it became and where it went. */
export interface Created {
  kind: string;
  of: string | null;
  item: any;
  /** Where it is in the game file (applied) or would be (a page's draft). */
  pointer: string;
  /** Into the applied game, or into the open page's draft (its own list). */
  into: 'game' | 'draft';
}

/**
 * What the builder does for the strip and the form (create-game registers itself): the game as the open page
 * would apply it, and every write. Kept apart so the strip knows nothing of form groups and pages.
 */
export interface NameCreatorHost {
  /** The game as the open page would apply it (its draft laid over the applied game). */
  game(): any;
  /** The same, not copied (lists are shared with the builder): only to read its names, never to change. */
  namesGame(): any;
  context(): CreatorContext;
  /** The page open now. */
  section(): string;
  /** Adds the thing (tagged made-for-you when `tag`): into the open page's draft when it is its list, else the game. */
  create(kind: string, draft: any, of: string | null, tag: boolean): Promise<Created | { problem: string }>;
  /** Takes a thing just made away again, when nobody changed it since. False: it was changed or is gone. */
  undo(created: Created): boolean;
  /**
   * Makes the thing (untagged) and shows it on its page, or only opens the page (players, sides: `draft` null).
   * A page with edits that can't be applied stays: the answer says why.
   */
  openPage(kind: string, draft: any | null, of: string | null, from: ReturnPlace | null): Promise<string | null>;
  /** The open page has edits that are not applied. */
  pageHasEdits(): boolean;
  /** Back to where a name was typed (after applying the page, when it has edits). */
  goBack(place: ReturnPlace): Promise<void>;
  /** The game as applied (not a copy: read it, never change it). */
  applied(): any;
  /** "It's right" on the Checks page: the thing at this place is no longer made for you (no pointer: every one). */
  approveAt(pointer?: string): void;
  /** v0.53: "Mark as safe" on the Checks page (or back: not safe), by the finding's words. */
  markSafe(message: string, safe: boolean): void;
  /** "It's right" on a page: this thing (as its page holds it) is no longer made for you. */
  approveThing(kind: string, item: any, of: string | null): void;
  /** Words for the place that holds a field ("Rule 2.1", "the function isSet"). */
  placeWords(section: string, mark: string | null): string;
}

/** The strip above a formula field: the missing name it is about, and how to come back. */
export interface StripState {
  input: HTMLInputElement;
  missing: MissingName;
  place: ReturnPlace;
  /** Said instead of the offers ("Finish this page first, or use Create…"). */
  note?: string | null;
}

/** "Made Bonus · Undo" right after a create or a replacement, until the field is left. */
export interface MadeState {
  input: HTMLInputElement | null;
  label: string;
  undo: () => void;
}

/** The small form: a draft drawn from its kind's fields. */
export interface FormState {
  creator: NameCreator;
  of: string | null;
  draft: any;
  title: string;
  words: string;
  problem: string | null;
  /** What already has the draft's name (one name, one thing): said under the name, and Create waits. */
  taken: string | null;
  /** The field it was opened from (its text and caret come back on close), and the name there. */
  input: HTMLInputElement | null;
  selection: [number, number] | null;
  missing: MissingName | null;
  /** What it lies next to on a desktop (the field, or the list it was opened from). */
  anchor: HTMLElement | null;
  /** Called with what was made (a list selects it). */
  done?: (created: Created) => void;
}

/**
 * v0.49: names written in formulas that name nothing of the game. Asks the engine (POST api/names/missing) after
 * a 400 ms pause, keeps the answers per text until the game's names change, and holds what the strip, the small
 * form and the Back pill show (`<app-missing-name>` draws them, the formula fields feed them).
 */
/** The functions a function of the game asks, each once: isSet(cards) + random(1, 6) asks isSet and random. */
function callsOf(f: any): string[] {
  const text = [f?.formula, ...(f?.with ?? []).map((w: any) => w?.formula)].join(' ');
  return [...new Set([...text.matchAll(/([\p{L}_][\p{L}\p{N}_]*)\s*\(|\.(random)\b/gu)].map(m => m[1] ?? m[2]))].sort();
}

@Injectable({providedIn: 'root'})
export class MissingNameService {
  private config = inject(ConfigService);
  private signalr = inject(SignalRService);

  /** The builder, while it is open. */
  host: NameCreatorHost | null = null;

  readonly strip = signal<StripState | null>(null);
  readonly made = signal<MadeState | null>(null);
  readonly form = signal<FormState | null>(null);
  /** One level: where to come back to after "On its page" (the browser's Back still walks every step). */
  readonly returnTo = signal<ReturnPlace | null>(null);
  /** The game's names changed since the answers kept: fields look again. */
  readonly version = signal(0);
  /** Alt+Enter in a field: the strip takes the focus. */
  readonly focusStrip$ = new Subject<void>();

  private answers = new Map<string, { stamp: string, missing: MissingName[] }>();
  private stampNow = '';
  private waiting = new Map<HTMLInputElement, { timer: ReturnType<typeof setTimeout>, resolve: (m: MissingName[] | null) => void }>();
  /** Names hidden with × or Esc, per field (writing first and creating later is allowed). */
  private dismissed = new WeakMap<HTMLInputElement, Set<string>>();
  /** What things made for you into a page's draft were (approving by changing compares with it). */
  private madeAs = new Map<string, any>();

  private watching: Subscription | null = null;

  /** The builder opened: it makes and shows things from now on. */
  attach(host: NameCreatorHost) {
    this.host = host;
    this.watching?.unsubscribe();
    // The game's names may have changed (a page applied, a game loaded): the answers kept may be wrong now
    this.watching = this.signalr.createGameForm?.valueChanges.pipe(debounceTime(300)).subscribe(() => this.restamp()) ?? null;
  }

  /** The builder closed: nothing is offered until it opens again. */
  detach(host: NameCreatorHost) {
    if (this.host !== host) return;
    this.host = null;
    this.watching?.unsubscribe();
    this.watching = null;
    this.strip.set(null);
    this.made.set(null);
    this.form.set(null);
    this.returnTo.set(null);
  }

  /** The answer kept for this text, while the game's names are as they were (null: not known). */
  known(text: string, takes: Takes | null, locals: string[] | null, table: string | null = null, chance = false): MissingName[] | null {
    const kept = this.answers.get(this.key(text, takes, locals, table, chance));
    return kept && kept.stamp === this.stampNow ? kept.missing : null;
  }

  /**
   * Asks the engine for the missing names of a field's text, after a 400 ms pause (a newer ask for the same field
   * replaces this one: it gives null). Unknown names never stop the field: any failure is "nothing missing".
   * `table`: the field is a cell (or a column's formula) of that table: its other columns are known there.
   * `chance` (v0.61): the field may ask chance (chanceAt), so random may be what was meant.
   */
  ask(input: HTMLInputElement, text: string, takes: Takes | null, locals: string[] | null,
      table: string | null = null, chance = false): Promise<MissingName[] | null> {
    const before = this.waiting.get(input);
    if (before) {
      clearTimeout(before.timer);
      before.resolve(null);
    }
    return new Promise(resolve => {
      const timer = setTimeout(async () => {
        this.waiting.delete(input);
        resolve(await this.lookUp(text, takes, locals, table, chance));
      }, 400);
      this.waiting.set(input, {timer, resolve});
    });
  }

  /** At once, without the pause (after a create: the field shows what is still missing). */
  async lookUp(text: string, takes: Takes | null, locals: string[] | null, table: string | null = null, chance = false): Promise<MissingName[]> {
    if (!this.host || !/[A-Za-z]/.test(text ?? '')) return [];
    const game = this.host.game();
    const stamp = this.stampOf(game);
    if (stamp !== this.stampNow) {
      this.stampNow = stamp;
      this.version.update(v => v + 1);
    }
    const key = this.key(text, takes, locals, table, chance);
    const kept = this.answers.get(key);
    if (kept && kept.stamp === stamp) return kept.missing;
    const missing = await this.post(game, text, takes, locals, table, chance);
    if (missing === null) return [];
    if (this.answers.size > 500) this.answers.clear();
    this.answers.set(key, {stamp, missing});
    return missing;
  }

  /** The game's names may have changed: answers are kept only while they are what they were. */
  restamp() {
    if (!this.host) return;
    const stamp = this.stampOf(this.host.game());
    if (stamp === this.stampNow) return;
    this.stampNow = stamp;
    this.version.update(v => v + 1);
  }

  // ---- what the fields say

  /** A field shows its strip for this missing name, or none (`input`: only if the strip is that field's). */
  show(state: StripState | null, input?: HTMLInputElement) {
    const now = this.strip();
    if (!state) {
      if (now && (!input || now.input === input) && !this.formFor(now.input)) this.strip.set(null);
      return;
    }
    if (this.isDismissed(state.input, state.missing.name)) {
      if (now?.input === state.input) this.strip.set(null);
      return;
    }
    if (now && now.input === state.input && now.missing.name === state.missing.name && now.missing.start === state.missing.start
      && now.missing.candidates.length === state.missing.candidates.length && now.missing.close.length === state.missing.close.length) return;
    this.strip.set(state);
  }

  /** A field was left: its strip and its "Made ... Undo" go, unless the focus went into the strip or the form. */
  left(input: HTMLInputElement, into: Element | null) {
    if (into && into.closest('app-missing-name')) return;
    if (this.form()?.input === input) return;
    if (this.strip()?.input === input) this.strip.set(null);
    if (this.made()?.input === input) this.made.set(null);
  }

  /** × or Esc: this name is not offered again in this field. */
  dismiss() {
    const strip = this.strip();
    if (!strip) return;
    const hidden = this.dismissed.get(strip.input) ?? new Set<string>();
    hidden.add(strip.missing.name.trim().toLowerCase());
    this.dismissed.set(strip.input, hidden);
    this.strip.set(null);
    strip.input.focus();
  }

  isDismissed(input: HTMLInputElement, name: string): boolean {
    return !!this.dismissed.get(input)?.has(name.trim().toLowerCase());
  }

  private formFor(input: HTMLInputElement): boolean {
    return this.form()?.input === input;
  }

  // ---- the offers

  /** "Did you mean": only that name is written over, the rest of the text stays; Undo puts it back. */
  replace(close: CloseName) {
    const strip = this.strip();
    if (!strip) return;
    const {input, missing} = strip;
    const old = input.value;
    const now = old.slice(0, missing.start) + close.name + old.slice(missing.end);
    this.write(input, now, missing.start + close.name.length);
    this.strip.set(null);
    this.made.set({
      input, label: `Wrote ${close.name}`,
      undo: () => this.write(input, old, missing.end),
    });
  }

  /** "Create…": the small form, filled from the engine's guess. */
  openForm(candidate: NameCandidate) {
    const strip = this.strip();
    const creator = NAME_CREATORS[candidate.kind];
    if (!creator?.fields || !this.host) return;
    const input = strip?.input ?? null;
    this.form.set({
      creator, of: candidate.of ?? null, draft: draftOver(creator, candidate.draft, this.host.context()),
      title: `New ${creator.label}${candidate.of ? ` of ${candidate.of}` : ''}`, words: candidate.words, problem: null,
      taken: null, input, selection: input ? [input.selectionStart ?? input.value.length, input.selectionEnd ?? input.value.length] : null,
      missing: strip?.missing ?? null, anchor: input,
    });
    this.checkTaken();
  }

  /** "+ New variable…" at the end of a list: the same form, empty; `done` gets what was made (the list picks it). */
  openNew(kind: string, anchor: HTMLElement | null, start: any, done: (created: Created) => void, of: string | null = null) {
    const creator = NAME_CREATORS[kind];
    if (!creator?.fields || !this.host) return;
    const draft = draftOver(creator, {...start, name: start?.name ?? ''}, this.host.context());
    // A list that takes one type of variable starts the form at that type, with its empty start value
    if (start?.type != null) creator.changed?.(draft, 'type', this.host.context());
    this.form.set({
      creator, of, draft, title: `New ${creator.label}`, words: '', problem: null, taken: null, input: null,
      selection: null, missing: null, anchor, done,
    });
    this.checkTaken();
  }

  /** Makes a thing at once, where a button said which (no form). False: it couldn't be made. */
  async make(kind: string, draft: any, of: string | null = null): Promise<boolean> {
    if (!this.host) return false;
    return !('problem' in await this.host.create(kind, draftOver(NAME_CREATORS[kind], draft, this.host.context()), of, false));
  }

  /** The form's field changed: its kind keeps the draft sensible (and shows other fields). */
  changed(key: string) {
    const form = this.form();
    if (!form || !this.host) return;
    form.creator.changed?.(form.draft, key, this.host.context());
    // v0.49, one name, one thing: a name another thing of the game has is said while it is typed, and stays said
    // while other fields change (a kind or whose can change what the name clashes with)
    this.form.set({...form, problem: null, taken: this.nameTaken(form)});
  }

  private checkTaken() {
    const form = this.form();
    if (form) this.form.set({...form, taken: this.nameTaken(form)});
  }

  /** What already has the form's name, for the kinds the name rule covers (names-rule.ts). */
  private nameTaken(form: FormState): string | null {
    const game = this.host?.namesGame();
    const table = (game?.tables ?? []).findIndex((t: any) => sameName(t?.name, form.of));
    const place: Record<string, string> = {
      variable: '/variables/-', table: '/tables/-', function: '/functions/-', timer: '/timers/-', column: `/tables/${table}/columns/-`,
    };
    const at = place[form.creator.kind];
    return at && String(form.draft?.name ?? '').trim() ? nameTakenProblem(game, form.draft.name, at, form.draft?.scope) : null;
  }

  fields(): CreatorField[] {
    const form = this.form();
    return form?.creator.fields && this.host ? form.creator.fields(form.draft, this.host.context()) : [];
  }

  /** Cancel: the field gets its text and caret back. */
  closeForm() {
    const form = this.form();
    this.form.set(null);
    if (form?.input) this.giveBack(form.input, form.selection);
  }

  /** Create (in the form): never tagged, the person saw it. The name in the text follows the form's name. */
  async submitForm() {
    const form = this.form();
    if (!form || !this.host) return;
    form.draft.name = String(form.draft.name ?? '').trim().replace(/\s+/g, ' ');
    const taken = this.nameTaken(form);
    if (taken) {
      this.form.set({...form, taken});
      return;
    }
    const problem = form.creator.problem?.(form.draft, this.host.game(), form.of) ?? null;
    if (problem) {
      this.form.set({...form, problem});
      return;
    }
    const created = await this.host.create(form.creator.kind, form.draft, form.of, false);
    if ('problem' in created) {
      this.form.set({...form, problem: created.problem});
      return;
    }
    this.form.set(null);
    form.done?.(created);
    if (!form.input) return;
    const input = form.input;
    const old = input.value;
    let caret = form.selection?.[0] ?? old.length;
    const typed = form.missing?.name ?? '';
    if (form.missing && form.draft.name !== typed && old.slice(form.missing.start, form.missing.end) === typed) {
      this.write(input, old.slice(0, form.missing.start) + form.draft.name + old.slice(form.missing.end), undefined);
      caret = form.missing.start + form.draft.name.length;
    }
    this.giveBack(input, [caret, caret]);
    this.afterCreate(input, created, old);
  }

  /** "Create automatically": made at once from the guess, tagged "made for you" until someone approves it. */
  async createAuto(candidate: NameCandidate) {
    const strip = this.strip();
    if (!strip || !this.host) return;
    const creator = NAME_CREATORS[candidate.kind];
    const draft = draftOver(creator, candidate.draft, this.host.context());
    const created = await this.host.create(candidate.kind, draft, candidate.of ?? null, true);
    if ('problem' in created) {
      this.strip.set({...strip, note: created.problem});
      return;
    }
    if (created.into === 'draft') this.madeAs.set(this.madeKey(created.kind, created.item, created.of), JSON.parse(JSON.stringify(created.item)));
    strip.input.focus();
    this.afterCreate(strip.input, created, strip.input.value);
  }

  /** "On its page ↗" (made untagged, then shown), or "Open the Players page" for players and sides. */
  async onItsPage(candidate: NameCandidate | null, kind: string) {
    const strip = this.strip();
    if (!this.host) return;
    const place = strip ? {
      ...strip.place, text: strip.input.value, caret: strip.missing.end,
      words: this.host.placeWords(strip.place.section, strip.place.pointer ?? strip.place.key),
    } : null;
    const creator = NAME_CREATORS[candidate?.kind ?? kind];
    const draft = candidate && creator ? draftOver(creator, candidate.draft, this.host.context()) : null;
    const problem = await this.host.openPage(candidate?.kind ?? kind, draft, candidate?.of ?? null, place);
    if (problem && strip) this.strip.set({...strip, note: problem});
  }

  /** What a thing made for you into a page's draft was when it was made (undefined: not known). */
  madeAsBefore(kind: string, item: any, of: string | null): any | undefined {
    return this.madeAs.get(this.madeKey(kind, item, of));
  }

  /** Things made for you into a page's draft and approved there before Apply. */
  private approvedInDraft = new Set<string>();

  approvedBefore(kind: string, item: any, of: string | null): boolean {
    return this.approvedInDraft.has(this.madeKey(kind, item, of));
  }

  /**
   * Whether a page shows "made for you" on a thing: it is tagged, and its applied self (when it has one) still is,
   * so "It's right" shows at once without changing the page's draft.
   */
  isMadeForYou(kind: string, item: any, of: string | null): boolean {
    if (!item?.madeForYou || !this.host) return false;
    const found = NAME_CREATORS[kind]?.find?.(this.host.applied(), item, of);
    return found ? !!found.list[found.index]?.madeForYou : !this.approvedBefore(kind, item, of);
  }

  /** "It's right" on a page's chip. */
  approveThing(kind: string, item: any, of: string | null) {
    if (!this.host) return;
    const found = NAME_CREATORS[kind]?.find?.(this.host.applied(), item, of);
    if (found) this.host.approveThing(kind, item, of);
    else this.approvedInDraft.add(this.madeKey(kind, item, of));
  }

  private madeKey(kind: string, item: any, of: string | null): string {
    return `${kind}|${String(of ?? '').trim().toLowerCase()}|${item?.id ?? String(item?.name ?? '').trim().toLowerCase()}`;
  }

  private afterCreate(input: HTMLInputElement, created: Created, textBefore: string) {
    const name = String(created.item?.name ?? '');
    this.strip.set(null);
    this.made.set({
      input, label: `Made ${name}`,
      undo: () => {
        if (!this.host?.undo(created)) return;
        if (input.value !== textBefore) this.write(input, textBefore, undefined);
      },
    });
    this.restamp();
  }

  /** The field gets the focus back with its caret where it was. */
  private giveBack(input: HTMLInputElement, selection: [number, number] | null) {
    if (!input.isConnected) return;
    input.focus();
    if (selection) input.setSelectionRange(selection[0], selection[1]);
  }

  /** Writes a field's text the way typing does, so its form (reactive or ngModel) follows. */
  write(input: HTMLInputElement, text: string, caret: number | undefined) {
    input.value = text;
    input.dispatchEvent(new Event('input', {bubbles: true}));
    if (caret !== undefined && input.isConnected) {
      input.focus();
      input.setSelectionRange(caret, caret);
    }
  }

  // ---- inside

  private key(text: string, takes: Takes | null, locals: string[] | null, table: string | null, chance: boolean): string {
    return `${chance ? 'chance' : ''}${takes ?? ''}\u0001${(locals ?? []).join(',')}\u0001${table ?? ''}\u0001${text}`;
  }

  /** The parts of a game that hold names: answers kept for a text stay right while these stay the same. */
  /** What of the game a formula's names depend on (its names, types and choices): the same stamp, the same answers. */
  stampOf(game: any): string {
    const names = (list: any[] | undefined, more: (x: any) => unknown = () => null) =>
      (list ?? []).map(x => [x?.name ?? x?.role, more(x)]);
    return JSON.stringify([
      names(game?.variables, v => [v?.type, v?.scope, (v?.options ?? []).map((o: any) => o?.name)]),
      names(game?.tables, t => (t?.columns ?? []).map((c: any) => [c?.name, c?.type]).concat([t?.key])),
      // (v0.61: and what it calls: a function that asks chance is offered only where chance may be asked)
      names(game?.functions, f => [(f?.inputs ?? []).map((i: any) => [i?.name, i?.type]), callsOf(f)]),
      names(game?.players), names(game?.teams), names(game?.manualTriggers), game?.cardColumns ?? null,
    ]);
  }

  private async post(game: any, text: string, takes: Takes | null, locals: string[] | null,
                     table: string | null, chance: boolean): Promise<MissingName[] | null> {
    try {
      const response = await fetch(`${this.config.baseUrl}/api/names/missing`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({game: withoutPictures(game), text, takes, locals: locals?.length ? locals : null, table: table || null, chance}),
      });
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      const answer = await response.json();
      return Array.isArray(answer?.missing) ? answer.missing.filter((m: any) => typeof m?.name === 'string'
        && Number.isInteger(m.start) && Number.isInteger(m.end)).map((m: any) => ({
        ...m, close: Array.isArray(m.close) ? m.close : [], candidates: Array.isArray(m.candidates) ? m.candidates : [],
      })) : [];
    } catch {
      // Not reached (or an engine without v0.49): nothing is offered, the field works as before
      return null;
    }
  }
}
