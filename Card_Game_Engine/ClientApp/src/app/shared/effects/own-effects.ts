import {fileId} from '../files/file-rules';
import {namesPicked} from '../functions/picked-value';
import {EFFECTS, EffectKind, effectKind} from './library';

/**
 * v0.59: an effect the maker made and gave a name ("effects" in the game JSON, by id): one of the library with their own
 * color, words, sound and speed. Every step that names it changes with it. The engine reads it the same way
 * (Engine/Effects/EffectCatalog.cs, GameEffects).
 */
export interface GameEffect {
  name?: string | null;
  looks: string;
  color?: string | null;
  sound?: string | null;
  text?: string | null;
  speed?: string | null;
}

export type GameEffects = Record<string, GameEffect>;

export const MAX_EFFECTS = 60;
const TEXTS = ['color', 'sound', 'text', 'speed'] as const;

/** Only what CGE knows of an imported "effects" block; null when none is left. */
export function normalizeEffects(value: any): GameEffects | null {
  if (!value || typeof value !== 'object' || Array.isArray(value)) return null;
  const out: GameEffects = {};
  for (const [id, effect] of Object.entries<any>(value)) {
    if (fileId(id) !== id && !/^[a-z0-9][a-z0-9_\-]{0,47}$/.test(id) || !effect || typeof effect !== 'object' || Object.keys(out).length >= MAX_EFFECTS) continue;
    const kept: GameEffect = {name: typeof effect.name === 'string' && effect.name.trim() ? effect.name.trim().slice(0, 60) : id, looks: String(effect.looks ?? '')};
    for (const key of TEXTS) if (typeof effect[key] === 'string' && effect[key].trim()) kept[key] = effect[key].trim();
    out[id] = kept;
  }
  return Object.keys(out).length ? out : null;
}

/** The game's own effect a name means, by its id or by its name; the library's own words always mean the library. */
export function findEffect(effects: GameEffects | null | undefined, name: string | null | undefined): { id: string, effect: GameEffect } | null {
  const wanted = (name ?? '').trim();
  if (!effects || !wanted || wanted === 'none' || effectKind(wanted)) return null;
  if (effects[wanted]) return {id: wanted, effect: effects[wanted]};
  const id = fileId(wanted), found = id ? Object.entries(effects).find(([key, effect]) => fileId(key) === id || fileId(effect.name ?? '') === id) : undefined;
  return found ? {id: found[0], effect: found[1]} : null;
}

/** An id for a new one: its name in small letters, with a number where that is taken. */
export function freeEffectId(effects: GameEffects | null | undefined, name: string): string {
  const id = fileId(name) || 'effect', taken = (one: string) => !!effects?.[one] || one === 'none' || !!effectKind(one);
  let free = id;
  for (let n = 2; taken(free); n++) free = `${id}_${n}`;
  return free;
}

/** The effect of the library one is made of. */
export const kindOf = (effects: GameEffects | null | undefined, name: string): EffectKind | undefined =>
  effectKind(findEffect(effects, name)?.effect.looks ?? name);

/** What a step's effect may be, as far as it is written there; null: a formula nobody can tell from here. */
export function kindsOf(effects: GameEffects | null | undefined, value: unknown): EffectKind[] | null {
  const names = namesPicked(value).filter(name => name !== 'none');
  if (!names.length) return String(value ?? '').trim() && String(value).trim() !== 'none' ? null : [];
  return [...new Set(names.map(name => kindOf(effects, name)).filter(kind => !!kind))] as EffectKind[];
}

/** What people read for it: "Attack", "Fireball". */
export const nameOfEffect = (effects: GameEffects | null | undefined, name: string): string =>
  findEffect(effects, name)?.effect.name || EFFECTS.find(kind => kind.id === name)?.name || name;
