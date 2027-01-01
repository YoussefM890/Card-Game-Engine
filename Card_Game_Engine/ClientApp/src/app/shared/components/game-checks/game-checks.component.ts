import {Component, computed, input, output, signal} from '@angular/core';
import {NgTemplateOutlet} from "@angular/common";
import {MatIcon} from "@angular/material/icon";
import {CheckSeverityEnum, GameCheck} from "../../services/game-check.service";

/**
 * A compact list of game-checker findings: errors, warnings, then tips. v0.49, with `actions` (the builder's
 * Checks page): "Go to" on a finding that says where it is, "It's right" on a "made for you" warning and one
 * "Approve all (n)" above them. v0.51, with `grouped`: the findings in foldable groups by place (each rule, each
 * player action, Variables, Board...), groups with errors first; the same message in one group once, with a count.
 * v0.53 (n-mark-warning-safe): a suspicion of the checker (a loop that may not end...) has "Mark as safe": it moves,
 * greyed, into its group's "Marked safe" fold and no longer counts; "Not safe" brings it back.
 */
@Component({
  selector: 'app-game-checks',
  imports: [MatIcon, NgTemplateOutlet],
  template: `
    @if (checks().length === 0) {
      <div class="check ok"><mat-icon>check_circle</mat-icon><span>No problems found.</span></div>
    }
    @if (actions() && approvable() > 1) {
      <div class="approve-all">
        <span>{{ approvable() }} things were made for you where their names were typed.</span>
        <button (click)="approveAll.emit()" class="check-btn strong" type="button">Approve all ({{ approvable() }})</button>
      </div>
    }
    @if (grouped()) {
      @for (group of groups(); track group.key) {
        <section class="group" [class.open]="isOpen(group)">
          <button (click)="toggle(group)" [attr.aria-expanded]="isOpen(group)" class="group-head" type="button">
            <mat-icon class="chevron">{{ isOpen(group) ? 'expand_more' : 'chevron_right' }}</mat-icon>
            <span class="group-title">{{ group.title }}</span>
            <span class="counts">
              @if (group.errors) { <span class="count error"><mat-icon>error</mat-icon>{{ group.errors }}</span> }
              @if (group.warnings) { <span class="count warning"><mat-icon>warning</mat-icon>{{ group.warnings }}</span> }
              @if (group.tips) { <span class="count tip" data-place="checks.tips"><mat-icon>lightbulb</mat-icon>{{ group.tips }}</span> }
              @if (group.safe.length) { <span class="count safe" title="Marked safe"><mat-icon>verified_user</mat-icon>{{ group.safe.length }}</span> }
            </span>
          </button>
          @if (isOpen(group)) {
            <div class="group-body">
              @for (item of group.items; track $index) {
                <ng-container *ngTemplateOutlet="one; context: {$implicit: item.check, places: item.places, count: item.count}" />
              }
              @if (group.safe.length) {
                <button (click)="toggle(group, 'safe')" [attr.aria-expanded]="isOpen(group, 'safe')" class="safe-head" type="button">
                  <mat-icon>{{ isOpen(group, 'safe') ? 'expand_more' : 'chevron_right' }}</mat-icon>Marked safe ({{ group.safe.length }})
                </button>
                @if (isOpen(group, 'safe')) {
                  @for (item of group.safe; track $index) {
                    <ng-container *ngTemplateOutlet="one; context: {$implicit: item.check, places: item.places, count: item.count}" />
                  }
                }
              }
            </div>
          }
        </section>
      }
    } @else {
      @for (check of shownChecks(); track $index) {
        <ng-container *ngTemplateOutlet="one; context: {$implicit: check, places: check.at ? [check.at] : [], count: 1}" />
      }
    }

    <ng-template #one let-check let-places="places" let-count="count">
      <div class="check" data-place="checks.finding" [class.safe]="check.safe" [class.error]="check.severity === severities.Error"
           [class.warning]="check.severity === severities.Warning" [class.tip]="check.severity === severities.Tip">
        <mat-icon>{{ icon(check) }}</mat-icon>
        <span class="message">{{ check.message }}@if (count > 1) {<span class="times" title="Said {{ count }} times"> ×{{ count }}</span>}</span>
        @if (actions() && (places.length || check.markable)) {
          <span class="check-actions">
            @if (check.markable) {
              <button (click)="markSafe.emit({message: check.message, safe: !check.safe})" class="check-btn" data-place="checks.safe" type="button"
                      [title]="check.safe ? 'Count it again' : 'It is what I meant: show it apart and stop counting it'">
                {{ check.safe ? 'Not safe' : 'Mark as safe' }}</button>
            }
            @if (check.fix === 'approve') {
              <button (click)="approve.emit(check.at)" class="check-btn" data-place="checks.approve" type="button"
                      title="It is what I meant: no longer marked made for you">It's right</button>
            }
            @for (place of places.slice(0, 5); track place; let i = $index) {
              <button (click)="goTo.emit(place)" class="check-btn" data-place="checks.go" type="button" title="Show it (Back comes here)">
                {{ i === 0 ? 'Go to' : i + 1 }}</button>
            }
          </span>
        }
      </div>
    </ng-template>
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 4px; }
    .check { display: flex; align-items: flex-start; gap: 6px; font-size: 13px; line-height: 1.35; }
    .check mat-icon { font-size: 17px; width: 17px; height: 17px; flex-shrink: 0; margin-top: 1px; }
    .message { flex: 1; min-width: 0; }
    .error mat-icon { color: #e53935; }
    .warning mat-icon { color: #fb8c00; }
    .tip mat-icon, .ok mat-icon { color: #43a047; }
    .tip { opacity: 0.8; }
    .check-actions { display: inline-flex; flex-wrap: wrap; justify-content: flex-end; gap: 4px; flex: none; }
    .check-btn {
      min-height: 26px; padding: 2px 10px; border: 1px solid var(--border, #555); border-radius: 999px;
      background: transparent; color: var(--accent, inherit); font: inherit; font-size: 12px; cursor: pointer; white-space: nowrap;
    }
    .check-btn.strong { border-color: var(--accent, #f0c96a); }
    .approve-all {
      display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 6px 12px;
      margin-bottom: 6px; padding: 6px 10px; border: 1px dashed var(--accent, #f0c96a); border-radius: 10px; font-size: 13px;
    }
    .group { border: 1px solid var(--border, #444); border-radius: 10px; }
    .group-head {
      width: 100%; display: flex; align-items: center; gap: 6px; min-height: 36px; padding: 4px 10px 4px 6px;
      border: 0; background: transparent; color: inherit; font: inherit; font-size: 13px; font-weight: 600; text-align: left; cursor: pointer;
    }
    .group-head mat-icon { font-size: 18px; width: 18px; height: 18px; }
    .group-title { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .counts { display: inline-flex; gap: 8px; flex: none; font-weight: 500; }
    .count { display: inline-flex; align-items: center; gap: 2px; }
    .count mat-icon { font-size: 15px; width: 15px; height: 15px; }
    .count.error mat-icon { color: #e53935; }
    .count.warning mat-icon { color: #fb8c00; }
    .count.tip mat-icon { color: #43a047; }
    .group-body { display: flex; flex-direction: column; gap: 6px; padding: 2px 10px 10px 30px; }
    .times { font-weight: 600; opacity: .8; }
    .check.safe { opacity: .55; }
    .check.safe mat-icon, .count.safe mat-icon { color: var(--text-muted, #9e9e9e); }
    .safe-head {
      align-self: flex-start; display: inline-flex; align-items: center; gap: 2px; min-height: 30px; padding: 0 6px 0 0;
      border: 0; background: transparent; color: var(--text-muted, inherit); font: inherit; font-size: 12px; cursor: pointer;
    }
    .safe-head mat-icon { font-size: 17px; width: 17px; height: 17px; }
    @media (pointer: coarse) {
      .group-head { min-height: 44px; }
      .safe-head { min-height: 44px; }
      .check-btn { min-height: 40px; padding: 4px 14px; }
    }
    /* A phone upright: the buttons go under the words */
    @media (max-width: 520px) {
      .check { flex-wrap: wrap; }
      .check-actions { width: 100%; padding-left: 23px; justify-content: flex-start; }
      .group-body { padding-left: 10px; }
    }
  `],
})
export class GameChecksComponent {
  readonly checks = input<GameCheck[]>([]);
  /** v0.49: show Go to, It's right and Approve all (the builder's Checks page). */
  readonly actions = input(false);
  readonly goTo = output<string>();
  readonly approve = output<string>();
  readonly approveAll = output<void>();
  /** v0.53: "Mark as safe" (safe: true) or "Not safe" on a suspicion, by its words. */
  readonly markSafe = output<{ message: string, safe: boolean }>();
  readonly severities = CheckSeverityEnum;

  /** v0.51: show the findings in groups by place (the builder's Checks page). */
  readonly grouped = input(false);
  /** The game the findings are about: names the groups ("Rule 3 · Deal", "Player action · Pass"). */
  readonly game = input<any>(null);

  /** The groups the person folded or unfolded (a group of tips only starts folded). */
  private readonly toggled = signal(new Set<string>());

  readonly groups = computed<CheckGroup[]>(() => groupChecks(this.checks(), this.game()));

  /** v0.53: the list without groups leaves out what was marked safe. */
  readonly shownChecks = computed(() => this.checks().filter(c => !c.safe));

  /** A group, or (part 'safe') its "Marked safe" fold, which starts folded. */
  isOpen(group: CheckGroup, part?: 'safe'): boolean {
    const starts = part ? false : group.startsOpen;
    return this.toggled().has(group.key + (part ? ':' + part : '')) ? !starts : starts;
  }

  toggle(group: CheckGroup, part?: 'safe') {
    const key = group.key + (part ? ':' + part : '');
    const next = new Set(this.toggled());
    next.has(key) ? next.delete(key) : next.add(key);
    this.toggled.set(next);
  }

  /** The "made for you" warnings. */
  readonly approvable = computed(() => this.checks().filter(c => c.fix === 'approve').length);

  icon(check: GameCheck): string {
    if (check.safe) return 'verified_user';
    return check.severity === CheckSeverityEnum.Error ? 'error'
      : check.severity === CheckSeverityEnum.Warning ? 'warning' : 'lightbulb';
  }
}

export interface CheckGroup {
  key: string;
  title: string;
  items: { check: GameCheck, count: number, places: string[] }[];
  /** v0.53: what was marked safe, shown last in its own fold and not counted. */
  safe: { check: GameCheck, count: number, places: string[] }[];
  errors: number;
  warnings: number;
  tips: number;
  startsOpen: boolean;
  order: number;
}

/** The builder's pages in their menu order: groups of one page follow it (rules by their number). */
const PAGE_ORDER = ['grid', 'startingPosition', 'startingDeck', 'cardColumns', 'cardShows', 'players', 'teams', 'variables', 'tables',
  'functions', 'permissions', 'rules', 'manualTriggers', 'timers', 'effects', 'files', 'botGoal', 'tests'];

/** v0.51: findings in groups by place, groups with errors first, then in the menu's order; a group's errors first. */
export function groupChecks(checks: GameCheck[], game: any): CheckGroup[] {
  const groups = new Map<string, CheckGroup>();
  for (const check of checks) {
    const [page, index] = (check.at ?? '').split('/').slice(1);
    const own = ['rules', 'manualTriggers', 'tables'].includes(page) && index != null && /^\d+$/.test(index);
    const key = !page ? 'game' : own ? `${page}/${index}` : page === 'startingPosition' ? 'grid'
      : page === 'teams' ? 'players' : page === 'cardColumns' || page === 'cardShows' ? 'startingDeck' : page;
    let group = groups.get(key);
    if (!group) {
      const order = page ? (PAGE_ORDER.indexOf(page) + 1) * 1000 + (own ? Number(index) : 0) : 99999;
      group = {key, title: groupTitle(page, own ? Number(index) : null, game), items: [], safe: [], errors: 0, warnings: 0, tips: 0, startsOpen: true, order};
      groups.set(key, group);
    }
    if (check.safe) {} // v0.53: not counted
    else if (check.severity === CheckSeverityEnum.Error) group.errors++;
    else if (check.severity === CheckSeverityEnum.Warning) group.warnings++;
    else group.tips++;
    const list = check.safe ? group.safe : group.items;
    const same = list.find(i => i.check.message === check.message && i.check.severity === check.severity && i.check.fix === check.fix);
    if (same) {
      same.count++;
      if (check.at && !same.places.includes(check.at)) same.places.push(check.at);
    } else list.push({check, count: 1, places: check.at ? [check.at] : []});
  }
  const all = [...groups.values()];
  for (const group of all) {
    group.items.sort((a, b) => a.check.severity - b.check.severity);
    group.startsOpen = group.errors + group.warnings > 0 || all.length === 1;
  }
  const rank = (g: CheckGroup) => g.errors ? 0 : g.warnings ? 1 : 2;
  return all.sort((a, b) => rank(a) - rank(b) || a.order - b.order);
}

function groupTitle(page: string | undefined, index: number | null, game: any): string {
  const named = (word: string, name?: string) => name?.trim() ? `${word} · ${name.trim()}` : word;
  switch (page) {
    case undefined: case '': return 'The whole game';
    case 'rules': return index == null ? 'Rules' : named(`Rule ${index + 1}`, game?.rules?.[index]?.description);
    case 'manualTriggers': return index == null ? 'Player actions' : named('Player action', game?.manualTriggers?.[index]?.name);
    case 'tables': return index == null ? 'Tables' : named('Table', game?.tables?.[index]?.name);
    case 'variables': return 'Variables';
    case 'functions': return 'Functions';
    case 'timers': return 'Timers';
    case 'effects': return 'Effects';
    case 'files': return 'Files';
    case 'botGoal': return 'Bots';
    case 'permissions': return 'Move permissions';
    case 'grid': case 'startingPosition': return 'Board';
    case 'players': case 'teams': return 'Players & teams';
    case 'startingDeck': case 'cardColumns': case 'cardShows': return 'Deck';
    case 'tests': return 'Tests';
    default: return page;
  }
}
