import {NameChange} from '../../../shared/services/game-variants.service';

/** A copy's name (v0.48): "Bid" gives "Bid 2", "Bid 2" gives "Bid 3", never one that is taken. */
export function copyName(name: string, taken: string[], joiner = '_'): string {
  // v0.49: compared as the name rule compares (case and spaces aside)
  const used = new Set(taken.map(t => (t ?? '').replace(/[\s_]+/g, '').toLowerCase()));
  const base = (name ?? '').trim().replace(new RegExp(`${joiner === '_' ? '_' : ' '}\\d+$`), '') || 'Copy';
  for (let n = 2; ; n++) {
    const candidate = `${base}${joiner}${n}`;
    if (!used.has(candidate.replace(/[\s_]+/g, '').toLowerCase())) return candidate;
  }
}

const trimmed = (text: unknown) => String(text ?? '').trim();
const differs = (a: unknown, b: unknown) => trimmed(a) !== '' && trimmed(b) !== '' && trimmed(a) !== trimmed(b);

/**
 * The things a page gave new names (v0.48), found by their ids, so every formula that names them follows when the
 * page is applied. Choices and columns come first: they are found under the name of their variable or table as
 * it was, which may change after them.
 */
export function renamesBetween(before: {
  variables?: { id: number, name: string, options?: { id: number, name: string }[] }[],
  players?: { id: number, role: string }[],
  teams?: { id: number, name: string }[],
  timers?: { id: number, name: string }[],
}, after: typeof before): NameChange[] {
  const first: NameChange[] = [];
  const then: NameChange[] = [];
  for (const old of before.variables ?? []) {
    const now = (after.variables ?? []).find(v => v.id === old.id);
    if (!now) continue;
    for (const option of old.options ?? []) {
      const renamed = (now.options ?? []).find(o => o.id === option.id);
      if (renamed && differs(option.name, renamed.name))
        first.push({kind: 'choice', from: trimmed(option.name), to: trimmed(renamed.name), of: trimmed(old.name)});
    }
    if (differs(old.name, now.name)) then.push({kind: 'variable', from: trimmed(old.name), to: trimmed(now.name)});
  }
  for (const old of before.players ?? []) {
    const now = (after.players ?? []).find(p => p.id === old.id);
    if (now && differs(old.role, now.role)) then.push({kind: 'player', from: trimmed(old.role), to: trimmed(now.role)});
  }
  for (const old of before.teams ?? []) {
    const now = (after.teams ?? []).find(t => t.id === old.id);
    if (now && differs(old.name, now.name)) then.push({kind: 'team', from: trimmed(old.name), to: trimmed(now.name)});
  }
  for (const old of before.timers ?? []) {
    const now = (after.timers ?? []).find(t => t.id === old.id);
    if (now && differs(old.name, now.name)) then.push({kind: 'timer', from: trimmed(old.name), to: trimmed(now.name)});
  }
  return [...first, ...then];
}
