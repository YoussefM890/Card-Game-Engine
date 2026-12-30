const DAY = 24 * 60 * 60 * 1000;

/** "today, 18:42", "yesterday, 9:05", "28 December, 18:42", "28 December 2025": when something was, in the reader's own time. */
export function whenText(at: string | number | Date, now = new Date()): string {
  const when = new Date(at);
  const midnight = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
  const days = Math.round((midnight(now) - midnight(when)) / DAY);
  const time = `${when.getHours()}:${String(when.getMinutes()).padStart(2, '0')}`;
  if (days === 0) return `today, ${time}`;
  if (days === 1) return `yesterday, ${time}`;
  const date = `${when.getDate()} ${when.toLocaleString('en', {month: 'long'})}`;
  return when.getFullYear() === now.getFullYear() ? `${date}, ${time}` : `${date} ${when.getFullYear()}`;
}

/** The same at the start of a line. */
export const whenLine = (at: string | number | Date): string => whenText(at).replace(/^[ty]/, letter => letter.toUpperCase());
