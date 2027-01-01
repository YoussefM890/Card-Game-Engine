/**
 * v0.63: whether this browser has shown who sees how far somebody comes: a line under Sam's question for the name, and one in his box on
 * the first page. Before that neither the name, nor the finished chapters, nor the number below leave it (progress.service.ts).
 */
const TOLD_KEY = 'cge.sam-told', NUMBER_KEY = 'cge.learner';

const read = (key: string) => { try { return localStorage.getItem(key); } catch { return null; } };
const write = (key: string, value: string) => { try { localStorage.setItem(key, value); return true; } catch { return false; } };

export const isTold = () => read(TOLD_KEY) === 'yes';

/** The line stood there, and he went on. */
export const tellsHim = () => void write(TOLD_KEY, 'yes');

/**
 * A random number, made the first time it is asked for: it tells two people with the same name apart and keeps the names of one
 * browser together, and is used for nothing else. Null:
 * it can't be kept here (he would be somebody else on every visit), or this page has no https, where a browser makes none.
 */
export function numberOfHis(): string | null {
  const kept = read(NUMBER_KEY);
  if (kept) return kept;
  const made = globalThis.crypto?.randomUUID?.();
  return made && write(NUMBER_KEY, made) ? made : null;
}
