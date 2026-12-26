import {Injectable, NgZone, inject, signal} from '@angular/core';
import {ConfigService} from './config.service';
import {MissingNameService} from './missing-name.service';
import {withoutPictures} from '../../create-game/namespace/classes/card-pictures';
import {FormulaPart, FormulaPartKind} from '../functions/formula-parts';

/** One name of a formula as the engine reads it where it is written (POST api/names/read, v0.50). */
export interface ReadPart {
  start: number;
  /** One past its last letter. */
  end: number;
  /** game, player, card, column (whose it is), function, value. */
  kind: FormulaPartKind;
  /** What it is in words (the hover note, the Go to pill). */
  hint: string;
  /** What Go to opens: variable, column, table, function, choice, player, team; none: nothing of the game's. */
  thing?: string | null;
  /** A column's table, a choice's variable. */
  of?: string | null;
}

/**
 * v0.50 (PO finding 20, "one reading of a formula for every place that shows it"): a formula field's colours,
 * hover notes and Go to come from the engine's reading of it (NameCompletion.Read), made with the same member lists
 * the list as you type offers and the types the checker uses; the builder doesn't read formulas on its own. Linked
 * places: Engine/Names/NameCompletion.cs (Read, Members), formula-ink.directive.ts (partsOf, followable).
 * Readings are kept per game state; texts asked together go in one request.
 */
@Injectable({providedIn: 'root'})
export class FormulaReadService {
  private config = inject(ConfigService);
  private missingNames = inject(MissingNameService);
  private zone = inject(NgZone);
  private kept = new Map<string, ReadPart[]>();
  private keptFor = '';
  private queued = new Map<string, { text: string, table: string | null, locals: string[] | null, words: string[] | null }>();
  private timer = 0;
  /** Goes up each time readings arrive (a field draws again). */
  readonly version = signal(0);

  private key(text: string, table: string | null, locals: string[] | null, words: string[] | null) {
    return `${table ?? ''}\u0001${(locals ?? []).join(',')}\u0001${(words ?? []).join(',')}\u0001${text}`;
  }

  /** The reading of a text if it is known; else asks for it (soon, with others) and gives undefined. */
  /** `words` (v0.51): what the field's rule gives (moved, changed:player), so changed.Score is read as a player's. */
  known(text: string, table: string | null, locals: string[] | null, words: string[] | null = null): ReadPart[] | undefined {
    const host = this.missingNames.host;
    if (!host) return undefined;
    const stamp = this.missingNames.stampOf(host.namesGame());
    if (stamp !== this.keptFor) {
      this.kept.clear();
      this.keptFor = stamp;
    }
    const key = this.key(text, table, locals, words);
    const kept = this.kept.get(key);
    if (kept) return kept;
    if (!this.queued.has(key)) {
      this.queued.set(key, {text, table, locals, words});
      clearTimeout(this.timer);
      this.timer = window.setTimeout(() => this.send(), 15);
    }
    return undefined;
  }

  /**
   * v0.50 (PO finding 21): the texts with each name written as the game writes it (cost is Cost); the same texts
   * when the engine can't be reached.
   */
  async spell(texts: string[], table: string | null, locals: string[] | null, takes: string | null = null): Promise<string[]> {
    const host = this.missingNames.host;
    if (!host || !texts.length) return texts;
    try {
      const response = await fetch(`${this.config.baseUrl}/api/names/spell`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({
          game: withoutPictures(host.game()),
          texts: texts.map(text => ({text, table: table || null, locals: locals?.length ? locals : null, takes})),
        }),
      });
      const answers = response.ok ? await response.json() : null;
      return texts.map((t, i) => typeof answers?.[i] === 'string' ? answers[i] : t);
    } catch {
      return texts;
    }
  }

  private async send() {
    const host = this.missingNames.host;
    const asked = [...this.queued.entries()];
    this.queued.clear();
    if (!host || !asked.length) return;
    const stamp = this.keptFor;
    try {
      const response = await fetch(`${this.config.baseUrl}/api/names/read`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({
          game: withoutPictures(host.game()),
          texts: asked.map(([, t]) => ({text: t.text, table: t.table || null, locals: t.locals?.length ? t.locals : null,
            words: t.words?.length ? t.words : null})),
        }),
      });
      if (!response.ok || stamp !== this.keptFor) return;
      const answers = await response.json();
      if (this.kept.size > 2000) this.kept.clear();
      asked.forEach(([key], i) => this.kept.set(key, Array.isArray(answers?.[i]) ? answers[i] : []));
      this.zone.run(() => this.version.update(v => v + 1));
    } catch {
      // Unreached engine: the fields stay plain
    }
  }
}

/**
 * The parts to draw for a text from its reading: the names it gives, plain text between. The letters keep their
 * places (the coloured copy covers the field letter for letter).
 */
export function partsOfReading(text: string, reading: ReadPart[]): FormulaPart[] {
  const parts: FormulaPart[] = [];
  let at = 0;
  for (const part of [...reading].sort((a, b) => a.start - b.start)) {
    if (part.start < at || part.end > text.length || part.end <= part.start) continue;
    if (part.start > at) parts.push({text: text.slice(at, part.start), kind: 'plain'});
    parts.push({text: text.slice(part.start, part.end), kind: part.kind, hint: part.hint});
    at = part.end;
  }
  if (at < text.length) parts.push({text: text.slice(at), kind: 'plain'});
  return parts;
}
