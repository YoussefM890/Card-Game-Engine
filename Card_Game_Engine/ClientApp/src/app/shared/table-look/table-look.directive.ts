import {computed, DestroyRef, Directive, effect, ElementRef, inject, input, signal} from '@angular/core';
import {findFile, GameFiles} from '../files/file-rules';
import {GameFilesService} from '../files/game-files.service';
import {isAppTable, TABLES} from '../services/theme.service';
import {colorTable, isColor, pictureTable, PictureTone, TableVariables, toneOf} from './table-look';

/** A table as the look names it: one of the app's, a color, or a picture among the game's files. */
export interface TableLook {
  table: string;
  tableShade?: number | null;
  /** The theme's own table: shown while a picture isn't here yet, or when there is none. */
  themeTable?: string;
}

const NAMES = ['--table-surface', '--table-rim', '--table-rim-light', '--table-ink', '--table-ink-muted', '--table-slot',
  '--table-slot-border', '--table-chip', '--table-radius', '--band-ink', '--band-ink-muted'];

/** What a card in the air needs to know of the table, and what it is called on the page. */
const FLYING = ['ink', 'chip'], AIR = '--air-';

/** Makes an element a table (v0.57): one of the app's by its class, one of the game's own by the same variables. */
@Directive({selector: '[appTableLook]'})
export class TableLookDirective {
  readonly look = input<TableLook | null>(null, {alias: 'appTableLook'});
  /** Whose files a picture is among; left out: the game's at the table. */
  readonly tableFiles = input<GameFiles | null | undefined>(undefined);

  /** Cards fly over the page, outside this element: they take this table's ink along (.motion-layer in themes/_table.scss). */
  readonly inkInTheAir = input(false);

  private element: HTMLElement = inject(ElementRef).nativeElement;
  private files = inject(GameFilesService);
  /** The picture whose colors are known (and which can therefore be drawn). */
  private tone = signal<{ url: string, tone: PictureTone } | null>(null);
  private shownClass = '';

  private pictureUrl = computed(() => {
    const table = this.look()?.table;
    if (!table || isColor(table)) return null;
    const given = this.tableFiles();
    const file = findFile(given === undefined ? this.files.atTable() : given, table, isAppTable)?.file;
    return file?.kind === 'picture' ? this.files.url(file) : null;
  });

  constructor() {
    effect(() => {
      const url = this.pictureUrl();
      if (url) void toneOf(url).then(tone => tone && this.tone.set({url, tone}));
    });
    effect(() => this.draw(this.look(), this.pictureUrl(), this.tone()));
    inject(DestroyRef).onDestroy(() => this.inkInTheAir() && FLYING.forEach(name => document.body.style.removeProperty(AIR + name)));
  }

  private draw(look: TableLook | null, url: string | null, known: { url: string, tone: PictureTone } | null) {
    let own: TableVariables = {};
    let name = '';
    if (isColor(look?.table)) own = colorTable(look!.table);
    else if (url && known?.url === url) own = pictureTable(url, known.tone, look?.tableShade);
    else if (look) name = isAppTable(look.table) ? look.table : look.themeTable ?? TABLES[0].id;

    const shown = name ? `table-${name}` : 'table-own';
    if (shown !== this.shownClass) {
      if (this.shownClass) this.element.classList.remove(this.shownClass);
      this.element.classList.add(this.shownClass = shown);
    }
    // (words on a picture get a soft shadow: themes/_table.scss)
    this.element.classList.toggle('table-picture', !!own['--table-surface']?.includes('url('));
    for (const variable of NAMES) {
      if (own[variable]) this.element.style.setProperty(variable, own[variable]);
      else this.element.style.removeProperty(variable);
    }
    if (!this.inkInTheAir()) return;
    const now = getComputedStyle(this.element);
    for (const name of FLYING) document.body.style.setProperty(AIR + name, now.getPropertyValue('--table-' + name));
  }
}
