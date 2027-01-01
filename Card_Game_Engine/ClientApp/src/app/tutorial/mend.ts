/**
 * v0.63: "Put it back" gives back what is gone, and only that: whatever else the player made since stays as it is. `good` is the game
 * as it was when all was there, `now` the one in which something is missing, and `fits` says whether nothing is. From `good` on, all he
 * changed is done once more, one change after the other, but for those that would take something away again.
 */
export function mend(good: any, now: any, fits: (it: any) => boolean): any {
  if (isSame(good, now) || fits(now)) return now;
  if (Array.isArray(good) && Array.isArray(now)) return mendList(good, now, fits);
  return isMap(good) && isMap(now) ? mendMap(good, now, fits) : good;
}

const isSame = (a: any, b: any) => JSON.stringify(a) === JSON.stringify(b);
const isMap = (it: any): it is Record<string, any> => !!it && typeof it === 'object' && !Array.isArray(it);

function mendMap(good: Record<string, any>, now: Record<string, any>, fits: (it: any) => boolean): Record<string, any> {
  let it = good;
  const withKey = (key: string, value: any) => {
    const {[key]: _, ...rest} = it;
    return value === undefined ? rest : key in it ? {...it, [key]: value} : {...rest, [key]: value};
  };
  for (const key of new Set([...Object.keys(good), ...Object.keys(now)])) it = withKey(key, mend(good[key], now[key], value => fits(withKey(key, value))));
  return it;
}

/** One thing of a list: as it was (none: he added it), and as it is (none: it is gone). */
interface Thing {
  was?: any;
  is?: any;
}

function mendList(good: readonly any[], now: readonly any[], fits: (it: any) => boolean): any[] {
  const things = pairs(good, now), values = new Map<Thing, any>(things.map(it => [it, it.was]));
  const list = (order = things) => order.map(it => values.get(it)).filter(it => it !== undefined);
  // (he may have put them in another order)
  const order = fits(list()) ? things : [...things].sort((a, b) => place(good, a) - place(good, b));
  for (const thing of order) {
    const value = mend(thing.was, thing.is, it => {
      const before = values.get(thing);
      values.set(thing, it);
      const does = fits(list(order));
      values.set(thing, before);
      return does;
    });
    values.set(thing, value);
  }
  return list(order);
}

const place = (good: readonly any[], {was}: Thing) => was === undefined ? good.length : good.indexOf(was);

/**
 * Which is which, in the order they have now; what is gone stands behind the one it stood behind. What has a number of its own goes by
 * that. Else the same ones are the same, and one that stands where another one stood is that one changed, if it is a rule that still
 * waits for the same, or hardly different.
 */
function pairs(good: readonly any[], now: readonly any[]): Thing[] {
  const ofGood = new Map<number, number>(), ofNow = new Map<number, number>();
  const join = (is: (g: number, n: number) => boolean) => good.forEach((_, g) => now.forEach((_, n) => {
    if (ofGood.has(g) || ofNow.has(n) || !is(g, n)) return;
    ofGood.set(g, n);
    ofNow.set(n, g);
  }));
  const own = hasNumbers(good) && hasNumbers(now);
  if (own) join((g, n) => good[g]?.id !== undefined && good[g].id === now[n]?.id);
  join((g, n) => isSame(good[g], now[n]));
  const fixed = new Map(ofNow), before = (at: number, has: (i: number) => boolean) => {
    while (--at >= 0) if (has(at)) return at;
    return -1;
  };
  const isThere = (g: number, n: number) => {
    const last = before(n, i => fixed.has(i)), was = before(g, i => [...fixed.values()].includes(i));
    return last < 0 ? was < 0 : fixed.get(last) === was;
  };
  join((g, n) => isThere(g, n) && (waitsForTheSame(good[g], now[n]) || isNearly(good[g], now[n])));

  const things: Thing[] = now.map((is, n) => ({is, was: ofNow.has(n) ? good[ofNow.get(n)!] : undefined}));
  good.forEach((was, g) => {
    if (ofGood.has(g)) return;
    const after = g ? things.findIndex(it => it.was === good[g - 1]) : -1;
    things.splice(after + 1, 0, {was});
  });
  return things;
}

/** Each of them has a number of its own, or none at all. (The steps of a rule have the number of their kind: there can be two.) */
function hasNumbers(things: readonly any[]): boolean {
  const ids = things.map(it => it?.id).filter(id => id !== undefined && id !== null);
  return new Set(ids).size === ids.length;
}

const waitsForTheSame = (a: any, b: any) => !!a?.triggers?.length && a.id === b?.id && isSame(a.triggers, b?.triggers);

/** One thing is different in it, or only a little of much. */
function isNearly(a: any, b: any): boolean {
  if (!isMap(a) || !isMap(b) || a['id'] !== b['id']) return false;
  const [less, more] = [traits(a), traits(b)].sort((x, y) => x.length - y.length), left = [...more];
  const other = less.filter(it => {
    const at = left.indexOf(it);
    if (at >= 0) left.splice(at, 1);
    return at < 0;
  }).length;
  return other <= Math.max(1, less.length / 6);
}

/** All that is said in it, without where. */
function traits(it: any, key = ''): string[] {
  if (Array.isArray(it)) return it.flatMap(one => traits(one, key));
  if (isMap(it)) return Object.entries(it).flatMap(([name, value]) => traits(value, name));
  return it === null || it === undefined || it === '' ? [] : [`${key}:${it}`];
}
