/** "45 s", "12 min", "1 h 5 min": how long something took. */
export function lasting(seconds: number): string {
  if (seconds < 59.5) return `${Math.round(seconds)} s`;
  const minutes = Math.round(seconds / 60);
  if (minutes < 60) return `${minutes} min`;
  const [hours, rest] = [Math.floor(minutes / 60), minutes % 60];
  return hours >= 48 ? `${Math.round(hours / 24)} days` : rest ? `${hours} h ${rest} min` : `${hours} h`;
}

/** The pages of the app (visit.service: pageOf), as the owner reads them. */
export const PAGE_NAMES: Record<string, string> = {home: 'First page', join: 'Invite page', create: 'Builder', play: 'Table', keep: 'What we keep', manage: 'Owner\'s page'};

/** "1 bot", "3 bots". */
export const count = (n: number, one: string, more = one + 's'): string => `${n.toLocaleString('en')} ${n === 1 ? one : more}`;

/** "38 %"; without anything to divide by: nothing. */
export const share = (part: number, whole: number): string => whole ? `${Math.round(part / whole * 100)} %` : '';

/** The top of a scale for these numbers: round, and never under 4, so a curve of ones and twos isn't a wall. */
export function roundTop(most: number): number {
  if (most <= 4) return 4;
  const ten = 10 ** Math.floor(Math.log10(most));
  return [1, 2, 4, 5, 8, 10].map(n => n * ten).find(n => n >= most && n % 4 === 0) ?? 10 * ten + (10 * ten % 4 ? 2 : 0);
}
