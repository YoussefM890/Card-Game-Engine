import {Component, DestroyRef, ElementRef, NgZone, effect, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {MatIcon} from '@angular/material/icon';
import {FormulaInkDirective} from '../../shared/directives/formula-ink.directive';
import {
  CloseName,
  MissingName,
  MissingNameService,
  NameCandidate,
  ReturnPlace
} from '../../shared/services/missing-name.service';
import {CreatorField, NAME_CREATORS} from '../namespace/classes/name-creators';
import {screenShape} from '../../shared/services/table-panels.service';

/** How the form lies: a popover (desktop), a sheet above the keyboard (phone upright), a side panel (on its side). */
type FormShape = 'popover' | 'sheet' | 'side';

/**
 * v0.49: one at the builder's root. Above a formula field whose text names something the game doesn't have, a
 * strip: `Bonus is not in this game · [Score?] [Create…] [On its page ↗] [Create automatically] ×`; right after a
 * create or a replacement "Made Bonus · Undo"; the small form, drawn from its kind's fields; and the
 * "Back to Rule 2.1" pill after "On its page". The fields feed it (FormulaInkDirective), the builder writes
 * (MissingNameService.host): this only shows and asks.
 */
@Component({
  selector: 'app-missing-name',
  imports: [MatIcon, FormulaInkDirective],
  templateUrl: './missing-name.component.html',
  styleUrl: './missing-name.component.scss',
})
export class MissingNameComponent {
  readonly names = inject(MissingNameService);
  private host: HTMLElement = inject(ElementRef).nativeElement;
  private zone = inject(NgZone);

  /** Where the strip, the "made" line, the form and the pill are (fixed, in CSS pixels). */
  readonly stripAt = signal<{ top: number, left: number, width: number | null } | null>(null);
  readonly formAt = signal<{ top: number | null, left: number | null, bottom: number | null, maxHeight: number | null }>(
    {top: null, left: null, bottom: null, maxHeight: null});
  readonly pillBottom = signal(16);
  readonly shape = signal<FormShape>('popover');
  /** A phone upright: the strip's chips scroll sideways under the name, and say less. */
  readonly upright = signal(false);

  private frame = 0;

  constructor() {
    const destroyRef = inject(DestroyRef);
    // The field can slide (typing, scrolling, the keyboard): what shows follows it every frame, only while it shows
    effect(() => {
      const showing = !!(this.names.strip() || this.names.made() || this.names.form() || this.names.returnTo());
      if (showing && !this.frame) {
        this.zone.runOutsideAngular(() => {
          const step = () => {
            this.place();
            this.frame = requestAnimationFrame(step);
          };
          this.frame = requestAnimationFrame(step);
        });
      } else if (!showing && this.frame) {
        cancelAnimationFrame(this.frame);
        this.frame = 0;
      }
    });
    destroyRef.onDestroy(() => cancelAnimationFrame(this.frame));
    this.names.focusStrip$.pipe(takeUntilDestroyed()).subscribe(() =>
      setTimeout(() => (this.host.querySelector<HTMLButtonElement>('.mn-chips button')
        ?? this.host.querySelector<HTMLButtonElement>('.mn-strip button'))?.focus(), 0));
  }

  // ---- what the strip offers

  creatorOf(kind: string) {
    return NAME_CREATORS[kind];
  }

  /** The candidates that can be made (players and sides never are). */
  makeable(missing: MissingName): NameCandidate[] {
    return missing.candidates.filter(c => NAME_CREATORS[c.kind]?.offers.here).slice(0, 2);
  }

  /** A player's or a side's name: only "Did you mean" and the Players page. */
  isSeat(missing: MissingName): boolean {
    return !this.makeable(missing).length && (missing.writtenAs === 'owner'
      || missing.close.some(c => c.kind === 'player' || c.kind === 'team'));
  }

  createLabel(candidate: NameCandidate, first: boolean): string {
    if (first) return 'Create…';
    const creator = NAME_CREATORS[candidate.kind];
    return `Create ${creator?.label ?? candidate.kind}${candidate.of ? ` of ${candidate.of}` : ''}…`;
  }

  closeLabel(close: CloseName): string {
    return close.of && close.kind === 'column' ? `${close.of}.${close.name}?` : `${close.name}?`;
  }

  replace(close: CloseName) {
    this.names.replace(close);
  }

  create(candidate: NameCandidate) {
    this.names.openForm(candidate);
    setTimeout(() => this.focusForm(), 0);
  }

  auto(candidate: NameCandidate) {
    this.names.createAuto(candidate);
  }

  onItsPage(candidate: NameCandidate | null, kind = 'player') {
    this.names.onItsPage(candidate, kind);
  }

  dismiss() {
    this.names.dismiss();
  }

  undo() {
    const made = this.names.made();
    this.names.made.set(null);
    made?.undo();
  }

  /** Pressing a strip button must not take the caret from the field (it would close the strip). */
  keepCaret(event: MouseEvent) {
    if ((event.target as HTMLElement).closest('button')) event.preventDefault();
  }

  /** Keys inside the strip: Esc hides it (back to the field), the arrows walk its buttons. */
  stripKey(event: KeyboardEvent) {
    if (event.key === 'Escape') {
      event.preventDefault();
      this.dismiss();
      return;
    }
    if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft') return;
    const buttons = Array.from(this.host.querySelectorAll<HTMLButtonElement>('.mn-strip button'));
    const at = buttons.indexOf(document.activeElement as HTMLButtonElement);
    if (at < 0) return;
    event.preventDefault();
    const next = buttons[(at + (event.key === 'ArrowRight' ? 1 : -1) + buttons.length) % buttons.length];
    next?.focus();
  }

  /** The focus left the strip for somewhere that is neither the strip nor its field: the strip goes. */
  stripLeft(event: FocusEvent) {
    const strip = this.names.strip();
    const to = event.relatedTarget as Element | null;
    if (!strip || to === strip.input) return;
    this.names.left(strip.input, to);
  }

  // ---- the form

  fields(): CreatorField[] {
    return this.names.fields();
  }

  value(key: string): any {
    return this.names.form()?.draft?.[key];
  }

  set(key: string, value: any) {
    const form = this.names.form();
    if (!form) return;
    const field = this.fields().find(f => f.key === key);
    // A list's values are text in the page; numbers stay numbers (types, scopes)
    const option = field?.options?.find(o => String(o.value) === String(value));
    form.draft[key] = option ? option.value : value;
    this.names.changed(key);
  }

  /** A Choice variable's choices as people type them: names with commas. */
  choicesText(key: string): string {
    return (this.value(key) ?? []).map((o: any) => o.name).join(', ');
  }

  setChoices(key: string, text: string) {
    const form = this.names.form();
    if (!form) return;
    const before: { id: number, name: string }[] = form.draft[key] ?? [];
    let next = Math.max(0, ...before.map(o => Number(o.id) || 0)) + 1;
    const names = text.split(',').map(n => n.trim()).filter(n => n);
    form.draft[key] = names.map(name => {
      const kept = before.find(o => o.name.trim().toLowerCase() === name.toLowerCase());
      return kept ? {...kept, name} : {id: next++, name};
    });
    this.names.changed(key);
  }

  submit(event?: Event) {
    event?.preventDefault();
    this.names.submitForm();
  }

  cancel() {
    this.names.closeForm();
  }

  formKey(event: KeyboardEvent) {
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      this.cancel();
    }
  }

  /** "More on its page ↗": made from what the form holds, untagged, and shown on its page. */
  morePage() {
    const form = this.names.form();
    if (!form) return;
    this.names.form.set(null);
    this.names.onItsPage({kind: form.creator.kind, of: form.of, words: form.words, sure: false, draft: form.draft}, form.creator.kind);
  }

  private focusForm() {
    // On a phone the keyboard would cover half the page at once: the form waits for a tap
    if (this.shape() !== 'popover') return;
    this.host.querySelector<HTMLInputElement>('.mn-form input')?.focus();
  }

  // ---- the Back pill

  back(place: ReturnPlace) {
    this.names.returnTo.set(null);
    this.names.host?.goBack(place);
  }

  backLabel(place: ReturnPlace): string {
    return `${this.names.host?.pageHasEdits() ? 'Apply and back' : 'Back'} to ${place.words || 'where you were'}`;
  }

  // ---- placing

  /** Puts the strip above its field (below when there is no room), the form where the screen has room for it. */
  private place() {
    const strip = this.names.strip(), made = this.names.made(), form = this.names.form();
    const input = strip?.input ?? (made?.input?.isConnected ? made.input : null) ?? form?.input ?? null;
    const shape: FormShape = (() => {
      const s = screenShape();
      return s === 'upright' ? 'sheet' : s === 'side' ? 'side' : 'popover';
    })();
    const upright = shape === 'sheet';
    if (shape !== this.shape() || upright !== this.upright()) this.zone.run(() => {
      this.shape.set(shape);
      this.upright.set(upright);
    });

    const stripEl = this.host.querySelector<HTMLElement>('.mn-strip');
    let stripBottom: number | null = null;
    if (input && input.isConnected && stripEl) {
      const box = input.getBoundingClientRect();
      const height = stripEl.offsetHeight, width = stripEl.offsetWidth;
      const above = box.top - height - 4;
      const top = Math.round(above >= 4 ? above : box.bottom + 4);
      const left = upright ? 8 : Math.round(Math.max(4, Math.min(box.left, window.innerWidth - width - 4)));
      const now = this.stripAt();
      if (!now || now.top !== top || now.left !== left) this.zone.run(() => this.stripAt.set({top, left, width: upright ? window.innerWidth - 16 : null}));
      stripBottom = top + height;
    }

    if (form) {
      const view = window.visualViewport;
      const viewHeight = view?.height ?? window.innerHeight;
      const viewTop = view?.offsetTop ?? 0;
      let next: { top: number | null, left: number | null, bottom: number | null, maxHeight: number | null };
      if (shape === 'sheet') {
        // Above the keyboard: the part of the window the visual viewport no longer shows
        const keyboard = Math.max(0, window.innerHeight - (viewHeight + viewTop));
        next = {top: null, left: null, bottom: Math.round(keyboard), maxHeight: Math.round(viewHeight * 0.7)};
      } else if (shape === 'side') {
        next = {top: null, left: null, bottom: null, maxHeight: null};
      } else {
        const anchor = form.anchor?.isConnected ? form.anchor.getBoundingClientRect() : null;
        const formEl = this.host.querySelector<HTMLElement>('.mn-form');
        const height = formEl?.offsetHeight ?? 300;
        // Never over the box being typed nor its strip (the strip sits just above the box): under both, or above
        // both, whichever has room; with room on neither side, the larger one, scrolled inside
        const box = input?.isConnected ? input.getBoundingClientRect() : anchor;
        const stripTop = this.stripAt()?.top ?? null;
        const lowest = Math.max(box?.bottom ?? 0, stripBottom ?? 0, anchor?.bottom ?? 0) || 80;
        const highest = Math.min(...[box?.top, stripTop, anchor?.top].filter((v): v is number => v != null), lowest);
        const below = window.innerHeight - 8 - (lowest + 6), over = highest - 6 - 8;
        const fitsBelow = height <= below, fitsOver = height <= over;
        const useBelow = fitsBelow || (!fitsOver && below >= over);
        const room = useBelow ? below : over;
        const top = useBelow ? lowest + 6 : Math.max(8, highest - 6 - Math.min(height, room));
        const left = Math.max(8, Math.min(anchor?.left ?? box?.left ?? 8, window.innerWidth - 328));
        next = {top: Math.round(top), left: Math.round(left), bottom: null, maxHeight: Math.round(Math.max(160, room))};
      }
      const now = this.formAt();
      if (now.top !== next.top || now.left !== next.left || now.bottom !== next.bottom || now.maxHeight !== next.maxHeight)
        this.zone.run(() => this.formAt.set(next));
    }

    if (this.names.returnTo()) {
      // Above the page's Apply bar when it has one
      const bar = document.querySelector<HTMLElement>('.apply-bar');
      const top = bar?.getBoundingClientRect().top;
      const bottom = Math.round(top != null && top < window.innerHeight ? window.innerHeight - top + 10 : 16);
      if (bottom !== this.pillBottom()) this.zone.run(() => this.pillBottom.set(bottom));
    }
  }
}
