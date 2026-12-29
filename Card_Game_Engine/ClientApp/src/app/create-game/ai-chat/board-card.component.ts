import {Component, EventEmitter, Input, Output} from '@angular/core';
import {MatButton} from "@angular/material/button";
import {MatIcon} from "@angular/material/icon";
import {AcceptedBoard, BoardChoice, DrawnCell, MadeBoard, cardsWord, drawnFor} from "./ai-board";
import {CardPlace, placeCards} from "../../_reusable-components/cell-cards/cell-layouts";
import {USUAL_GAP, gapsOf, turnedBoard} from "../../shared/functions/board-size";
import {RotationsNeeded} from "../namespace/enums/perspective.enum";
import {ColorEnum, playersColors} from "../../shared/models/enums/color.enum";

/** A cell as the card draws it: its colour (the Board page's), its cards, and whose it is. */
interface ShownCell extends DrawnCell {
  back: string;
  ink: string;
  /** Its player's colour (null: the table's). */
  seat: string | null;
  cards: CardPlace[];
  word: string;
  size: { w: number, h: number };
  starts: boolean;
  tip: string;
}

/** The squares' size in the picture (px), for drawing cards in them. */
const SQUARE = {w: 52, h: 46, gap: 4};

/**
 * v0.54, the board step: the board the game will be built on, drawn small as a chosen seat sees it, before the game is
 * built. The person builds with it, changes it on the Board page (then this draws theirs), or says in the chat what to
 * change. An earlier card of the chat stays, and its board can be taken again.
 */
@Component({
  selector: 'app-board-card',
  imports: [MatButton, MatIcon],
  templateUrl: './board-card.component.html',
  styleUrl: './board-card.component.scss'
})
export class BoardCardComponent {
  @Input({required: true}) choice!: BoardChoice;
  /** The card waits for the person: its board is the one that would be built on. */
  @Input() waiting = false;
  @Input() busy = false;
  /** The board step still waits, on a newer card: this one's board can be taken again. */
  @Input() canGoBack = false;
  /** The builder's game, which "Edit it myself" would replace ('' when it holds none). */
  @Input() inBuilder = '';
  /** The board as it stands on the Board page (only while it is being edited). */
  @Input() edited: AcceptedBoard | null = null;
  /** The board that would be built on now (only while the card waits). */
  @Input() final: MadeBoard | null = null;
  @Output() build = new EventEmitter<void>();
  @Output() edit = new EventEmitter<void>();
  @Output() putBack = new EventEmitter<string>();
  @Output() stopEditing = new EventEmitter<void>();
  @Output() goBack = new EventEmitter<void>();
  @Output() say = new EventEmitter<void>();

  seat = 0;
  /** "Edit it myself" was pressed with a game in the builder: ask before replacing it. */
  asking = false;

  get board(): MadeBoard {
    return this.final ?? this.choice.boards[this.choice.at] ?? this.choice.boards[0];
  }

  /** The board shown is the person's: edited by hand, also when the AI changed it further. */
  get yours(): boolean {
    return !!this.board.hand;
  }

  /** On the Board page now, with something changed there. */
  get changed(): boolean {
    return !!this.choice.editing && !!this.final && this.final !== this.choice.boards[this.choice.at];
  }

  get title(): string {
    if (this.changed || this.yours) return 'Your board';
    return this.choice.from === 'back' ? 'The board you went back to' : 'The board';
  }

  /** The seats' colours: the Board page's own, by their place in the list. */
  seatColour(at: number): string {
    return playersColors[at % playersColors.length].background;
  }

  /** v0.61: how far apart the squares stand for the chosen seat (1: the usual gap). */
  get gaps(): { width: number, height: number } {
    const seat = this.board.players[this.seat];
    const {width, height} = gapsOf(turnedBoard(this.board.board, seat ? RotationsNeeded[seat.perspective] ?? 0 : 0));
    return {width: width / USUAL_GAP, height: height / USUAL_GAP};
  }

  private drawnOf: { board: MadeBoard, seat: number, drawn: { cells: ShownCell[], rows: number, columns: number } } | null = null;

  get drawn(): { cells: ShownCell[], rows: number, columns: number } {
    const board = this.board;
    this.seat = Math.min(this.seat, Math.max(0, board.players.length - 1));
    if (this.drawnOf?.board !== board || this.drawnOf.seat !== this.seat) {
      const drawn = drawnFor(board, board.players[this.seat]);
      this.drawnOf = {board, seat: this.seat, drawn: {...drawn, cells: drawn.cells.map(c => this.shown(c, board))}};
    }
    return this.drawnOf.drawn;
  }

  private shown(cell: DrawnCell, board: MadeBoard): ShownCell {
    const said = board.grid[cell.id] ?? {};
    const owner = board.players.findIndex(p => p.id === cell.player);
    const size = {
      w: cell.area.cols * (SQUARE.w + SQUARE.gap) - SQUARE.gap, h: cell.area.rows * (SQUARE.h + SQUARE.gap) - SQUARE.gap,
    };
    const word = cardsWord(said), squares = cell.area.cols * cell.area.rows;
    const count = word ? Math.min(8, squares + 3) : 1;
    const starts = cell.id === board.startingPosition;
    const sees = said.visibility === 3 ? 'nobody sees the faces' : said.visibility === 4 ? 'only its players see the faces' : 'everyone sees the faces';
    return {
      ...cell, ...this.colours(said, board), seat: owner < 0 ? null : this.seatColour(owner), size, word, starts,
      cards: placeCards(said.layout, count, size.w, size.h, Array.from({length: count}, (_, i) => i * 7 + cell.id),
        {unitWidth: SQUARE.w, unitHeight: SQUARE.h, spots: said.lastCard === 'anywhere' ? [] : undefined}).reverse(),
      tip: `${cell.label}: ${sees}${word ? `, cards lie as a ${word.toLowerCase()}` : ''}${starts ? '. The cards start here' : ''}`,
    };
  }

  /** The Board page's colours for who sees a cell: green everyone, red nobody, else the players' own. */
  private colours(said: any, board: MadeBoard): { back: string, ink: string } {
    if (said.visibility === 2) return {back: ColorEnum.Green, ink: ColorEnum.DarkGreen};
    if (said.visibility === 3) return {back: ColorEnum.Red, ink: ColorEnum.DarkRed};
    const seen = said.visibility !== 4 ? [] : (said.visibleTo ?? []).map((id: number) => board.players.findIndex(p => p.id === id))
      .filter((at: number) => at >= 0).map((at: number) => playersColors[at % playersColors.length]);
    if (!seen.length) return {back: 'var(--bg-primary)', ink: 'var(--text-primary)'};
    const part = 100 / seen.length;
    return {
      back: seen.length === 1 ? seen[0].background
        : `conic-gradient(${seen.map((c: any, i: number) => `${c.background} ${i * part}% ${(i + 1) * part}%`).join(', ')})`,
      ink: seen[0].color,
    };
  }

  pick(at: number) {
    if (this.choice.editing || !(this.waiting || this.canGoBack)) return;
    this.choice.at = at;
  }

  onEdit() {
    if (this.inBuilder && !this.asking) {
      this.asking = true;
      return;
    }
    this.asking = false;
    this.edit.emit();
  }
}
