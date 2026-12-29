/**
 * v0.61: whether a formula field may ask chance (random(1, 6), .random). Only where a formula is worked out once: a step's
 * boxes, a variable's starting value, a timer's time, a function's own formula. Such a box carries data-chance="yes"; a box in
 * it that is worked out again and again ("Which cards") carries data-chance="no". The nearest one counts, and without one it
 * may not: the list as you type doesn't offer it there and says why. The same places as the engine's checker allows.
 */
export function chanceAt(element: Element | null | undefined): boolean {
  return element?.closest('[data-chance]')?.getAttribute('data-chance') === 'yes';
}
