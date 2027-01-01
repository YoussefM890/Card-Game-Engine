import {Marked, Token, Tokens} from 'marked';

/**
 * v0.63: the guide cut into its parts, made from assets/Guide.md itself: every heading, every line of a list and every
 * paragraph is one. A part that starts with a **bold** word (or a `quoted` one) has that word as its name: "Perspective".
 * So whoever writes the guide does nothing special for it, and a part always opens at its own line.
 */
export interface GuidePart {
  /** "defining-players/perspective": what an address names. A part without a name has a number instead. */
  id: string;
  /** What a person reads for it; empty for a plain paragraph or line. */
  name: string;
  /** Every way to say its name: "At least / At most" is two. In the words the finder compares (`wordsOf`). */
  names: string[][];
  /** The heading or the line it stands under. */
  up: GuidePart | null;
  /** 1 to 4 for a heading, 0 for the rest. */
  level: number;
  /** What it says itself (without the parts under it). */
  text: string;
  /** The words of the app it quotes: `Fill the table`, **Any card**. */
  said: string[][];
  /** Where it stands in the guide: 0 is the first. */
  at: number;
}

export interface Guide {
  parts: GuidePart[];
  /** The page to show; every part is the element with `data-part` = its number. */
  html: string;
}

/** Little words: they say almost nothing about which part is meant. */
export const LITTLE = new Set(('a an the of and or to in on at is are be it its for with from by as when while do does how what who whose which ' +
  'this that your you can may i me my no not so if then has have per one').split(' '));

/** The words of a text as they are compared: small letters, no signs, "players" as "player". What stands in brackets is left out. */
export function wordsOf(text: string): string[] {
  const plain = text.replace(/\s*\([^()]*\)/g, ' ').toLowerCase().replace(/[’']/g, '').match(/[\p{L}\p{N}ƒσ]+/gu)
    ?? text.toLowerCase().match(/[\p{L}\p{N}]+/gu) ?? [];
  return plain.map(one);
}

/** One of several: "players" and "player" are the same word, "boundaries" and "boundary" too. */
const one = (word: string): string => word.length < 4 || /(ss|us|is)$/.test(word) ? word
  : word.endsWith('ies') ? word.slice(0, -3) + 'y' : /(sh|ch|x)es$/.test(word) ? word.slice(0, -2) : word.endsWith('s') ? word.slice(0, -1) : word;

const slug = (name: string): string => name.replace(/\([^()]*\)/g, '').replace(/:.*$/, '').toLowerCase().replace(/&/g, 'and')
  .replace(/[’']/g, '').replace(/[^\p{L}\p{N}]+/gu, '-').replace(/^-|-$/g, '') || 'part';

/** Every way to say a name: whole, without what follows a ":", and in a line each side of a "/" or an "and" ("At least / At most", "Undo and Redo"). */
function namesOf(name: string, heading: boolean): string[][] {
  const ways = new Set([name, name.replace(/:.*$/, ''), ...heading ? [] : name.replace(/\([^()]*\)/g, ' ').split(/\s*\/\s*|,\s+| and /)]);
  return [...ways].map(wordsOf).filter(words => words.length);
}

const plain = (tokens: Token[] | undefined): string => (tokens ?? []).map(token =>
  'tokens' in token && token.tokens?.length ? plain(token.tokens) : token.type === 'br' ? ' ' : unescaped((token as Tokens.Text).text ?? '')).join('');
const unescaped = (text: string): string => text.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&');

/** The bold and quoted words a line starts with, together: "**Start Timer** and **Change Timer**" → "Start Timer / Change Timer". */
function nameAtStart(tokens: Token[]): string {
  const names: string[] = [];
  let joined = true;
  for (const token of tokens) {
    const quoted = token.type === 'strong' || token.type === 'codespan';
    if (!names.length && /^\s*(a|an|the)\s*$/i.test(plain([token]))) continue; // "the **answer**: a formula"
    if (quoted && joined) names.push(plain([token]).replace(/[:.]$/, '').trim());
    else if (!quoted && /^\s*(,|and|or|,\s*and|\/)\s*$/.test(plain([token])) && names.length) {
      joined = true;
      continue;
    } else break;
    joined = false;
  }
  return names.join(' / ');
}

/** What it quotes, wherever it stands in the line. */
function quotedIn(tokens: Token[]): string[] {
  return tokens.flatMap(token => token.type === 'strong' || token.type === 'codespan' ? [plain([token])]
    : 'tokens' in token && token.tokens ? quotedIn(token.tokens) : []);
}

/** Reads the guide: its parts, and the page with a mark on every one of them. */
export function readGuide(markdown: string): Guide {
  const marked = new Marked({gfm: true});
  const tokens = marked.lexer(markdown);
  const parts: GuidePart[] = [], ids = new Set<string>(), numbers = new Map<unknown, number>();
  const headings: GuidePart[] = [];

  const add = (token: unknown, inline: Token[], up: GuidePart | null, level = 0): GuidePart => {
    const text = plain(inline).replace(/\s+/g, ' ').trim();
    const name = level ? text : nameAtStart(inline);
    const under = up && (level ? '' : up.id + '/');
    let id = (under ?? '') + (name ? slug(name.split(' / ')[0]) : parts.length);
    for (let i = 2, first = id; ids.has(id); i++) id = `${first}-${i}`;
    ids.add(id);
    const part = {id, name, names: name ? namesOf(name, level > 0) : [], up, level, text, said: quotedIn(inline).map(wordsOf).filter(w => w.length), at: parts.length};
    numbers.set(token, parts.length);
    parts.push(part);
    return part;
  };

  const list = (items: Tokens.ListItem[], up: GuidePart | null) => {
    for (const item of items) {
      const own = item.tokens.filter(t => t.type === 'text' || t.type === 'paragraph') as (Tokens.Text | Tokens.Paragraph)[];
      const part = add(item, own.flatMap(t => t.tokens ?? [t]), up);
      for (const inner of item.tokens) if (inner.type === 'list') list((inner as Tokens.List).items, part);
    }
  };

  /** "**Pictures**" alone on a line is a small heading: what follows stands under it. */
  let small: GuidePart | null = null;
  for (const token of tokens) {
    const up = small ?? headings.at(-1) ?? null;
    if (token.type === 'heading') {
      const heading = token as Tokens.Heading;
      while (headings.length && headings.at(-1)!.level >= heading.depth) headings.pop();
      headings.push(add(heading, heading.tokens, headings.at(-1) ?? null, heading.depth));
      small = null;
    } else if (token.type === 'paragraph') {
      const paragraph = token as Tokens.Paragraph;
      const alone = paragraph.tokens.length === 1 && paragraph.tokens[0].type === 'strong';
      const part = add(paragraph, paragraph.tokens, alone ? headings.at(-1) ?? null : up);
      if (alone) small = part;
    } else if (token.type === 'list') {
      list((token as Tokens.List).items, up);
    } else if (token.type === 'table') {
      const table = token as Tokens.Table;
      for (const row of table.rows) add(row[0], [...row.flatMap((cell, i) => i ? [{type: 'text', raw: ' ', text: ': '} as Tokens.Text, ...cell.tokens] : cell.tokens)], up);
    }
  }

  const mark = (token: unknown) => numbers.has(token) ? ` data-part="${numbers.get(token)}"` : '';
  marked.use({
    renderer: {
      heading(token) {
        return `<h${token.depth}${mark(token)}>${this.parser.parseInline(token.tokens)}</h${token.depth}>\n`;
      },
      paragraph(token) {
        return `<p${mark(token)}>${this.parser.parseInline(token.tokens)}</p>\n`;
      },
      listitem(item) {
        return `<li${mark(item)}>${this.parser.parse(item.tokens)}</li>\n`;
      },
      tablecell(cell) {
        const tag = cell.header ? 'th' : 'td';
        return `<${tag}${mark(cell)}>${this.parser.parseInline(cell.tokens)}</${tag}>\n`;
      },
    },
  });
  return {parts, html: marked.parser(tokens)};
}

/** Whether a part stands in another one (or is it). */
export function isIn(part: GuidePart, other: GuidePart): boolean {
  for (let one: GuidePart | null = part; one; one = one.up) if (one === other) return true;
  return false;
}

/** The nearest part with a name: itself, or what it stands under. */
export function named(part: GuidePart): GuidePart {
  let one = part;
  while (!one.name && one.up) one = one.up;
  return one;
}

/** The headings above it, the first one (the guide's own title) left out: "The Builder › Setting Up Players". */
export function pathOf(part: GuidePart): GuidePart[] {
  const path: GuidePart[] = [];
  for (let one = part.up; one; one = one.up) if (one.name && one.level !== 1) path.unshift(one);
  return path;
}
