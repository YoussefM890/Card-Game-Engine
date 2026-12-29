import {Component, DestroyRef, ElementRef, afterNextRender, computed, inject, input, signal} from '@angular/core';
import {NgTemplateOutlet} from "@angular/common";
import {toSignal} from "@angular/core/rxjs-interop";
import {MatIcon} from "@angular/material/icon";
import {SignalRService} from "../../shared/services/signalr.service";
import {Game} from "../namespace/classes/game";
import {roundTable} from "./seat-places";

/** Something to do at a seat, in words. */
interface SeatAct {
  label: string;
  hint?: string;
  run: () => void;
}

interface SeatCard {
  id: number;
  role: string;
  /** kept: its player left during the game and may come back. */
  who: 'me' | 'person' | 'bot' | 'empty' | 'kept';
  name: string;
  /** Whose seat it is while it is kept. */
  keptFor?: string;
  level: string;
  host: boolean;
  /** Their connection has dropped; the room keeps the seat for a while. */
  away: boolean;
  /** The side they play on, and its mark (teams of the maker's, not players on their own). */
  team: { name: string, color: string, sign: string } | null;
  acts: SeatAct[];
}

/** Teams are told apart by a colour and a sign, beside their name. */
const TEAM_LOOKS = [
  {color: '#f5b83d', sign: '●'}, {color: '#62b4ff', sign: '◆'}, {color: '#ff8595', sign: '▲'}, {color: '#7fdc90', sign: '■'},
];

/** The table's width at most, the gap between seats (.round has the same), and what a seat needs: for its buttons in words, for
 *  letters as big as elsewhere, and to be a seat at all (px). */
const WIDEST = 560, GAP = 8, FOR_WORDS = 166, NARROW = 100, LEAST = 70;
/** The middle of the table has room for a chosen seat's buttons. */
const FOR_BAR = 250;

/**
 * The lobby's seats (v0.42; a part of its own since v0.58): who sits where, with the actions to take or fill one. They
 * stand round a table where the players' hands lie on the board (seat-places.ts); a game without hands of their own has
 * them in a plain grid. Where a seat is too small for its buttons (a phone, many seats) it is tapped, and the buttons for
 * it stand in one bar. The host always has them; the others when "Players may choose their own seat" is on.
 */
@Component({
  selector: 'app-lobby-seats',
  imports: [MatIcon, NgTemplateOutlet],
  templateUrl: './lobby-seats.component.html',
  styleUrl: './lobby-seats.component.scss',
})
export class LobbySeatsComponent {
  private signalr = inject(SignalRService);

  readonly game = input<Game | null>(null);
  readonly host = input(false);
  /** The seat this person has, or null. */
  readonly mySeat = input<number | null>(null);

  protected readonly room = toSignal(this.signalr.roomState$, {initialValue: null});
  protected readonly open = computed(() => !!this.room()?.seatsOpen);
  /** What bots can play as and how each plays now (told to the host only). */
  protected readonly panel = toSignal(this.signalr.botPanel$, {initialValue: null});
  private mayChoose = computed(() => this.host() || this.open());

  /** The room there is, in px (a guess until it is measured), and whether it is low: a phone on its side. */
  private width = signal(typeof window === 'undefined' ? WIDEST : Math.min(WIDEST, window.innerWidth - 36));
  private low = signal(false);

  constructor() {
    const element = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
    const destroyed = inject(DestroyRef);
    const side = typeof window === 'undefined' ? null : window.matchMedia?.('(max-height: 500px) and (orientation: landscape)');
    if (side) {
      const turned = () => this.low.set(side.matches);
      turned();
      side.addEventListener('change', turned);
      destroyed.onDestroy(() => side.removeEventListener('change', turned));
    }
    afterNextRender(() => {
      const measure = () => { if (element.clientWidth) this.width.set(Math.min(WIDEST, element.clientWidth)); };
      measure();
      if (typeof ResizeObserver === 'undefined') return;
      const watch = new ResizeObserver(measure);
      watch.observe(element);
      destroyed.onDestroy(() => watch.disconnect());
    });
  }

  /** The seats' places round the table; null: the plain grid. */
  protected readonly table = computed(() => {
    const game = this.game();
    if (!game?.grid?.length || !game.built) return null;
    // A phone on its side is wide and low: four seats beside each other leave a middle with room for the buttons
    const table = roundTable(game.grid, game.built.columns, game.built.rows, game.players, this.low() ? 4 : 3);
    return table && this.seatWidth(table.across) >= LEAST ? table : null;
  });

  /** The seats are tapped, their buttons stand in the bar. */
  protected readonly small = computed(() => !!this.table() && (this.low() || this.seatWidth(this.table()!.across) < FOR_WORDS));

  protected readonly narrow = computed(() => !!this.table() && this.seatWidth(this.table()!.across) < NARROW);

  protected readonly barInside = computed(() => {
    const table = this.table();
    if (!table || !this.small()) return false;
    const seats = table.middle.columns / 2;
    return seats * this.seatWidth(table.across) + (seats - 1) * GAP >= FOR_BAR;
  });

  private seatWidth(across: number): number {
    return (this.width() - (across - 1) * GAP) / across;
  }

  /** The teams' names stand beside the seats' where all fit (about: letters times their width), else in a line of their own under them. */
  protected readonly teamsBeside = computed(() => {
    const table = this.table();
    if (!table) return true;
    const room = this.seatWidth(table.across) - 34, letter = this.small() ? 6.2 : 8.2;
    return this.seats().every(seat => !seat.team || seat.role.length * letter + seat.team.name.length * 6.6 <= room);
  });
  protected readonly teams = computed(() => [...new Map(this.seats().filter(seat => seat.team).map(seat => [seat.team!.name, seat.team!])).values()]);

  protected readonly widest = WIDEST;

  protected readonly places = computed(() => new Map((this.table()?.seats ?? []).map(s => [s.id, s])));

  protected readonly seats = computed<SeatCard[]>(() => {
    const game = this.game(), room = this.room();
    const bots = new Set(game?.botPlayerIds ?? []);
    const people = new Map((room?.participants ?? []).map(p => [p.userId, p]));
    const holders = new Map((game?.userAssignments ?? []).filter(a => a.playerId !== null).map(a => [a.playerId!, a]));
    const kept = new Map((room?.keptSeats ?? []).map(s => [s.playerId, s.name]));
    const teams = (game?.teams ?? []).filter(team => !team.solo && game!.players.some(p => p.teamId === team.id));
    return (game?.players ?? []).map(player => {
      const at = teams.findIndex(team => team.id === player.teamId);
      const team = at < 0 ? null : {name: teams[at].name, ...TEAM_LOOKS[at % TEAM_LOOKS.length]};
      const seat = {id: player.id, role: player.role ?? '', team, level: '', host: false, away: false};
      const holder = holders.get(player.id), person = holder && people.get(holder.userId);
      if (holder || player.id === this.mySeat()) {
        const me = player.id === this.mySeat();
        const card = {
          ...seat, who: me ? 'me' as const : 'person' as const, name: me ? 'You' : person?.userName ?? holder!.userName ?? 'Player',
          host: !!person?.isRoomOwner, away: person?.isConnected === false,
        };
        return {...card, acts: me && this.mayChoose() ? [{label: 'Leave seat', run: () => this.signalr.leaveSeat()}] : []};
      }
      const bot = bots.has(player.id), was = kept.get(player.id);
      const acts: SeatAct[] = [];
      if (this.mayChoose()) {
        acts.push({
          label: bot && !this.host() ? 'Take this seat' : 'Sit here', hint: bot ? 'The bot makes room for you' : '',
          run: () => this.signalr.sitAt(player.id),
        });
      }
      if (this.host()) {
        acts.push(bot ? {label: 'Remove', hint: 'Remove the bot', run: () => this.signalr.removeBot(player.id)} : {label: 'Add a bot', run: () => this.signalr.addBot(player.id)});
      }
      if (bot) return {...seat, who: 'bot' as const, name: 'Bot', level: room?.botLevels?.[player.id] ?? '', acts};
      return {...seat, who: was ? 'kept' as const : 'empty' as const, name: was ? `Kept for ${was}` : 'Empty', keptFor: was, acts};
    });
  });

  /** The tapped seat (small seats only): the bar has its buttons. */
  private tapped = signal<number | null>(null);
  protected readonly chosen = computed(() => this.small() ? this.seats().find(seat => seat.id === this.tapped() && seat.acts.length) ?? null : null);

  /** What the bar says while no seat is chosen. */
  protected readonly invites = computed(() => {
    const seats = this.seats();
    if (!seats.some(seat => seat.acts.length)) return '';
    if (this.host()) return seats.some(seat => seat.who === 'empty') ? 'Choose a seat to sit there or add a bot' : 'Choose a seat to change it';
    return this.mySeat() === null ? 'Choose your seat' : 'Choose a seat to move there';
  });

  protected tap(seat: SeatCard) {
    // One thing to do here, and it can be taken back: no second tap for it
    if (!this.host() && seat.who !== 'me') {
      this.tapped.set(null);
      seat.acts[0].run();
      return;
    }
    this.tapped.update(id => id === seat.id ? null : seat.id);
  }

  /** A button in the bar. The seat stays chosen for the host, who may want to undo it or go on with it. */
  protected act(act: SeatAct) {
    act.run();
    if (!this.host()) this.tapped.set(null);
  }

  /** The level of the bot in this seat, for the host to change (empty: no bot, or not the host's to change). */
  protected plays(seat: SeatCard): string {
    return this.host() && seat.who === 'bot' ? this.panel()?.bots.find(b => b.playerId === seat.id)?.level ?? '' : '';
  }

  protected setLevel(playerId: number, level: string) {
    this.signalr.setBotLevel(playerId, level);
  }

  /** What a screen reader says of a seat: "West, Gold: Bot, Medium". */
  protected said(seat: SeatCard): string {
    return `${seat.role}${seat.team ? `, ${seat.team.name}` : ''}: ${seat.name}${seat.level ? `, ${seat.level}` : ''}` +
      `${seat.host ? ', host' : ''}${seat.away ? ', reconnecting' : ''}`;
  }

  /** People in the room without a seat. */
  protected readonly watchers = computed(() => (this.room()?.participants ?? []).filter(p => !p.assignedPlayer));

  protected readonly free = computed(() => this.seats().filter(s => s.who === 'empty' || s.who === 'kept').length);
}
