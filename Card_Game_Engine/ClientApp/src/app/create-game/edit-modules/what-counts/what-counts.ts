/** v0.58: what counts for bots as the game file has it (one line is a text, several a list) as lines to write in. */
export function goalLines(goal: unknown): string[] {
  const lines = (Array.isArray(goal) ? goal : [goal]).filter((l): l is string => typeof l === 'string' && !!l.trim());
  return lines.length ? lines.map(l => l.trim()) : [''];
}

/** The lines as the game file has them: '' when nothing is written. */
export function goalToSave(lines: string[]): string | string[] {
  const written = lines.map(l => l.trim()).filter(Boolean);
  return written.length > 1 ? written : written[0] ?? '';
}
