/**
 * How many players a game seats: the game itself and each of its variants (v0.43). A variant holds only its
 * differences, so its seats are the game's, plus the players it adds, minus the ones it takes out.
 */
export function playerRange(game: any): { min: number, max: number } {
  const own: any[] = game?.players ?? [];
  const counts = [own.length];
  for (const variant of game?.variants ?? []) {
    const changed: any[] = Array.isArray(variant?.changes?.players) ? variant.changes.players : [];
    const out = changed.filter(p => p?.remove === true).length;
    const added = changed.filter(p => p?.remove !== true && !own.some(o => o.id === p?.id)).length;
    counts.push(own.length + added - out);
  }
  return {min: Math.min(...counts), max: Math.max(...counts)};
}
