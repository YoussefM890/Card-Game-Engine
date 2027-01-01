/** How long to wait before each new try: a network that was gone for a moment is back by then. */
const WAITS = [400, 1200, 2500];

/** v0.63: loads something, and tries again a few times when it doesn't come. Nothing is kept of a try that failed. */
export async function keepsTrying<T>(load: () => Promise<T>, waits: readonly number[] = WAITS): Promise<T> {
  for (const wait of waits) {
    try { return await load(); } catch { await new Promise(done => setTimeout(done, wait)); }
  }
  return load();
}
