import {Injectable} from '@angular/core';
import {BehaviorSubject} from 'rxjs';

/**
 * How a game looks: theme, table, card back and card face. Every field is an id from the lists below; the engine
 * keeps the same ids (Engine/Appearance/AppearanceCatalog.cs) so the AI and the checker know them. A missing or
 * unknown id means "the default".
 */
export interface Appearance {
  theme?: string | null;
  table?: string | null;
  cardBack?: string | null;
  cardFace?: string | null;
  /** How fast cards move: "slow", "normal" or "fast". */
  animationSpeed?: string | null;
}

/** What a player picked for themselves on this browser. Wins over the game's appearance. */
export interface PlayerAppearance extends Appearance {
  reduceMotion?: boolean;
  /** Pointing at a card in a hand, row or column shows it fully, over its neighbours. Off unless chosen. */
  showHoveredCard?: boolean;
  /** Where the names of the table's cells show: "always" (left out), "empty" (only in empty cells) or "off". */
  cellNames?: CellNames | null;
}

/** A player's choice for the names of the table's cells. */
export type CellNames = 'always' | 'empty' | 'off';

export const CELL_NAMES: { id: CellNames, name: string, help: string }[] = [
  {id: 'always', name: 'Always', help: 'In an empty cell, and next to a cell that holds cards.'},
  {id: 'empty', name: 'Empty cells only', help: 'Only where no card lies; cells with cards show no name.'},
  {id: 'off', name: 'Off', help: 'No names on the table. Pointing at a cell still shows its name.'},
];

export interface AppearanceOption {
  id: string;
  name: string;
}

export interface ThemeOption extends AppearanceOption {
  dark: boolean;
  /** The table that suits the theme when the game doesn't pick one. */
  table: string;
}

export const THEMES: ThemeOption[] = [
  {id: 'felt', name: 'Felt Lounge', dark: true, table: 'green-felt'},
  {id: 'arcade', name: 'Arcade Night', dark: true, table: 'midnight'},
  {id: 'paper', name: 'Paper', dark: false, table: 'green-felt'},
];

export const TABLES: AppearanceOption[] = [
  {id: 'green-felt', name: 'Green felt'},
  {id: 'blue-felt', name: 'Blue felt'},
  {id: 'walnut', name: 'Walnut'},
  {id: 'midnight', name: 'Midnight stage'},
];

export const CARD_BACKS: AppearanceOption[] = [
  {id: 'burgundy', name: 'Burgundy'},
  {id: 'felt-gold', name: 'Felt gold'},
  {id: 'sunburst', name: 'Sunburst'},
  {id: 'slash', name: 'Slash'},
  {id: 'minimal', name: 'Minimal'},
];

export const CARD_FACES: AppearanceOption[] = [
  {id: 'classic', name: 'Classic'},
  {id: 'big-index', name: 'Big index'},
  {id: 'four-colour', name: 'Four-colour'},
];

export const ANIMATION_SPEEDS: AppearanceOption[] = [
  {id: 'slow', name: 'Slow'},
  {id: 'normal', name: 'Normal'},
  {id: 'fast', name: 'Fast'},
];

export const DEFAULT_THEME = 'felt';
const DEFAULT_CARD_BACK = 'burgundy';
const DEFAULT_CARD_FACE = 'classic';

/** The appearance actually in use, every field resolved to a known id. */
export interface ResolvedAppearance {
  theme: ThemeOption;
  table: string;
  cardBack: string;
  /** The player picked a card back for themselves: at a table it also replaces a deck's own back (v0.42). */
  cardBackPicked: boolean;
  cardFace: string;
  animationSpeed: string;
  reduceMotion: boolean;
  showHoveredCard: boolean;
  cellNames: CellNames;
}

/**
 * Applies the theme to the page and works out which table, card back and card face to draw. The player's own
 * choices win; then the game's (only while a game is shown); then the defaults.
 */
@Injectable({
  providedIn: 'root'
})
export class ThemeService {
  private readonly KEY = 'cge-appearance';
  private readonly OLD_KEY = 'cge-theme';

  private player: PlayerAppearance = this.load();
  private game: Appearance | null = null;
  private resolvedSubject = new BehaviorSubject<ResolvedAppearance>(this.resolve());

  /** The appearance in use; changes when the player, the game or the page changes it. */
  appearance$ = this.resolvedSubject.asObservable();

  constructor() {
    this.apply();
  }

  get current(): ResolvedAppearance {
    return this.resolvedSubject.value;
  }

  get playerChoice(): PlayerAppearance {
    return {...this.player};
  }

  get isDark(): boolean {
    return this.current.theme.dark;
  }

  get reduceMotion(): boolean {
    return this.current.reduceMotion;
  }

  /** Nothing should move on this screen: the player's own choice here, or the device's. */
  get still(): boolean {
    return this.reduceMotion || !!window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
  }

  /** Moves to the next theme (the quick button in the header). */
  toggleTheme(): void {
    const index = THEMES.findIndex(t => t.id === this.current.theme.id);
    this.setPlayerChoice({theme: THEMES[(index + 1) % THEMES.length].id});
  }

  /** Changes some of the player's choices; null clears one back to "use the game's / the default". */
  setPlayerChoice(change: Partial<PlayerAppearance>): void {
    this.player = {...this.player, ...change};
    localStorage.setItem(this.KEY, JSON.stringify(this.player));
    this.apply();
  }

  /** The appearance of the game being shown, or null when no game is shown. */
  setGameAppearance(appearance: Appearance | null | undefined): void {
    const next = appearance ?? null;
    if (JSON.stringify(next) === JSON.stringify(this.game)) return;
    this.game = next;
    this.apply();
  }

  /** The appearance a game would have for a player with no choices of their own (builder previews). */
  static resolveFor(appearance: Appearance | null | undefined): ResolvedAppearance {
    return ThemeService.merge({}, appearance ?? null);
  }

  private resolve(): ResolvedAppearance {
    return ThemeService.merge(this.player, this.game);
  }

  private static merge(player: PlayerAppearance, game: Appearance | null): ResolvedAppearance {
    const pick = (list: AppearanceOption[], ...ids: (string | null | undefined)[]) =>
      ids.find(id => !!id && list.some(o => o.id === id)) ?? null;
    const theme = THEMES.find(t => t.id === pick(THEMES, player.theme, game?.theme))
      ?? THEMES.find(t => t.id === DEFAULT_THEME)!;
    return {
      theme,
      table: pick(TABLES, player.table, game?.table) ?? theme.table,
      cardBack: pick(CARD_BACKS, player.cardBack, game?.cardBack) ?? DEFAULT_CARD_BACK,
      cardBackPicked: !!pick(CARD_BACKS, player.cardBack),
      cardFace: pick(CARD_FACES, player.cardFace, game?.cardFace) ?? DEFAULT_CARD_FACE,
      animationSpeed: pick(ANIMATION_SPEEDS, player.animationSpeed, game?.animationSpeed) ?? 'normal',
      reduceMotion: !!player.reduceMotion,
      showHoveredCard: !!player.showHoveredCard,
      cellNames: CELL_NAMES.find(option => option.id === player.cellNames)?.id ?? 'always',
    };
  }

  private apply(): void {
    const resolved = this.resolve();
    const body = document.body;
    THEMES.forEach(t => body.classList.remove(`theme-${t.id}`));
    body.classList.add(`theme-${resolved.theme.id}`);
    // Older styles still key dark tweaks off this class.
    body.classList.toggle('dark-theme', resolved.theme.dark);
    body.classList.toggle('reduce-motion', resolved.reduceMotion);
    this.resolvedSubject?.next(resolved);
  }

  private load(): PlayerAppearance {
    try {
      const stored = localStorage.getItem(this.KEY);
      if (stored) return JSON.parse(stored) ?? {};
    } catch {
      // A broken value falls back to the defaults.
    }
    // Before v0.29 the only choice was light or dark.
    const old = localStorage.getItem(this.OLD_KEY);
    if (old === 'light') return {theme: 'paper'};
    if (old === 'dark') return {theme: 'felt'};
    return {};
  }
}
