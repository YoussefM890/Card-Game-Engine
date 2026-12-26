/*
 * A table of the game's own (v0.57): any color, or a picture. It sets the same variables as the app's four tables
 * (src/themes/_table.scss), worked out so that everything written on the table can be read on it.
 */

export type TableVariables = Record<string, string>;
type Rgb = [number, number, number];

export const isColor = (value: unknown): value is string => typeof value === 'string' && /^#[0-9a-f]{6}$/i.test(value);

const parse = (hex: string): Rgb => [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16)) as Rgb;
const css = ([r, g, b]: Rgb, alpha = 1) => alpha === 1
  ? `#${[r, g, b].map(v => Math.round(v).toString(16).padStart(2, '0')).join('')}`
  : `rgba(${Math.round(r)}, ${Math.round(g)}, ${Math.round(b)}, ${alpha})`;
const mix = (a: Rgb, b: Rgb, share: number): Rgb => a.map((v, i) => v + (b[i] - v) * share) as Rgb;

/** How bright a color is to the eye, 0 to 1 (WCAG). */
export function luminance(color: Rgb): number {
  const [r, g, b] = color.map(v => v / 255).map(v => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

export const contrast = (a: Rgb, b: Rgb): number => {
  const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (light + 0.05) / (dark + 0.05);
};

/** The same for two colors written #rrggbb. */
export const contrastOf = (a: string, b: string): number => contrast(parse(a), parse(b));

const WHITE: Rgb = [255, 255, 255], BLACK: Rgb = [0, 0, 0];
/** Small text needs this much (WCAG AA). */
export const READABLE = 4.5;

/** The ink that reads best on all of these: a tinted white or black, or the pure one where the tint is not enough. */
function inkOn(places: Rgb[], tint: Rgb): { ink: Rgb, light: boolean } {
  const worst = (ink: Rgb) => Math.min(...places.map(place => contrast(ink, place)));
  const light = worst(WHITE) >= worst(BLACK);
  const [pure, soft] = light ? [WHITE, mix(tint, WHITE, 0.92)] : [BLACK, mix(tint, BLACK, 0.86)];
  return {ink: worst(soft) >= READABLE + 0.6 ? soft : pure, light};
}

function variables(surface: string, places: Rgb[], base: Rgb, chip: number): TableVariables {
  const {ink, light} = inkOn(places, base);
  return {
    '--table-surface': surface,
    '--table-rim': css(mix(base, BLACK, light ? 0.6 : 0.45)),
    '--table-rim-light': css(mix(base, BLACK, light ? 0.4 : 0.25)),
    '--table-ink': css(ink),
    '--table-ink-muted': css(ink, 0.74),
    '--table-slot': css(light ? WHITE : BLACK, 0.07),
    '--table-slot-border': css(light ? WHITE : BLACK, light ? 0.18 : 0.24),
    '--table-chip': css(light ? mix(base, BLACK, 0.8) : mix(base, WHITE, 0.75), chip),
    '--table-radius': '72px',
    // for words on something that is dark on every table (the big words in the middle)
    '--band-ink': light ? css(ink) : '#ffffff',
    '--band-ink-muted': light ? css(ink, 0.74) : 'rgba(255, 255, 255, 0.78)',
  };
}

/** A table of one color: lighter in the middle, darker at the edge, like the app's own felt. */
export function colorTable(hex: string): TableVariables {
  const base = parse(hex);
  const dark = luminance(base) < 0.18;
  const [middle, edge] = dark ? [mix(base, WHITE, 0.1), mix(base, BLACK, 0.32)] : [mix(base, WHITE, 0.16), mix(base, BLACK, 0.1)];
  return variables(`radial-gradient(ellipse at 50% 45%, ${css(middle)} 0%, ${hex} 55%, ${css(edge)} 100%)`, [middle, base, edge], base, dark ? 0.55 : 0.6);
}

/** What a picture's colors are, for the text over it: the average, and a dark and a bright part of it. */
export interface PictureTone {
  average: Rgb;
  dark: Rgb;
  bright: Rgb;
}

/** The shade that makes white text on this picture readable: 0 for a dark picture, at most 70. */
export function shadeFor(tone: PictureTone): number {
  for (let shade = 0; shade < 70; shade += 5) {
    const over = (color: Rgb) => contrast(WHITE, mix(color, BLACK, shade / 100));
    if (over(tone.average) >= 6 && over(tone.bright) >= 4) return shade;
  }
  return 70;
}

/** A table that is a picture, darker by so much (0 to 90; null: as much as the text on it needs). */
export function pictureTable(url: string, tone: PictureTone, shade: number | null | undefined): TableVariables {
  const share = Math.min(90, Math.max(0, shade ?? shadeFor(tone))) / 100;
  const seen = [tone.average, tone.average, tone.dark, tone.bright].map(color => mix(color, BLACK, share));
  const over = `rgba(0, 0, 0, ${share})`;
  return {
    ...variables(`linear-gradient(${over}, ${over}), url("${url}") center / cover no-repeat`, seen.slice(0, 2), seen[0], 0.68),
    '--table-radius': '36px',
  };
}

const tones = new Map<string, Promise<PictureTone | null>>();

/** Looks at a picture once and remembers its tone; null when it can't be opened. */
export function toneOf(url: string): Promise<PictureTone | null> {
  let tone = tones.get(url);
  if (!tone) {
    tone = readTone(url).catch(() => null);
    tones.set(url, tone);
    void tone.then(found => found ?? tones.delete(url)); // a picture that wasn't there yet is asked for again
  }
  return tone;
}

async function readTone(url: string): Promise<PictureTone> {
  const image = new Image();
  image.crossOrigin = 'anonymous';
  image.src = url;
  await image.decode();
  const canvas = document.createElement('canvas');
  [canvas.width, canvas.height] = [32, 32];
  const context = canvas.getContext('2d', {willReadFrequently: true})!;
  context.fillStyle = '#1d1d1d'; // what shows behind a see-through picture
  context.fillRect(0, 0, 32, 32);
  context.drawImage(image, 0, 0, 32, 32);
  const data = context.getImageData(0, 0, 32, 32).data;
  const pixels: Rgb[] = Array.from({length: 1024}, (_, i) => [data[i * 4], data[i * 4 + 1], data[i * 4 + 2]]);
  const average = (list: Rgb[]) => [0, 1, 2].map(c => list.reduce((sum, p) => sum + p[c], 0) / list.length) as Rgb;
  pixels.sort((a, b) => luminance(a) - luminance(b));
  return {average: average(pixels), dark: average(pixels.slice(0, 150)), bright: average(pixels.slice(-150))};
}
