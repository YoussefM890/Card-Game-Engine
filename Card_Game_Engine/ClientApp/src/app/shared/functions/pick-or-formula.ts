/**
 * v0.50 (PO findings 10 and 23): a box that picks players, sides or cells may be written as a formula instead
 * (game.Turn, row.Player, me.Hand), since the engine works out every part of it. These turn what is picked into
 * the text a formula field shows, and back, the same way in every such box.
 */

/** One thing a list offers: its value (an id, or a word such as me) and what it shows. */
export interface Pickable {
  value: number | string;
  display: string;
}

/** The parts of a list as written: split at its commas outside brackets and quotes ("8, from(game.A, 2)"). */
export function listParts(text: unknown): string[] {
  if (Array.isArray(text)) return text.map(t => String(t).trim()).filter(t => t !== '');
  const source = String(text ?? '');
  const parts: string[] = [];
  let depth = 0, start = 0, quoted = false;
  for (let i = 0; i <= source.length; i++) {
    const c = source[i];
    if (c === '"') quoted = !quoted;
    else if (!quoted && c === '(') depth++;
    else if (!quoted && c === ')') depth--;
    if (i === source.length || (c === ',' && depth === 0 && !quoted)) {
      const part = source.slice(start, i).trim();
      if (part) parts.push(part);
      start = i + 1;
    }
  }
  return parts;
}

const words = (name: unknown) => String(name ?? '').replace(/_/g, ' ').replace(/\s+/g, ' ').trim().toLowerCase();

/** A name as a formula writes it: spaces become _ ("Player 1": Player_1). */
export const nameAsWritten = (name: string) => name.trim().replace(/\s+/g, '_');

/** The option a written part means: its value, or (for a name) its shown name, spaces written as _. */
function optionOf(part: string, options: Pickable[]): Pickable | undefined {
  // eslint-disable-next-line eqeqeq
  return options.find(o => String(o.value) == part)
    ?? options.find(o => typeof o.value === 'number' && words(o.display) === words(part) && words(part) !== '');
}

/** Whether a list holds a part its options don't have (a formula such as game.Turn): it shows as a formula. */
export function needsFormula(parts: string[], options: Pickable[]): boolean {
  // eslint-disable-next-line eqeqeq
  return parts.some(p => !options.some(o => String(o.value) == p));
}

/** What is picked, as a formula field shows it: a player by name (Player_1), a word such as me as it is. */
export function pickedAsWritten(parts: string[], options: Pickable[]): string {
  return parts.map(p => {
    const option = optionOf(p, options);
    return option && typeof option.value === 'number' ? nameAsWritten(option.display) : p;
  }).join(', ');
}

/** A written list back as picks: each part an option means becomes its value; any other part is kept as written. */
export function writtenAsPicked(text: unknown, options: Pickable[]): (number | string)[] {
  return listParts(text).map(p => optionOf(p, options)?.value ?? p);
}
