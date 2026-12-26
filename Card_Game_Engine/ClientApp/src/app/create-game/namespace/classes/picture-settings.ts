/*
 * v0.57: a game's "pictures" hold its card pictures (long, and nothing an AI, the checks or Simulate can use) and a few
 * settings that say how the cards are drawn. These functions keep the two apart. Pure: no Angular (the AI's part of the
 * app runs outside it too).
 */

/** What is behind the cards, whether their names show, and whether they have a back at all: what an AI that sees no pictures reads and may change. */
export function drawnSettings(pictures: any): { behind?: string, backBehind?: string, back?: string, showName?: false } {
  const out: ReturnType<typeof drawnSettings> = {};
  if (pictures?.behind) out.behind = pictures.behind;
  if (pictures?.backBehind) out.backBehind = pictures.backBehind;
  if (pictures?.back === 'none') out.back = 'none';
  if (pictures?.showName === false) out.showName = false;
  return out;
}

/** A game without its pictures: what the AI, Simulate and the checks get (they never need them), how its cards are drawn kept. */
export function withoutPictures<T extends { pictures?: unknown }>(game: T): T {
  if (!game?.pictures) return game;
  const {pictures, ...rest} = game;
  const kept = drawnSettings(pictures);
  return (Object.keys(kept).length ? {...rest, pictures: kept} : rest) as T;
}

/** The pictures of a game after a change by someone who never saw them: the game's own, with how the cards are drawn as the change says. */
export function keptPictures(had: any, said: any): any {
  if (said?.items && Object.keys(said.items).length) return said;
  const {behind, backBehind, back, showName, ...rest} = had ?? {};
  const now = {...rest, ...(back && back !== 'none' ? {back} : {}), ...drawnSettings(said)};
  return Object.keys(now).length ? {items: {}, ...now} : null;
}
