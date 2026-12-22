/*
    v0.54 (PO's testing round 2, 2026-12-21): the AI asks in one ```questions block (format in AiProxyService.AskWell
    and assets/whatif/*.md). The chat shows only that block, as buttons, so whatever the AI wrote around it (its
    thinking, a question it reasoned away) is never seen. The person clicks an answer or types their own.
*/

export interface AiQuestion {
  /** 1-4 words, the question's tab. */
  header: string;
  question: string;
  options: string[];
  /** The option the AI would pick (index), if it said one. */
  suggested: number | null;
  /** The AI's own check, never shown to players: why it asks (never said, reads two ways, clash), and what plays differently. */
  why?: string;
  differs?: string;
  /** Settled from the person's rules and turned back into a question ("Change"): `suggested` is what the rules gave. */
  fromRules?: boolean;
}

/** What the person chose for one question: an option, their own words, or nothing yet. */
export interface AiAnswer {
  pick: number | null;
  own: string;
}

const QUESTIONS_BLOCK = /```questions[ \t]*\r?\n([\s\S]*?)```/g;

/** The questions of a reply's last ```questions block; null when it has none (or nothing in it can be read). */
export function questionsIn(text: string): AiQuestion[] | null {
  const data = lastBlock(text);
  const list: any[] = Array.isArray(data) ? data : Array.isArray(data?.questions) ? data.questions : [];
  const out = readQuestions(list);
  return out.length ? out : null;
}

/** The JSON of a reply's last ```questions block (comments and trailing commas forgiven); undefined when none can be read. */
function lastBlock(text: string): any {
  const body = [...(text ?? '').matchAll(QUESTIONS_BLOCK)].at(-1)?.[1];
  if (body === undefined) return undefined;
  try {
    return JSON.parse(body.replace(/^\s*\/\/.*$/gm, '').replace(/,(\s*[}\]])/g, '$1'));
  } catch {
    return undefined;
  }
}

function readQuestions(list: any[]): AiQuestion[] {
  return list.map((q: any): AiQuestion | null => {
    const question = String(q?.question ?? q?.q ?? '').trim();
    if (!question) return null;
    const options = (Array.isArray(q?.options) ? q.options : []).map((o: any) => String(o?.label ?? o ?? '').trim()).filter(Boolean);
    const at = Number(q?.suggested);
    return {
      header: String(q?.header ?? '').trim() || question.split(/\s+/).slice(0, 3).join(' '),
      question,
      options,
      suggested: Number.isInteger(at) && at >= 0 && at < options.length ? at : null,
      why: q?.why ? String(q.why).trim() : undefined,
      differs: q?.differs ? String(q.differs).trim() : undefined,
    };
  }).filter((q): q is AiQuestion => !!q);
}

/** A reply that is still coming in and has begun its questions block: nothing of it is shown yet. */
export function asksSoon(text: string): boolean {
  return /```questions\b/.test(text ?? '');
}

/** The reply has a ```questions block that cannot be read (broken JSON, or cut off before its closing fence). */
export function brokenQuestions(text: string): boolean {
  return asksSoon(text) && !questionsIn(text);
}

/**
 * A block that still cannot be read once it was asked for again: its questions as plain numbered words, with
 * everything before the block (the AI's thinking) left out. Null when the reply has no such block.
 */
export function plainQuestions(text: string): string | null {
  if (!brokenQuestions(text)) return null;
  let body = text.slice(text.lastIndexOf('```questions') + '```questions'.length);
  const end = body.indexOf('```');
  if (end >= 0) body = body.slice(0, end);
  const found = [...body.matchAll(/"question"\s*:\s*"((?:[^"\\]|\\.)*)"/g)].map(m => {
    try {
      return JSON.parse(`"${m[1]}"`) as string;
    } catch {
      return m[1];
    }
  });
  return found.length ? found.map((q, i) => `${i + 1}. ${q}`).join('\n\n') : body.trim() || null;
}

/** v0.54 (round 2): a question the review settled instead of asking, with how and why. */
export interface SettledQuestion {
  question: string;
  /**
   * "said", "cannot happen", "plays the same", "no limit" (a limit nobody mentioned: there is none), "display" (how
   * the app shows it, not a rule) or "follows" (a rule the person gave decides it: they are told).
   */
  kind: string;
  answer: string;
  quote: string;
  /** The option (index) the answer is, when the review said it. */
  option?: number | null;
  /** The question as it was asked, so the person can still answer it another way ("Change"). */
  asked?: AiQuestion;
  /** Settled as "said" in a well-known game by its usual rules: the quote is not the person's own words. */
  unchecked?: boolean;
}

/** What the person wrote, to check the review's quotes against. In a known game its usual rules may be quoted too. */
export interface PersonWords {
  words: string;
  known: boolean;
}

/** The review's verdict: the questions to ask, the ones it settled, and how many the app sent back to be asked. */
export interface Reviewed {
  ask: AiQuestion[];
  settled: SettledQuestion[];
  sentBack: number;
}

const KINDS = ['said', 'cannot happen', 'plays the same', 'no limit', 'display', 'follows'];

/** Words only: case, punctuation and spacing aside. */
const plainWords = (text: string) => (text ?? '').toLowerCase().replace(/[^\p{L}\p{N}]+/gu, ' ').trim();

/**
 * The person's own words: the request and what they answered. The questions, their options and a suggestion the
 * person did not choose are the AI's words, so they are left out.
 */
export function personWords(request: string, qa: string[]): string {
  const answers = qa.map(x => x.split(/\n\nThe user answered:\n/).slice(1).join('\n')).join('\n').split('\n')
    .filter(line => !line.includes(NOT_CHOSEN) && !line.includes(NO_ANSWER))
    .map(line => line.replace(/^\d+\.\s[^:]*:\s/, ''));
  return [request, ...answers].join('\n');
}

/** A quote found in the person's words: whole, or in parts around "..."; at least three words in a row. */
export function isQuoted(quote: string, words: string): boolean {
  const all = ` ${plainWords(words)} `;
  const parts = quote.split(/\u2026|\.{3}|\s\/\s/).map(plainWords).filter(Boolean);
  return parts.some(x => x.split(' ').length >= 3) && parts.every(x => all.includes(` ${x} `));
}

/**
 * v0.54 (round 2, trial): reads the review's verdict. An old plain list is read as the questions to ask. Null when
 * its reply cannot be read (then the questions stay as they were).
 * The app checks what the review only promised: a question "said" by the person needs a quote of their own words, and
 * one left out of both lists was never settled. Both go back to be asked (a question too many, never a guess).
 */
export function reviewedQuestions(text: string, asked: AiQuestion[], person: PersonWords): Reviewed | null {
  const data = lastBlock(text);
  if (data === undefined) return null;
  const list = Array.isArray(data) ? data : Array.isArray(data?.ask) ? data.ask : Array.isArray(data?.questions) ? data.questions : null;
  if (!list) return null;
  const ask = readQuestions(list);
  const given = (Array.isArray(data?.settled) ? data.settled : []).map((x: any): SettledQuestion => {
    const kind = String(x?.kind ?? '').trim().toLowerCase();
    return {
      question: String(x?.question ?? '').trim(), kind: KINDS.includes(kind) ? kind : 'said', answer: String(x?.answer ?? '').trim(),
      quote: String(x?.quote ?? '').trim(), option: Number.isInteger(x?.option) ? x.option : null,
    };
  }).filter((x: SettledQuestion) => x.question);
  // Each settled one is matched to the question it settles: by its words, else in order when the numbers fit
  const same = (a: string, b: string) => plainWords(a) === plainWords(b);
  const left = asked.filter(q => !ask.some(k => same(k.question, q.question)));
  for (const x of given) {
    const i = left.findIndex(q => same(q.question, x.question));
    if (i >= 0) x.asked = left.splice(i, 1)[0];
  }
  const unmatched = given.filter((x: SettledQuestion) => !x.asked);
  if (unmatched.length === left.length) unmatched.forEach((x: SettledQuestion) => x.asked = left.shift());
  const settled: SettledQuestion[] = [], back: AiQuestion[] = [...left];
  for (const x of given as SettledQuestion[]) {
    if (!x.asked) continue; // settles nothing that was asked
    const checked = x.kind !== 'said' || isQuoted(x.quote, person.words);
    if (checked) settled.push(x);
    else if (person.known) settled.push({...x, unchecked: true});
    else back.push(x.asked);
  }
  return {ask: [...ask, ...back], settled, sentBack: back.length};
}

/** The settled answers the person sees before they send theirs: those they may not have thought of. */
export function shownSettled(settled: SettledQuestion[]): SettledQuestion[] {
  return settled.filter(x => x.answer && (x.kind === 'follows' || x.unchecked));
}

/** A settled answer the person wants to change, as a question again: its options as written, the settled one marked. */
export function settledAsQuestion(x: SettledQuestion): AiQuestion {
  const q = x.asked;
  const options = [...(q?.options ?? [])];
  let at = x.option !== null && x.option !== undefined && x.option >= 0 && x.option < options.length ? x.option
    : options.findIndex(o => plainWords(o) === plainWords(x.answer));
  if (at < 0) {
    options.unshift(x.answer); // none of its options says it
    at = 0;
  }
  return {header: q?.header ?? x.question.split(/\s+/).slice(0, 3).join(' '), question: x.question, options, suggested: at, fromRules: true};
}

/** The text without its ```questions blocks (a step whose questions were all dropped asks nothing). */
export function withoutQuestions(text: string): string {
  return (text ?? '').replace(QUESTIONS_BLOCK, '').trim();
}

/** The review step's request: the step's own request and the questions it wants to ask. */
export function reviewRequest(request: string, questions: AiQuestion[]): string {
  return `${request}\n\n# QUESTIONS TO CHECK\n\n\`\`\`questions\n${JSON.stringify(questions, null, 1)}\n\`\`\``;
}

/**
 * The questions the review settled, for the later steps and the build: never asked again, each with its answer.
 * Those that follow from a rule are listed for the build to tell the person (its ```settled block).
 */
export function settledByReview(settled: SettledQuestion[], toldHeading: string): string {
  if (!settled.length) return '';
  const line = (x: SettledQuestion) => `- ${x.question}${x.answer ? ` -> ${x.answer}` : ''}${x.quote ? ` (${x.kind}: "${x.quote}")` : ` (${x.kind})`}`;
  const follows = settled.filter(x => x.kind === 'follows'), rest = settled.filter(x => x.kind !== 'follows');
  return '# ALREADY SETTLED BY THE REQUEST\n\nChecked against the request: never ask these again, and use these answers.' +
    (rest.length ? '\n' + rest.map(line).join('\n') : '') +
    (follows.length ? `\n\n${toldHeading}\n` + follows.map(line).join('\n') : '');
}

/** The app's own turn when a questions block cannot be read: never drawn, it asks for the block again. */
export const QUESTIONS_AGAIN = 'Your ```questions block could not be read. Send only the block again, as valid JSON ' +
  '(the same questions), closed with ```. Nothing else.';

/** The questions as the AI gets them back with the person's answers ("Asked: ..."). */
export function questionsText(questions: AiQuestion[]): string {
  return questions.map((q, i) => {
    const options = q.options.length ? `\n   Options: ${q.options.join(' / ')}` : '';
    const suggested = q.suggested !== null ? `\n   Suggested: ${q.options[q.suggested]}` : '';
    return `${i + 1}. ${q.question}${options}${suggested}`;
  }).join('\n');
}

const NOT_CHOSEN = '(your suggestion; I did not choose)';
const NO_ANSWER = 'No answer: you decide.';

/** One answer in words: the option clicked, the person's own words, or the suggestion when they left it. */
export function answerOf(q: AiQuestion, a: AiAnswer | undefined): string {
  if (a?.own.trim()) return a.own.trim();
  if (a?.pick !== null && a?.pick !== undefined) return q.options[a.pick];
  return q.suggested !== null ? `${q.options[q.suggested]} ${NOT_CHOSEN}` : NO_ANSWER;
}

/** The person's turn: one line per question, header first, as the chat shows it and the AI reads it. */
export function answersText(questions: AiQuestion[], answers: (AiAnswer | undefined)[]): string {
  return questions.map((q, i) => `${i + 1}. ${q.header}: ${answerOf(q, answers[i])}`).join('\n');
}
