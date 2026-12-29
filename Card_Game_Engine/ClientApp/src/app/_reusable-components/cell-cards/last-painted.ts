/** Once the browser has painted: its next picture shows the page as it is now. */
const afterPaint = (then: () => void) => {
  requestAnimationFrame(() => setTimeout(then));
};

/**
 * v0.61: how something looked when the page was last painted, so what a viewer saw. Between two pictures the page can be worked
 * out several times (an update, and Angular's own round after it); the last result before this one may never have been seen.
 */
export class LastPainted<T> {
  constructor(private value: T, private readonly painted: (then: () => void) => void = afterPaint) {
  }

  get seen(): T {
    return this.value;
  }

  /** It looks like this now: seen from the next picture on. */
  next(value: T) {
    this.painted(() => this.value = value);
  }
}

export function sameKeys<K>(a: Set<K>, b: Set<K>): boolean {
  return a.size === b.size && [...a].every(key => b.has(key));
}
