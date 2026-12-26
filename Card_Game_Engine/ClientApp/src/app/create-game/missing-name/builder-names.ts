import {FormBuilder, FormGroup} from '@angular/forms';
import {recreateFormArray} from '../../shared/functions/global';
import {setFunctions, setTables, setTimers} from '../import-rules/game-json';
import {GameVariantsService} from '../../shared/services/game-variants.service';
import {Created, MissingNameService, NameCreatorHost, ReturnPlace} from '../../shared/services/missing-name.service';
import {CreatorContext, IdSource, NAME_CREATORS, taggedThings, withoutTag} from '../namespace/classes/name-creators';
import {isDraftPage} from '../namespace/classes/draft-page';
import {VariableScopeEnum} from '../namespace/classes/variable';
import {ruleNumberAt} from '../../_reusable-components/rule/namespace/rule-items';

/** What the builder lends the missing-name offers (create-game keeps the pages, the address and the checks). */
export interface BuilderAccess {
  form(): FormGroup;
  fb: FormBuilder;
  variants: GameVariantsService;
  names: MissingNameService;
  /** The page open now, and the pages with an Apply bar. */
  section(): string;
  applyPages(): string[];
  /** The page shown (its component), for its draft. */
  page(): unknown;
  /** The page has edits that are not applied. */
  dirty(): boolean;
  /** Presses the page's Apply: true once applied, false when the page has a mistake (it stays and shows it). */
  applyPage(): Promise<boolean>;
  /** The v0.48 jump: a step in the browser's history, Back comes to `from`. */
  goToPlace(pointer: string, from?: string): void;
  /** Opens a page as a step in the history (no place on it). */
  showPage(section: string): void;
  /** Scrolls to what the page marks with this key and lights it up (no jump). */
  flash(key: string): void;
  /** The game changed: the checks, the uses and a Checks or Deck page shown follow. */
  changed(): void;
  /** A page's title ("Player actions"). */
  title(section: string): string;
}

/** Which list of the game file a kind's things are kept in (choices and columns inside variables and tables). */
const LIST_OF: Record<string, string> = {
  variable: 'variables', choice: 'variables', column: 'tables', table: 'tables', function: 'functions',
  button: 'manualTriggers', player: 'players', team: 'teams', timer: 'timers',
};

/**
 * v0.49: the builder's side of "create a missing name where it is typed": every write of the strip, the small
 * form and "On its page" (MissingNameService asks, this does). A thing of the open Apply page's own list goes into
 * that page's draft (an applied write would be overwritten at Apply, and the page is not rebuilt for it); any
 * other into the game, and into the game itself too while a way to play is open.
 */
export class BuilderNames implements NameCreatorHost {
  constructor(private builder: BuilderAccess) {
  }

  /** The game as applied, as one game (no ways to play), copied. */
  private appliedCopy(): any {
    return JSON.parse(JSON.stringify(this.builder.variants.shown(this.builder.form())));
  }

  /** The open page, when it keeps a draft. */
  private draftPage() {
    const page = this.builder.page();
    return this.builder.applyPages().includes(this.builder.section()) && isDraftPage(page) ? page : null;
  }

  game(): any {
    const game = this.appliedCopy();
    this.draftPage()?.draftGame(game);
    return game;
  }

  applied(): any {
    return this.builder.form().value;
  }

  namesGame(): any {
    const game = {...this.builder.variants.shown(this.builder.form())};
    this.draftPage()?.draftGame(game);
    return game;
  }

  context(): CreatorContext {
    const players = (this.builder.form().get('players')?.value ?? []) as { id: number, role: string }[];
    return {players: players.map(p => ({id: p.id, role: p.role}))};
  }

  section(): string {
    return this.builder.section();
  }

  pageHasEdits(): boolean {
    return this.builder.dirty();
  }

  /** The next free id of a list: past every id in the game, the open page's draft, the game itself and its ways. */
  private ids(game: any): IdSource {
    return (list, inside) => {
      if (inside) return Math.max(0, ...inside.map(x => Math.abs(Number(x?.id)) || 0)) + 1;
      const here = (game?.[list] ?? []).map((x: any) => Number(x?.id));
      const all = [...here, ...this.builder.variants.idsElsewhere(this.builder.form(), list)].filter(id => Number.isFinite(id));
      return Math.max(0, ...all.map(Math.abs)) + 1;
    };
  }

  async create(kind: string, draft: any, of: string | null, tag: boolean): Promise<Created | { problem: string }> {
    const creator = NAME_CREATORS[kind];
    if (!creator?.add) return {problem: `A ${creator?.label ?? kind} is made on its page.`};
    const item = JSON.parse(JSON.stringify(draft));
    if (tag) item.madeForYou = true; else delete item.madeForYou;
    const whole = this.game();
    const problem = creator.problem?.(item, whole, of) ?? null;
    if (problem) return {problem};
    const ids = this.ids(whole);

    // Of the open page's own list: into its draft (shown and lit there, no jump)
    const page = this.draftPage();
    if (page?.addDraft && NAME_CREATORS[kind].page === this.builder.section()) {
      const added = creator.add(whole, item, of, ids);
      if ('problem' in added) return added;
      const key = page.addDraft(kind, added.item, of);
      if (key !== null) {
        this.alsoInGame(kind, added.item, of);
        setTimeout(() => this.builder.flash(key), 0);
        return {kind, of, item: added.item, pointer: added.pointer, into: 'draft'};
      }
    }

    // Anything else: into the game as applied
    const game = this.appliedCopy();
    const added = creator.add(game, item, of, ids);
    if ('problem' in added) return added;
    this.write(game, [LIST_OF[kind]]);
    this.alsoInGame(kind, added.item, of);
    this.builder.changed();
    return {kind, of, item: added.item, pointer: added.pointer, into: 'game'};
  }

  /** While a way to play is open, the game itself gets the thing too (with the same id). */
  private alsoInGame(kind: string, item: any, of: string | null) {
    const creator = NAME_CREATORS[kind];
    this.builder.variants.alsoInGame(base => {
      if (creator.find?.(base, item, of)) return;
      creator.add?.(base, JSON.parse(JSON.stringify(item)), of, () => 0);
    });
  }

  undo(created: Created): boolean {
    const creator = NAME_CREATORS[created.kind];
    if (created.into === 'draft') {
      const page = this.draftPage();
      if (!page?.removeDraft?.(created.kind, created.item, created.of)) return false;
      this.dropFromGameItself(created);
      return true;
    }
    const game = this.appliedCopy();
    const found = creator.find?.(game, created.item, created.of);
    if (!found || !creator.essence) return false;
    const now = found.list[found.index];
    if (JSON.stringify(creator.essence(now)) !== JSON.stringify(creator.essence(created.item))) return false;
    found.list.splice(found.index, 1);
    this.write(game, [LIST_OF[created.kind]]);
    this.dropFromGameItself(created);
    this.builder.changed();
    return true;
  }

  private dropFromGameItself(created: Created) {
    const creator = NAME_CREATORS[created.kind];
    this.builder.variants.alsoInGame(base => {
      const found = creator.find?.(base, created.item, created.of);
      if (found) found.list.splice(found.index, 1);
    });
  }

  async openPage(kind: string, draft: any | null, of: string | null, from: ReturnPlace | null): Promise<string | null> {
    const creator = NAME_CREATORS[kind];
    if (!creator) return null;
    // A value each card has lives on the Deck page
    const cards = kind === 'variable' && Number(draft?.scope) === VariableScopeEnum.Card;
    const page = cards ? 'deck' : creator.page;
    // The page the name was typed on has edits (the formula is one of them): applied first, without asking
    if (this.builder.dirty() && page !== this.builder.section()) {
      if (!await this.builder.applyPage()) return 'Finish this page first, or use Create…';
    }
    if (!draft) {
      if (from) this.builder.names.returnTo.set(from);
      this.builder.showPage(page);
      return null;
    }
    const created = await this.create(kind, draft, of, false);
    if ('problem' in created) return created.problem;
    // Made on the page that is open: added to its draft, shown and lit, no jump
    if (created.into === 'draft') return null;
    if (from) this.builder.names.returnTo.set(from);
    if (cards) this.builder.showPage('deck');
    else this.builder.goToPlace(created.pointer, from?.pointer ?? this.pointerOfKey(from?.key ?? null) ?? undefined);
    return null;
  }

  async goBack(place: ReturnPlace): Promise<void> {
    // "Apply and back": a page with a mistake stays and shows it, the pill too
    if (this.builder.dirty() && !await this.builder.applyPage()) {
      this.builder.names.returnTo.set(place);
      return;
    }
    const pointer = place.pointer ?? this.pointerOfKey(place.key);
    if (pointer) this.builder.goToPlace(pointer);
    else this.builder.showPage(place.section);
    this.findField(place);
  }

  /** The place in the game file a page's mark stands for ("function:2" is /functions/2), for the v0.48 jump. */
  private pointerOfKey(key: string | null): string | null {
    const [what, index] = (key ?? '').split(':');
    if (index === undefined) return null;
    switch (what) {
      case 'variable': {
        const at = (this.builder.form().value.variables ?? []).findIndex((v: any) => String(v?.id) === index);
        return at < 0 ? '/variables' : `/variables/${at}`;
      }
      case 'function':
        return `/functions/${index}`;
      case 'table':
        return `/tables/${index}`;
      case 'button':
        return `/manualTriggers/${index}`;
      case 'timer':
        return `/timers/${index}`;
      case 'permission':
        return `/permissions/entries/${index}`;
      case 'test':
        return `/tests/${index}`;
      case 'player':
        return `/players/${index}`;
      case 'team':
        return `/teams/${index}`;
      case 'cell':
        return `/grid/${index}`;
      default:
        return null;
    }
  }

  /** The field the name was typed in, once its page shows it again: the caret goes after the name. */
  private findField(place: ReturnPlace, tries = 0) {
    const holders = Array.from(document.querySelectorAll<HTMLElement>('[data-focus]'))
      .filter(e => e.dataset['focus'] === (place.pointer ?? place.key));
    const fields = (holders.length ? holders : [document.body])
      .flatMap(h => Array.from(h.querySelectorAll<HTMLInputElement>('input[appformulaink]')));
    const field = fields.find(f => f.value === place.text);
    if (!field) {
      if (tries < 30) setTimeout(() => this.findField(place, tries + 1), 100);
      return;
    }
    field.focus();
    const caret = Math.min(place.caret, field.value.length);
    field.setSelectionRange(caret, caret);
  }

  approveAt(pointer?: string) {
    const game = this.appliedCopy();
    const things = taggedThings(game).filter(t => !pointer || t.pointer === pointer);
    if (!things.length) return;
    for (const thing of things) {
      delete thing.item.madeForYou;
      this.builder.variants.alsoInGame(base => {
        const found = NAME_CREATORS[thing.kind]?.find?.(base, thing.item, thing.of);
        if (found) delete found.list[found.index].madeForYou;
      });
    }
    this.write(game, [...new Set(things.map(t => LIST_OF[t.kind]))]);
    this.builder.changed();
  }

  markSafe(message: string, safe: boolean) {
    const form = this.builder.form();
    const marked = ((form.get('safeChecks')?.value ?? []) as string[]).filter(m => m !== message);
    form.get('safeChecks')?.setValue(safe ? [...marked, message] : marked);
    form.markAsDirty();
    this.builder.changed();
  }

  approveThing(kind: string, item: any, of: string | null) {
    const game = this.appliedCopy();
    const found = NAME_CREATORS[kind]?.find?.(game, item, of);
    if (!found) return;
    const at = taggedThings(game).find(t => t.item === found.list[found.index]);
    if (at) this.approveAt(at.pointer);
  }

  placeWords(section: string, mark: string | null): string {
    const game = this.game();
    if (mark?.startsWith('/rules/')) return `Rule ${ruleNumberAt(game, mark)}`; // v0.52: inner rules in the list
    const [what, index] = (mark ?? '').split(':');
    const at = (list: string) => game?.[list]?.[Number(index)];
    switch (what) {
      case 'function':
        return at('functions')?.name ? `the function ${at('functions').name}` : 'the function';
      case 'table':
        return at('tables')?.name ? `the table ${at('tables').name}` : 'the table';
      case 'button':
        return at('manualTriggers')?.name ? `"${at('manualTriggers').name}"` : 'the player action';
      case 'timer':
        return at('timers')?.name ? `the timer ${at('timers').name}` : 'the timer';
      case 'variable': {
        const variable = (game?.variables ?? []).find((v: any) => String(v?.id) === index);
        return variable?.name ? `the variable ${variable.name}` : 'the variable';
      }
      case 'permission':
        return `permission line ${Number(index) + 1}`;
      case 'test':
        return `test ${Number(index) + 1}`;
    }
    if (mark?.startsWith('/manualTriggers/')) {
      const button = game?.manualTriggers?.[Number(mark.split('/')[2])];
      return button?.name ? `"${button.name}"` : 'the player action';
    }
    return `the ${this.builder.title(section)} page`;
  }

  /** Puts lists of a changed game file back into the builder's form (no copy of the whole game is loaded). */
  private write(game: any, lists: string[]) {
    const form = this.builder.form();
    for (const list of new Set(lists)) {
      switch (list) {
        case 'variables':
          form.get('variables')!.setValue(game.variables ?? []);
          break;
        case 'tables':
          setTables(form, this.builder.fb, game.tables);
          break;
        case 'functions':
          setFunctions(form, this.builder.fb, game.functions);
          break;
        case 'timers':
          setTimers(form, this.builder.fb, game.timers);
          break;
        case 'manualTriggers':
          recreateFormArray(form.get('manualTriggers') as any, (game.manualTriggers ?? []).map((b: any) => withoutUndefined(b)));
          break;
        case 'players':
          recreateFormArray(form.get('players') as any, (game.players ?? []).map((p: any) => withoutUndefined(p)));
          break;
        case 'teams':
          form.get('teams')!.setValue(game.teams ?? []);
          break;
      }
    }
  }
}

/** A button or a seat as a form group holds it: every field it has (the tag only while it is set). */
function withoutUndefined(button: any): any {
  const copy = button?.madeForYou ? {...button} : withoutTag(button);
  return Object.fromEntries(Object.entries(copy).filter(([, value]) => value !== undefined));
}
