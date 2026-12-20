/**
 * v0.53 (the Map beside the rules): the chain of names a formula is writing where the caret is ("lane.Lane.top"),
 * cut into its steps, and how a formula made on the Map goes into the field.
 */

const NAME = /[\p{L}\p{N}_]/u;

/** Where the chain that ends at the caret starts: back over names, dots and whole (…) brackets. */
export function chainStart(text: string, caret: number): number {
  let at = Math.max(0, Math.min(caret, text.length));
  while (at > 0) {
    const letter = text[at - 1];
    if (NAME.test(letter) || letter === '.') {
      at--;
    } else if (letter === ')') {
      let depth = 0, i = at - 1;
      for (; i >= 0; i--) {
        if (text[i] === ')') depth++;
        else if (text[i] === '(' && --depth === 0) break;
      }
      // Only a call's brackets are in a chain (find(…), of(…)); brackets that group a sum end it
      if (i <= 0 || !NAME.test(text[i - 1])) break;
      at = i;
    } else {
      break;
    }
  }
  // A chain starts with a name, never a dot or a bracket
  while (at < caret && !NAME.test(text[at])) at++;
  return at;
}

/** The steps of a chain, split at its dots outside brackets: "tables.Seats.find(Who = me).Hand" → 4 steps. */
export function chainSteps(chain: string): string[] {
  const steps: string[] = [];
  let depth = 0, from = 0;
  for (let i = 0; i < chain.length; i++) {
    const letter = chain[i];
    if (letter === '(') depth++;
    else if (letter === ')') depth = Math.max(0, depth - 1);
    else if (letter === '.' && depth === 0) {
      steps.push(chain.slice(from, i).trim());
      from = i + 1;
    }
  }
  steps.push(chain.slice(from).trim());
  return steps.filter(s => s.length > 0);
}

/**
 * The steps the Map starts from in a field: the whole steps of the chain before the caret. A word being typed
 * ("lane.La|") is not yet a step: the Map shows where "lane" leads.
 */
export function stepsAt(text: string, caret: number): string[] {
  const chain = text.slice(chainStart(text, caret), caret);
  if (!chain) return [];
  const steps = chainSteps(chain);
  return chain.endsWith('.') || chain.endsWith(')') ? steps : steps.slice(0, -1);
}

/**
 * Puts a formula at the caret: in place of the chain being written there (with the rest of a word after the caret),
 * so "lane.La|" with "lane.Lane.top" becomes "lane.Lane.top|". Gives the new text and where the caret goes.
 */
export function putAt(text: string, caret: number, formula: string): { text: string, caret: number } {
  const at = Math.max(0, Math.min(caret, text.length));
  const from = chainStart(text, at);
  let end = at;
  while (end < text.length && NAME.test(text[end])) end++;
  return {text: text.slice(0, from) + formula + text.slice(end), caret: from + formula.length};
}
