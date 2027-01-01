import {
  ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, NgZone, signal, untracked, viewChild,
  ViewEncapsulation,
} from '@angular/core';
import {takeUntilDestroyed, toSignal} from '@angular/core/rxjs-interop';
import {MatDialog} from '@angular/material/dialog';
import {filter, firstValueFrom, take} from 'rxjs';
import {Router} from '@angular/router';
import {EndingComponent} from '../play-game/ending/ending.component';
import {Game} from '../play-game/namespace/classes/game';
import {HandedOutService} from '../shared/places/handed-out.service';
import {findPlace, placeName, placeOf, splitPlace} from '../shared/places/places';
import {AnimationClockService} from '../play-game/namespace/animation-clock.service';
import {CatalogService} from '../shared/services/catalog.service';
import {GameVariantsService} from '../shared/services/game-variants.service';
import {MissingNameService} from '../shared/services/missing-name.service';
import {SignalRService} from '../shared/services/signalr.service';
import {shake} from '../shared/card-moves/marks';
import {TablePanelsService, WIDGETS} from '../shared/services/table-panels.service';
import {ThemeService} from '../shared/services/theme.service';
import {Trail, Way} from './back';
import {ChapterCardsComponent} from './chapter-cards.component';
import {CHAPTERS, chapterAfter} from './chapters';
import {asOwn} from './chapters/own';
import {chapterOf, FROM_START, LESSONS} from './chapters/index';
import {buttonOf, HIS, MINE, SAM_PLAYS} from './chapters/high-card';
import {Chapter, Choice, Fill, Filling, GUESTS, ME, MIA, Mood, Remark, SAM, State, Step, Talk} from './chapter';
import {isFinished} from './finished';
import {comeFrom, handOut, partsOf} from './gifts';
import {Guard, Held} from './guard';
import {closeList, fillIn, isOpen, openList} from './hands';
import {LeaveDialogComponent} from '../_reusable-components/nav/leave-dialog.component';
import {COMMON, HOME, OWN} from './sam-says';
import {SamComponent} from './sam.component';
import {SamSoundComponent} from './sam-sound.component';
import {SamSoundService} from './sam-sound.service';
import {Course} from './course';
import {SamsTurn} from './sams-turn';
import {isOldGame, lookedAt, SentGame, sentNow} from './sent';
import {glow, Spotlight} from './spotlight';
import {SamStageComponent} from './stage.component';
import {goesOn, namesOf} from './kept';
import {newFrom} from './writing';
import {WritesDirective} from './writes.directive';
import {ProgressService} from './progress.service';
import {TutorialService} from './tutorial.service';
import {keepsTrying} from './keeps-trying';
import {mend} from './mend';
import type * as DoIt from './do-it';
import {alwaysNow, asCard, closedCard, deckAt, fieldsOf, givenAt, givenNow, hiding, inItsWay, inWords, isBroken, isHere, Look, readingTime, rightsOf, Shown, showsWay, tricked, walk, WayBack, WORD} from './walk';

/** How often the runner looks at the game and the page (ms). */
const TICK = 150;
/** Between a step that is done and the next one: a moment to see it. */
const REST = 700;
/** The words over a card of his that may not move stay this long. */
const REFUSED = 4500;
/** Sam is on his way into the room, or to his seat, for this long before he tries again. */
const COMES = 2000;
/** So long the runner waits at most for a table that is set up again. */
const SET_UP = 5000;

/**
 * v0.63: plays a chapter of the tutorial in the real builder and at the real table. It only looks: several times a second it
 * reads the game, the page and the table, asks walk.ts what to show, lights the place up and lets Sam speak: from his strip, or
 * in the middle when he explains something. What the player does goes through the app as always, and so does what Sam does.
 */
@Component({
  selector: 'app-tutorial',
  imports: [SamComponent, SamSoundComponent, SamStageComponent, WritesDirective, ChapterCardsComponent, EndingComponent],
  templateUrl: './tutorial.component.html',
  styleUrl: './tutorial.component.scss',
  encapsulation: ViewEncapsulation.None, // (the page makes room for Sam: dialogs end above him)
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TutorialComponent {
  private readonly room = inject(SignalRService);
  private readonly tutorial = inject(TutorialService);
  private readonly builder = inject(MissingNameService);
  private readonly panels = inject(TablePanelsService);
  private readonly theme = inject(ThemeService);
  private readonly dialogs = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly zone = inject(NgZone);
  private readonly destroy = inject(DestroyRef);
  private readonly handedOut = inject(HandedOutService);
  private readonly catalogs = inject(CatalogService);
  private readonly variants = inject(GameVariantsService);
  private readonly clock = inject(AnimationClockService);
  private readonly sounds = inject(SamSoundService);
  // (made here, so it looks on from the first chapter until the page is closed)
  private readonly tells = inject(ProgressService);

  protected readonly says = COMMON;
  protected readonly homeSays = HOME;
  protected readonly ownSays = OWN;

  private readonly game = toSignal(this.room.game$, {initialValue: null});

  // ---- What is shown
  protected readonly chapter = signal<Chapter | null>(null);
  protected readonly at = signal(0);
  protected readonly step = computed<Step | null>(() => this.chapter()?.steps[this.at()] ?? null);
  protected readonly shown = signal<Shown | null>(null);
  protected readonly words = signal('');
  protected readonly mood = signal<Mood>('smile');
  /** It is called out, or something is in the way: not written letter by letter. */
  protected readonly calls = signal(false);
  /** "Press Add Player". */
  protected readonly press = signal('');
  protected readonly filling = signal(false);
  /** Sam stands in the middle and tells this. */
  protected readonly talk = signal<readonly Talk[] | null>(null);
  protected readonly stageFrom = signal<DOMRect | null>(null);
  /** The player wants to stop: Sam asks. */
  protected readonly leaving = signal(false);
  /** The chapter is done: its card is shown. */
  protected readonly over = signal(false);
  protected readonly party = signal(false);
  protected readonly name = signal(this.room.playerName);

  protected readonly card = computed(() => CHAPTERS.find(c => c.key === this.chapter()?.key) ?? null);
  protected readonly heading = computed(() => COMMON.chapter.replace('{chapter}', '' + this.card()?.id).replace('{title}', this.card()?.title ?? ''));
  protected readonly progress = computed(() => 100 * this.at() / Math.max(1, this.chapter()?.steps.length ?? 1));
  protected readonly next = computed(() => chapterAfter(this.card()?.key));
  protected readonly finished = this.tutorial.finished;
  private readonly won = computed(() => CHAPTERS.filter(c => this.finished().has(c.key)).length);
  protected readonly doneWords = computed(() => HOME.done.replace('{chapter}', '' + this.card()?.id));
  protected readonly cardWords = computed(() => this.won() > 1 ? (this.won() < CHAPTERS.length ? HOME.cards : HOME.allCards).replace('{count}', '' + this.won()) : HOME.oneCard);
  protected readonly endWords = computed(() => this.chapter()?.end.replace('{name}', this.room.playerName || COMMON.friend) ?? '');

  private readonly endCard = viewChild<ElementRef<HTMLDialogElement>>('endCard');
  private readonly face = viewChild('face', {read: ElementRef});

  // ---- Where the runner is
  private readonly light = new Spotlight();
  private readonly marks = new Spotlight('new', ref => findPlace(ref) ?? partsOf(ref)[0] ?? null);
  private course = new Course({key: '', end: '', steps: [], parts: []});
  private turns = this.turnsOf(this.course);
  private before: State | null = null;
  private last: State | null = null;
  private doneSince = 0;
  private begunAt = 0;
  /** What was pressed last on the page itself: a list or a board that lies over it was opened from there. */
  private opener: Element | null = null;
  /** What the player pressed in this step. */
  private readonly pressed = new Set<string>();
  /** The game as it was when this step began: what it had is finished. */
  private base: string | null = null;
  /** Something was just done, and is looked at for a moment. */
  private resting = false;
  private askedTimes = 0;
  /** Handed out and not used yet: marked as new. */
  private readonly unused = new Set<string>();
  /** Something flies to its place. */
  private handing = false;
  /** Whose card the game kept where it was in this step, and the words over Sam's. */
  private readonly refused = new Set<number>();
  protected readonly refusal = signal<{ x: number, y: number, text: string } | null>(null);
  private refusedAt = 0;
  /** When Sam set out for the room. */
  private guestComing = 0;
  // What he says beside the step's own words: to a wrong answer (it stays until the next one), to a right one or about something
  // that just landed (until the player does something), when something else was pressed (as long as it takes to read), and
  // about what happened at the table (until something else is said)
  private joke: Choice | null = null;
  private answer: { say: string, mood?: Mood } | null = null;
  private nudge: { say: string, until: number } | null = null;
  private nudges = 0;
  private remark: { say: string, mood?: Mood } | null = null;
  /** The next one, when the cards have landed; and how often each was said. */
  private remarkNext: { say: string, mood?: Mood, from: number } | null = null;
  private readonly remarked = new Map<Remark, number>();
  /** When his words came, and when the player last did something: whatever comes by itself waits until they could be read. */
  private saidAt = 0;
  private actedAt = 0;
  /** What was heard in this step already. (A line that comes back is only read.) */
  private readonly spoken = new Set<string>();
  /** Words that would come next. (What the page shows only for a moment on its way isn't said.) */
  private coming = '';
  private guard?: Guard;
  private sent: SentGame | undefined;
  private good: string | undefined;
  /** ... and before he broke it on purpose. */
  private whole: string | undefined;
  /** The known cards this room was told of. */
  private deck = '';
  /** The way he came, for Back, and whether the step he is at is on it already. */
  private trail = new Trail({key: '', end: '', steps: [], parts: []});
  private noted = false;
  /** He came back to this step a moment ago. */
  private cameBack = false;
  /** What he pressed while Sam was busy: as soon as he isn't. */
  private later: (() => void) | null = null;
  /** The table is set up again: nothing is looked at before it is as it should be. */
  private setsUp: { ready: (now: State) => boolean, until: number } | null = null;
  /** After a reload the room's game comes back first; a chapter that begins starts without guests. */
  private settled = false;
  private begins = false;
  /** The card that was opened last. */
  private unfolded: HTMLElement | null = null;
  private unfoldedAt = 0;
  private settling = 0;
  /** The page of the step is open. */
  protected readonly here = signal(false);
  /** "Do it for me" (do-it.ts): only on a page that is served to try the chapters out. The page that is built never says so. */
  private readonly tries = signal<typeof DoIt | null>(null);
  /** (Once is enough: the step goes on in a moment.) */
  private readonly did = signal(false);
  private timer?: ReturnType<typeof setInterval>;

  constructor() {
    const {destroy} = this;
    document.documentElement.classList.add('with-sam');
    if (document.querySelector('meta[name="cge-try"][content="sam"]')) void keepsTrying(() => import('./do-it')).then(it => this.tries.set(it), () => {});
    this.room.gameSent$.pipe(takeUntilDestroyed(destroy)).subscribe(() => {
      this.sent = sentNow(this.room.createGameForm.value, this.variants.editing());
    });
    effect(() => {
      this.tutorial.begun();
      untracked(() => this.begin());
    });
    effect(() => {
      const card = this.endCard()?.nativeElement;
      if (!card || !this.over() || card.open) return;
      card.showModal();
      this.party.set(true); // (the confetti measures the room it has, so the card is open first)
    });
    effect(() => {
      if (this.leaving()) untracked(() => this.sounds.say(this.wordsNow(), 'sad'));
    });
    this.zone.runOutsideAngular(() => {
      this.timer = setInterval(() => this.tick(), TICK);
      this.guard = new Guard(() => this.whatWorks(), () => this.onAct(), why => this.zone.run(() => this.holdBack(why)));
      document.addEventListener('click', this.onPress, true);
    });
    destroy.onDestroy(() => {
      clearInterval(this.timer);
      this.guard?.stop();
      document.removeEventListener('click', this.onPress, true);
      this.light.clear();
      this.marks.clear();
      document.documentElement.classList.remove('with-sam');
    });
  }

  /** A chapter begins, or goes on after a reload. */
  private begin() {
    const kept = this.tutorial.lesson(), chapter = chapterOf(kept?.chapter), lesson = kept && chapter && goesOn(chapter, kept);
    this.chapter.set(null);
    this.over.set(false);
    this.leaving.set(false);
    this.talk.set(null);
    this.light.clear();
    this.marks.clear();
    this.unused.clear();
    this.deck = '';
    this.words.set('');
    this.askingPart.set(null);
    if (!chapter) return;
    if (!lesson) return this.beginAnew(chapter);
    this.course = new Course(chapter);
    if (lesson.anew) this.course.saysFirst({say: COMMON.anew, mood: 'laugh'});
    this.turns = this.turnsOf(this.course);
    this.course.at = Math.min(lesson.at, chapter.steps.length - 1); // (he doesn't come there from the step before)
    this.trail = Trail.of(chapter, lesson.trail);
    this.setsUp = null;
    this.later = null;
    [this.sent, this.good, this.whole, this.last] = [lesson.sent, lesson.good, lesson.whole, null];
    [this.settled, this.begins] = [!lesson.good, !lesson.good && !chapter.own];
    this.chapter.set(chapter);
    this.goTo(this.course.at, !!lesson.answered, lesson.base);
    this.course.most = Math.max(this.course.at, lesson.most ?? 0);
    this.noted = this.trail.has(this.course.at);
  }

  /** The chapter isn't what it was when he left it. (First the room has to be there again.) */
  private beginAnew(chapter: Chapter) {
    this.room.userInfo$.pipe(filter(it => !!it?.roomId), take(1), takeUntilDestroyed(this.destroy)).subscribe(() => this.tutorial.start(chapter.key, true).catch(() => this.goHome()));
  }

  private goTo(at: number, answered = false, base: string | null = null) {
    // (what he left behind on another page isn't new any more)
    if (!this.chapter()!.steps[at].arranges) this.panels.arranging.set(false);
    if (this.chapter()!.steps[at].on !== this.step()?.on) for (const ref of this.unused) if (!ref.startsWith('menu:')) this.unused.delete(ref);
    this.course.goTo(at, answered);
    this.did.set(false);
    this.here.set(false); // (until the next look)
    // (his last words may still stand there: their buttons are none of this step)
    this.shown.update(shown => shown && {...shown, next: null, fill: null, choices: [], asksLink: false, ideas: false, back: null});
    this.arrive(at, base);
  }

  /** The step begins. */
  private arrive(at: number, base: string | null = null) {
    this.at.set(at);
    this.before = null;
    this.base = base;
    this.doneSince = 0;
    for (const turn of this.turns) turn.begins();
    this.resting = this.noted = this.cameBack = false;
    this.refused.clear();
    this.joke = this.answer = this.remark = this.remarkNext = null;
    this.remarked.clear();
    this.pressed.clear();
    this.spoken.clear();
    this.begunAt = performance.now();
    // (whatever the steps before had to hand out is there, also when one was done before he came to it)
    if (!this.chapter()!.own) this.handedOut.set(new Set([...this.handedOut.given() ?? [], ...givenAt(LESSONS, this.chapter()!.key, at, FROM_START)]));
    this.keep();
  }

  private keep() {
    const lesson = this.tutorial.lesson();
    if (lesson) this.tutorial.keep({
      chapter: lesson.chapter, at: this.at(), steps: namesOf(this.chapter()!), most: this.course.most, base: this.base ?? undefined, answered: this.course.answered, good: this.good, whole: this.whole, sent: this.sent,
      trail: this.trail.kept(),
    });
  }

  // ---- Looking

  private json = () => this.room.inBuilder();

  private readonly look: Look = ref => {
    const element = findPlace(ref);
    if (!element) return null;
    return {
      pressed: (element.closest('[aria-pressed]') ?? element).getAttribute('aria-pressed') === 'true',
      disabled: element.matches(':disabled, [aria-disabled="true"]'),
      name: placeName(ref, element),
      open: isOpen(element, this.opener),
    };
  };

  private read(): State {
    const game = this.room.createGameForm.value, variant = this.variants.editing(), host = this.builder.host, table = this.game() as Game | null;
    const edited = !!host?.pageHasEdits();
    const cell = (id: number) => table?.grid?.find(c => c.id === id);
    const me = this.room.connectionId, guest = (player: number) => {
      const who = this.guest(player);
      return who ? {seat: who.playerId} : null;
    };
    this.sent &&= lookedAt(this.sent, game, variant);
    // (the words stand over his card only for a moment)
    if (document.querySelector('app-play-game .refusal')) this.refused.add(ME);
    if (this.refusal() && (host || performance.now() - this.refusedAt > REFUSED)) this.refusal.set(null);
    return {
      player: this.room.playerName,
      page: host ? host.section() : this.router.url.startsWith('/play') ? 'table' : '',
      game, edited, draft: edited ? {...host!.game(), variants: game.variants, variantsLabel: game.variantsLabel, baseName: game.baseName} : game, variant,
      theme: this.theme.current.theme.name,
      dialog: this.dialogs.openDialogs.length > 0,
      pressed: ref => this.pressed.has(ref),
      table: {
        old: isOldGame(this.sent, game),
        started: !!table?.started,
        variant: this.variants.awaited ?? table?.variantId ?? '',
        ended: !!table?.ended && !this.clock.moving(),
        busy: this.clock.moving() || !!(table?.ended || table?.goesOn || table?.paused),
        game: table?.gameNumber ?? 0,
        seat: table?.userAssignments?.find(a => a.userId === me)?.playerId ?? null,
        sam: guest(SAM), mia: guest(MIA),
        won: table?.won?.playerIds ?? [],
        cards: id => cell(id)?.count ?? 0,
        top: id => {
          const card = cell(id)?.topCard;
          return card && cell(id)?.count ? {name: card.name, faceUp: card.isFaceUp} : null;
        },
        lay: () => JSON.stringify([table?.ended, table?.grid?.map(c => c.count), table?.variables?.map(v => v.display)]),
        picked: id => !!document.querySelector(`app-play-game [data-cell-id="${id}"] :is(.picked, .dragged)`),
        value: (name, player) => Number(table?.variables?.find(v => v.name.toLowerCase() === name.toLowerCase() && (player === undefined || v.ownerId === player))?.display) || 0,
        shown: title => {
          const id = WIDGETS.find(w => w.title === title)?.id;
          return !!id && !!this.panels.widget(id).shown;
        },
        arranging: this.panels.arranging(),
        clock: !!table?.clocks?.length,
        refused: player => this.refused.has(player),
      },
    };
  }

  /** The builder shows the variant that was picked at the table, as it does by itself when he goes back there: what the steps look at is what is played. */
  private follows({page, variant, table}: State): boolean {
    const goes = page === 'table' && !table.old && table.variant !== variant && this.followed !== table.variant;
    if (goes) void this.room.openVariant(table.variant);
    this.followed = page === 'table' && !table.old && table.variant !== variant ? table.variant : null;
    return goes;
  }
  private followed: string | null = null;

  private tick() {
    const chapter = this.chapter();
    // (while Sam asks about a part, all waits for the answer)
    if (!chapter || this.over() || this.filling() || this.talk() || this.handing || this.askingPart() !== null || !this.room.userInfo?.roomId || this.variants.busy()) return;
    if (!this.settled) return this.settle();
    if (this.begins) {
      this.begins = false;
      this.room.sendGuestsAway();
    }
    const {own} = chapter, json = own ? '' : this.json();
    const now = this.read();
    if (!now.page) return;
    if (this.setsUp && !this.setsUp.ready(now) && performance.now() < this.setsUp.until) return;
    this.setsUp = null;
    if (this.later) return this.zone.run(() => this.waited());
    if (!own && this.follows(now)) return;

    // Done steps are left behind, also several at once
    for (let turns = 0; turns < chapter.steps.length; turns++) {
      const back = this.course.toRedo(now);
      if (back !== null) this.goTo(back);
      const step = chapter.steps[this.at()];
      const fresh = !this.before;
      this.before ??= now;
      this.course.recheck(now);
      // (a new game begins while he still looks at the one that was over: that step was done)
      const goesOn = this.resting && !!this.last?.table.ended && now.table.game !== this.last.table.game;
      if (!goesOn && !this.course.isDone(now, this.before)) {
        this.doneSince = 0;
        break;
      }
      // (nothing of this step could be taken back: Back leads to the one before it)
      const further = this.cameBack ? this.trail.before(this.at(), now) : null;
      if (further) return this.zone.run(() => this.goBackTo(further));
      this.doneSince ||= performance.now();
      const mended = this.course.mendedLine(now, this.before);
      if (mended) this.reply(mended, 'wow');
      if ((!fresh || mended) && this.answer) {
        // (what he answers waits for a click)
        this.light.show([], true);
        this.press.set('');
        this.shown.update(shown => shown && {...shown, lit: [], next: COMMON.next, fill: null, choices: [], task: null, asksLink: false, ideas: false, back: null});
        this.here.set(false);
        this.last = now;
        return;
      }
      if (!fresh && !goesOn && (this.isUnread() || step.done && performance.now() - this.doneSince < (step.rest ?? REST))) {
        // (Sam's buttons are done with, so a second click can't do the same again)
        this.resting = true;
        if (now.table.ended) this.knowDeck(this.at() + 1); // (so the next game is the one of the next step)
        this.light.show([], true);
        this.press.set('');
        this.shown.update(shown => shown && {...shown, lit: [], next: null, fill: null, choices: [], asksLink: false, ideas: false, back: null});
        this.here.set(false);
        this.last = now;
        return;
      }
      if (this.at() + 1 >= chapter.steps.length) return this.finish();
      this.goTo(this.at() + 1);
    }

    this.knowDeck(this.at());
    this.resting = this.cameBack = false;
    const step = chapter.steps[this.at()], before = this.before!;
    // (on a second way through, all that was made since is there)
    const broken = !own && isBroken(LESSONS, chapter, this.course.most, now, this.whole && JSON.parse(this.whole));
    if (!own && !broken && !this.noted && !this.course.again) {
      this.trail.comes(this.at(), now, json, this.whole);
      this.noted = true;
      this.keep();
    }
    const here = isHere(step, now);
    if (!own && here && this.noted && !broken && this.trail.arrives(this.at(), now, json)) this.keep();
    const game = tricked(step, now, before, {broken, again: this.course.again});
    if (game) {
      if (step.trick!.until) this.whole = json;
      this.base = this.before = null; // (the step begins with it)
      return this.zone.run(() => this.room.putInBuilder({...game, openWay: this.variants.openWay()}));
    }
    // (in a variant it is that one that has finished things; what Sam broke isn't)
    if (!own && !this.base && inItsWay(step, now)) {
      this.base = this.whole && hiding(chapter, this.at()) ? this.whole : json;
      this.keep();
    }
    if (!own && !broken && json !== this.good && (!this.good || showsWay(step, now))) {
      this.good = json;
      this.keep();
    }
    // (nobody puts his own game back, but a tab that is loaded again must not lose it)
    if (own && now.game !== this.last?.game) {
      this.good = this.json();
      this.keep();
    }
    this.course.look(now);
    const talk = here && !broken ? this.course.talk() : null;
    if (this.last) for (const remark of step.remarks ?? []) {
      if (!remark.when(now, this.last)) continue;
      const times = this.remarked.get(remark) ?? 0;
      if (remark.once && times >= remark.say.length) continue;
      this.remarked.set(remark, times + 1);
      this.remarkNext = {say: inWords(remark.say[times % remark.say.length], now, {mine: MINE, his: HIS}), mood: remark.mood, from: performance.now() + (remark.after ?? 0)};
    }
    if (this.remarkNext && performance.now() >= this.remarkNext.from) [this.remark, this.remarkNext] = [this.remarkNext, null];
    if (now.table.ended) this.remark = this.remarkNext = null; // (the end of a game has words of its own)
    this.last = now;
    const shown = this.covered(walk(step, now, before, this.look, {...this.course.along(), broken}));
    if (!this.maySay(this.sayingOf(shown, now).say, !!talk)) return;
    // What he hands out is there before it lights up; the fields of a page after he said what the page is for
    const gifts = broken ? [] : givenNow(step, now).filter(ref => !this.handedOut.has(ref) && (!talk || ref.startsWith('menu:')));
    if (gifts.length) {
      this.show({...shown, lit: []}, now);
      return void this.give(gifts);
    }
    if (talk) return this.stand(talk);
    const later = here && !broken ? step.later?.find(it => it.gives.some(ref => !this.handedOut.has(ref)) && it.when(now, before)) : null;
    if (later) return void this.give(later.gives).then(() => this.reply(later.say, 'laugh'));
    this.show(shown, now);
    for (const turn of this.turns) this.takesTurn(turn, now);
    this.comesIn(now);
    this.unused.delete('menu:' + now.page); // (he has been there)
    this.marks.show([...this.unused].filter(ref => !shown.lit.includes(ref)), false);
  }

  /** The room hears which cards lie on the deck in this step. */
  private knowDeck(at: number) {
    if (this.chapter()!.own) return;
    const deck = deckAt(this.chapter()!, at);
    if (this.deck === JSON.stringify(deck)) return;
    this.deck = JSON.stringify(deck);
    this.room.knowCards(deck);
  }

  // ---- What he said stays until it can have been read

  /** Nobody can have read it yet, and the player did nothing since it came. */
  private isUnread(): boolean {
    return this.actedAt < this.saidAt && performance.now() - this.saidAt < readingTime(this.words());
  }

  /** These words can come now. */
  private maySay(words: string, talks: boolean): boolean {
    if (!talks && words === this.words()) {
      this.coming = '';
      return true;
    }
    if (this.isUnread()) return false;
    const seen = !this.words() || this.coming === words;
    this.coming = words;
    return talks || seen;
  }

  private say(words: string, mood: Mood, calls = false) {
    if (words !== this.words()) {
      this.calls.set(calls);
      this.saidAt = performance.now();
      const from = newFrom(words, this.words());
      if ((!words || from < words.length) && !this.spoken.has(words)) this.sounds.say(words.slice(from), mood);
      this.spoken.add(words);
    }
    this.words.set(words);
    this.mood.set(mood);
  }

  /** Said at once, and it stays until the player does something. */
  private reply(say: string, mood: Mood) {
    this.answer = {say, mood};
    this.say(say, mood);
  }

  /** What he says now: the step's words, or something in between. */
  private sayingOf(shown: Shown, now: State): { say: string, mood: Mood } {
    const nudge = this.nudge && performance.now() < this.nudge.until ? {say: this.nudge.say, mood: 'wow' as const} : null;
    const said = nudge ?? (shown.back ? null : this.answer ?? (shown.lit.includes('builder.apply') ? null : this.joke ?? this.remark));
    return {say: inWords(said?.say ?? shown.say, now, {mine: MINE, his: HIS}), mood: said?.mood ?? shown.mood};
  }

  // ---- Only what the step needs works

  private whatWorks() {
    const step = this.step(), shown = this.shown();
    if (!step || this.over() || this.talk() || this.chapter()!.own) return null;
    const now = this.last && shown && !this.leaving() && !this.handing && !this.setsUp && !this.filling() && !this.variants.busy() ? this.read() : null;
    const base = this.base ? JSON.parse(this.base) : {}, always = now ? alwaysNow(now) : [];
    return {
      rights: !now ? null : !this.resting ? rightsOf(step, now, this.before ?? now, this.look, this.course.along(), shown!) : always.length ? {places: always, page: false} : null,
      heldThing: (thing: string, adds: boolean): Held | null => !now ? null : step.handsOff?.thing(now) === thing ? 'off' : isFinished(thing, base, now.draft, step.task?.goesOn, adds) ? 'finished' : null,
      // (a cell that was switched off is nobody's yet)
      cellHeld: (cell: number): Held | null => ['Who sees it', 'Card layout'].some(tool => this.look('board.tool:' + tool)?.pressed) && base.grid?.[cell]?.visibility > 0 && !base.grid[cell].unused && !step.task?.cells?.includes(cell) ? 'finished'
        : this.look('board.tool:Not used')?.pressed && cell === Number(base.startingPosition) ? 'deck' : null,
      draws: !this.look('board.tool:Pick')?.pressed,
      hisButton: 'table.button:' + (buttonOf(this.room.createGameForm.value, SAM)?.name ?? SAM_PLAYS),
    };
  }

  /** The player did something that works. */
  private onAct() {
    this.actedAt = performance.now();
    this.answer = this.nudge = null;
  }

  /** Never a dead click: Sam shakes his head, says what comes first, and that lights up once more. */
  private holdBack(why: Held) {
    if (!this.theme.still) this.face()?.nativeElement.animate([0, -9, 8, -6, 5, 0].map(turn => ({transform: `rotate(${turn}deg)`})), {duration: 460});
    const shown = this.shown();
    if (why === 'moment' || this.resting || !shown) return;
    const says = COMMON.notNow, turn = (lines: readonly string[]) => lines[this.nudges++ % lines.length];
    const first = this.step()?.first ?? shown.called ?? [...new Set(shown.lit.map(ref => placeName(ref)))].filter(Boolean).slice(0, 1).join();
    const say = why === 'button' ? says.button : why === 'chair' ? says.chair : why === 'her-chair' ? says.herChair : why === 'deck' ? says.deck : why === 'finished' ? turn(says.finished) : why === 'off' ? this.step()!.handsOff!.say
      : shown.back ? shown.say : shown.choices.length ? says.question : shown.next && !(shown.toPress && shown.lit.length) || shown.fill ? turn(says.talking)
        : shown.task && !shown.lit.length ? turn(says.list) : !shown.toPress ? says.myTurn : first ? says.first.replace('{first}', first) : says.light;
    this.nudge = {say, until: performance.now() + readingTime(say)};
    this.spoken.delete(say);
    this.say(say, 'wow', true);
    this.light.again();
    if (!shown.lit.length || !shown.toPress) document.querySelectorAll('.sam-strip .sam-btn:is(.main, .check)').forEach(glow);
  }

  // ---- Sam in the middle, and what he hands out

  private stand(talk: readonly Talk[]) {
    this.light.show([], false);
    this.marks.show([], false);
    this.zone.run(() => {
      this.stageFrom.set(this.face()?.nativeElement.getBoundingClientRect() ?? null);
      this.canBack.set(!!this.trail.before(this.at(), this.last!));
      this.talksFromEnd.set(this.course.fromEnd);
      this.talk.set(talk);
    });
  }

  /** `back`: he went back from the first page, to the step before this one. */
  protected sitDown(from: DOMRect, back = false) {
    if (this.step()?.asksName && this.name().trim()) this.room.rename(this.name().trim());
    if (!back) this.course.wasHeard();
    this.talk.set(null);
    this.words.set(''); // (what he said before he stood up is long read)
    comeFrom(this.face()!.nativeElement, from, this.theme.still);
    if (back) this.goBack(true);
  }

  private async give(refs: readonly string[]) {
    this.handing = true;
    // (a word has no place at all, and a piece none before its list is open: it flies to where rules are made)
    const things = refs.filter(ref => !ref.startsWith(WORD)), places = [...new Set(things.map(ref => ref.startsWith('piece:') ? 'rules.add' : ref))];
    if (!this.theme.still) this.handedOut.hideUntil(places.filter(ref => !this.handedOut.has(ref)));
    this.zone.run(() => this.handedOut.set(new Set([...this.handedOut.given() ?? [], ...refs])));
    const landed = (ref: string) => {
      this.handedOut.landed(ref);
      this.sounds.happens('plop');
    };
    try {
      if (places.length) await handOut(this.face()?.nativeElement ?? null, places, () => this.sounds.happens('sparkle'), landed, this.theme.still);
    } finally {
      this.handedOut.hideUntil([]);
      this.handing = false;
      for (const ref of things) {
        const mark = ref.startsWith('piece:') ? 'list.option:' + this.displayOf(ref.slice(6)) : partsOf(ref).length ? ref : null;
        if (mark) this.unused.add(mark);
      }
    }
  }

  /** What a list calls a piece: "moveCard" is Move Cards, "moveCard.toPosition" its To Position, "moveCard.visibleTo" its Visible to (several settings in one). */
  private displayOf(key: string): string {
    const [piece, setting] = key.split('.'), catalog = this.catalogs.latest;
    const element = [...catalog?.triggers ?? [], ...catalog?.actions ?? []].find(it => it.key === piece);
    return (setting ? [...element?.parameters ?? [], ...element?.oneFields ?? []].find(it => it.key === setting)?.display : element?.display) ?? '';
  }

  private readonly onPress = (event: Event) => {
    if (event.target instanceof Element && !event.target.closest('.cdk-overlay-container')) this.opener = event.target;
    const hit = (ref: string) => partsOf(ref).some(part => part.contains(event.target as Node));
    for (const ref of this.shown()?.lit ?? []) if (hit(ref)) this.pressed.add(ref);
    for (const ref of this.unused) if (hit(ref)) this.unused.delete(ref);
  };

  /** After a reload: what the room gives back of the game may be older than what we had. */
  private settle() {
    this.settling ||= performance.now();
    if (performance.now() - this.settling < 900) return;
    const good = JSON.parse(this.good!), {openWay, ...game} = good, way = openWay?.id ?? '';
    const wasSent = !!this.sent && !isOldGame(lookedAt(this.sent, game, way), game);
    this.zone.run(() => this.room.putInBuilder(good));
    this.good = this.json();
    if (wasSent) this.sent = sentNow(this.room.createGameForm.value, way);
    this.settling = 0;
    this.settled = true;
  }

  /** Something lies on the lit place: Sam puts it away. */
  private covered(shown: Shown): Shown {
    if (!this.light.covered || shown.lit.join() !== this.shown()?.lit.join()) return shown;
    if (openList()) return {...shown, say: COMMON.listOpen, mood: 'think', back: {kind: 'dialog', label: COMMON.closeList}};
    return this.dialogs.openDialogs.length ? {...shown, say: COMMON.covered, mood: 'think', back: {kind: 'dialog', label: COMMON.takeBack}} : shown;
  }

  private show(shown: Shown, now: State) {
    // A menu left open by the step before is put away; a dialog in front of the place is the player's own
    const inMenu = shown.lit.some(ref => findPlace(ref)?.closest('.cdk-overlay-pane'));
    if (!inMenu && performance.now() - this.begunAt < 1200) document.querySelector<HTMLElement>('.cdk-overlay-transparent-backdrop')?.click();
    if (shown.lit.length && !shown.toPress && !this.look(shown.lit[0])) this.unfold(shown.lit[0]);
    this.light.show(shown.lit, shown.toPress);
    const press = shown.toPress && shown.back?.kind !== 'dialog' ? shown.called ?? [...new Set(shown.lit.map(ref => placeName(ref)))].filter(Boolean).join(', ') : '';
    const {say, mood} = this.sayingOf(shown, now);
    const between = !!this.nudge && performance.now() < this.nudge.until || shown.back?.kind === 'dialog';
    if (shown.caught && say !== this.words() && !this.spoken.has(say)) this.sounds.happens('caught');
    this.say(say, mood, between || !!shown.caught);
    this.press.set(press);
    this.canBack.set(this.course.turnsBack(now) || !!this.trail.before(this.at(), now));
    this.made.set(!this.course.again && !!this.trail.made(this.at()));
    this.here.set(isHere(this.step()!, now));
    if (JSON.stringify(shown) !== JSON.stringify(this.shown())) this.shown.set(shown);
    if (shown.toPress) return;
    // (what he speaks of is known now)
    for (const ref of shown.lit) {
      this.unused.delete(splitPlace(ref).id);
      const place = findPlace(ref);
      for (const around of this.unused) if (place && partsOf(around).some(part => part.contains(place))) this.unused.delete(around);
    }
  }

  /**
   * The card in which the place stands is closed: it opens by itself when Sam only speaks of something in it, or writes there. (Nobody said
   * in which card: the last one.) What the player has to press he opens himself: there the card is lit first (walk.ts).
   */
  private unfold(ref: string) {
    const kind = placeOf(ref)?.card, card = kind && !splitPlace(ref).which ? partsOf(kind).at(-1) : findPlace(closedCard(ref, this.look) ?? '');
    if (!card || isOpen(card, null) || performance.now() - this.unfoldedAt < 1500 && card === this.unfolded) return;
    [this.unfolded, this.unfoldedAt] = [card, performance.now()];
    this.zone.run(() => card.click());
  }

  // ---- The table: Sam plays when it is his turn, and so does Mia

  private turnsOf(course: Course) { return GUESTS.map(({player}) => new SamsTurn(course, player)); }

  /** Who the app plays there, by the name they came in with. */
  private guest(player: number) {
    const name = GUESTS.find(guest => guest.player === player)!.name;
    return this.game()?.userAssignments?.find(a => a.byApp && a.userName === name);
  }

  private takesTurn(turn: SamsTurn, now: State) {
    const play = turn.takes(now, performance.now()), {player} = turn;
    if (!play) return;
    const at = this.at(), move = 'move' in play ? play.move : null, here = () => at === this.at();
    const fails = () => { if (here()) turn.failed(this.read()); };
    this.zone.run(() => 'button' in play ? this.room.haveGuestDo(player, play.button) : this.room.haveGuestMove(player, play.move.from, play.move.to, play.move.card ? asCard(play.move.card) : null)).then(did => {
      if (!did && move && here()) {
        this.refused.add(player);
        this.shakesHead(move.from, move.refused);
      }
      if (!did) fails();
      else if (here()) turn.worked(performance.now());
    }, fails);
  }

  /** The card he wanted to move by hand stays and shakes, with the words of the game over it, as the player's own do. */
  private shakesHead(cell: number, text?: string) {
    const cards = document.querySelectorAll<HTMLElement>(`app-play-game [data-cell-id="${cell}"] .placed`), card = cards[Math.floor(cards.length / 2)];
    if (!card) return;
    if (!this.theme.still) shake(card, Math.max(4, card.offsetWidth * .07));
    if (!text) return;
    const box = card.getBoundingClientRect();
    this.refusedAt = performance.now();
    this.refusal.set({x: box.left + box.width / 2, y: Math.max(48, box.top - 6), text});
  }

  /** Sam still has the link of an earlier chapter: he comes in and sits down by himself, before the game starts (or when his chair is lost). So does Mia, who comes with him. */
  private comesIn(now: State) {
    const player = this.course.comes(now);
    if (player === null || performance.now() - this.guestComing < COMES) return;
    this.guestComing = performance.now();
    const guest = this.guest(player);
    this.zone.run(() => guest ? this.room.assignPlayerToUser(guest.userId, player) : this.room.letGuestIn(GUESTS.find(it => it.player === player)!.name));
    if (!guest) this.guestComing -= COMES - 500; // (the seat as soon as somebody is in)
  }

  // ---- What the player presses at Sam

  protected pressNext() {
    if (!this.shown()?.next) return;
    this.shown.update(shown => shown && {...shown, next: null}); // (pressed once is enough, the second click would leave out a step)
    const chapter = this.chapter()!, step = this.step()!, {course} = this;
    if (!course.helpless && course.told < (step.tells?.length ?? 0)) course.tellNext();
    else if (this.at() + 1 >= chapter.steps.length) this.finish();
    else this.goTo(this.at() + 1);
  }

  /** "Check my work" and "Give me a hint". */
  protected askSam(how: 'check' | 'hint') {
    const task = this.step()?.task;
    if (!task) return;
    const [first] = task.check(this.read());
    const {asked} = this.course, again = how === 'hint' && asked?.how === 'hint' && asked.key === first?.key;
    this.course.asked = {how, key: first?.key ?? '', times: this.askedTimes++, again};
    if (how === 'check') this.sounds.happens(first ? 'wrong' : 'right');
    if (how === 'hint' || first) return;
    this.course.answered = true;
    this.course.asked = null;
    this.keep();
  }

  /** Something he could try in his own game. */
  protected giveIdea() {
    const idea = this.course.nextIdea(this.read());
    if (!idea) return;
    this.joke = this.answer = this.remark = this.remarkNext = null;
    this.pressed.delete(idea.at);
  }

  protected async choose(choice: Choice) {
    this.joke = choice.right || choice.to ? null : choice;
    if (this.joke) return;
    this.shown.update(shown => shown && {...shown, choices: []}); // (answered once is enough)
    const step = this.step()!, now = this.read();
    if (choice.say) this.reply(choice.say, choice.mood ?? 'laugh');
    if (step.task) return this.write(step.task.name!.fields(now));
    const to = this.course.answer(choice);
    if (to !== null) return this.goTo(to);
    if (choice.starts) {
      const ours = await this.tutorial.readyWay(choice.starts.chapter, choice.starts.variant).catch(() => null);
      if (ours && step === this.step()) this.room.putInBuilder(asOwn(ours));
    }
    this.keep();
    if (step.fill && (!step.fill.when || step.fill.when(now, now))) await this.fillsIn(step.fill);
  }

  protected async fillsIn(fill: Fill) {
    if (fill.makes) {
      const game = structuredClone(this.read().draft);
      fill.makes(game);
      return this.room.putInBuilder({...game, openWay: this.variants.openWay()});
    }
    await this.write(fieldsOf(fill, this.read()));
  }

  protected async write(fields: readonly Filling[]) {
    if (this.filling()) return;
    this.filling.set(true);
    this.light.show([], true);
    const [first] = fields, box = first && ('type' in first ? first.type : first.pick);
    if (box && !this.look(box)) this.unfold(box);
    try {
      await fillIn(fields, this.theme.still);
    } finally {
      this.filling.set(false);
    }
  }

  /** (Not while something else is on the strip, or in its way.) */
  protected readonly canDoIt = computed(() => {
    const step = this.step(), shown = this.shown();
    return this.here() && !this.did() && !this.made() && !!step && !!shown && !shown.back && !this.filling() && !this.aside() && `${this.chapter()!.key}/${step.id}` in (this.tries()?.WORK ?? {});
  });

  /** The step is done as Sam would call it right, name and Apply included, and the chapter goes on. */
  protected async doIt() {
    this.did.set(true);
    const step = this.step()!, chapter = this.chapter()!, ours = await this.tutorial.readyWay(this.card()!.id, step.in).catch(() => null), now = this.read();
    if (step !== this.step()) return;
    if (!ours) return this.did.set(false); // (it didn't come: the button is there again)
    if (!isHere(step, now)) return this.did.set(false);
    this.joke = this.answer = null;
    // (a blank variable is not in the game before its Apply)
    if (step.unapplied) {
      const place = partsOf(typeof step.light![0].at === 'string' ? step.light![0].at : '').at(-1), button = place?.querySelector('button') ?? place;
      button?.dispatchEvent(new Event('pointerdown', {bubbles: true})); // (a page counts what changes on it from the moment somebody is there)
      return void button?.click();
    }
    closeList();
    this.room.putInBuilder({...this.tries()!.doIt(chapter.key, step, now.draft, ours), openWay: this.variants.openWay()});
    if (step.opens) void this.room.openVariant(step.opens);
    this.course.answered = true;
    this.course.asked = null;
    this.keep();
  }

  /** Sam gets the invite link: he comes in as a guest, if it leads to this room. */
  protected async giveLink(box: HTMLInputElement, link = box.value) {
    const id = this.room.userInfo?.roomId;
    box.value = link;
    if (!id || !link.trim()) return;
    if (!link.includes(id)) return void (this.joke = {label: '', say: COMMON.wrongLink, mood: 'wow'});
    this.joke = null;
    if (!this.guest(SAM)) this.room.letGuestIn(GUESTS[0].name);
  }

  protected get still() { return this.theme.still; }
  protected readonly inTalk = (text: string) => text.replaceAll('{name}', this.room.playerName || COMMON.friend);
  protected link = () => `${location.origin}/join/${this.room.userInfo?.roomId}`;

  protected takeBack(back: WayBack) {
    if (back.kind === 'game') this.putBack();
    else if (openList()) closeList();
    else this.dialogs.closeAll();
  }

  /** What the steps before this one made is there again, all else stays as he has it; and if this step's work is right now, it goes on. */
  private putBack() {
    const {openWay: wasOpen, ...good} = JSON.parse(this.good!), {openWay, ...game} = JSON.parse(this.json()), now = this.read(), whole = this.whole && JSON.parse(this.whole);
    const withGame = (it: any): State => ({...now, game: it, draft: it, edited: false});
    // (of a variant that isn't open any more nobody knows what is missing)
    const mended = wasOpen?.id === openWay?.id ? mend(good, game, it => !isBroken(LESSONS, this.chapter()!, this.course.most, withGame(it), whole)) : null;
    this.room.putInBuilder(mended ? {...mended, openWay} : {...good, openWay: wasOpen});
    if (!mended || !this.course.looksAgain(withGame(mended))) return;
    this.sounds.happens('right');
    this.keep();
  }

  // ---- Back: a step back, or to the beginning of a part

  protected readonly canBack = signal(false);
  protected readonly talksFromEnd = signal(false);
  /** What he had made in this step before he went back is still there. */
  protected readonly made = signal(false);
  /** The part he may want to do again: Sam asks. */
  protected readonly askingPart = signal<number | null>(null);
  private readonly partAsk = (part: number) => COMMON.partAsk.replace('{part}', this.chapter()?.parts[part]?.name ?? '');
  /** Something else than the step is on the strip: he wants to leave, or is asked about a part. */
  protected readonly aside = computed(() => this.leaving() || this.askingPart() !== null);
  protected readonly wordsNow = computed(() => {
    const part = this.askingPart();
    return this.leaving() ? this.chapter()?.own ? OWN.leaving : COMMON.leaving : part !== null ? this.partAsk(part) : this.words();
  });
  protected readonly moodNow = computed<Mood>(() => this.leaving() ? 'sad' : this.askingPart() !== null ? 'think' : this.mood());

  /** He hands something out, writes, sets the table up, or another variant opens. */
  private isBusy() {
    return this.handing || !!this.setsUp || this.filling() || this.variants.busy();
  }

  private waited() {
    const press = this.later!;
    this.later = null;
    press();
  }

  /** Within a step Back turns to what Sam said before; from its first line on, all is as it was in the step before it. */
  protected goBack(out = false) {
    if (this.isBusy()) return void (this.later = () => this.goBack(out));
    this.joke = this.answer = this.nudge = this.remark = this.remarkNext = null;
    const now = this.read(), turns = !out && this.course.turnsBack(now), way = turns ? null : this.trail.before(this.at(), now);
    if (way) return this.goBackTo(way);
    if (!turns) return;
    this.course.turnBack();
    this.course.asked = null;
    this.keep();
  }

  /** `start`: to its first line, not to its last. */
  private goBackTo({stop, anew}: Way, start = false) {
    const {room, course} = this, chapter = this.chapter()!, step = chapter.steps[stop.at], before = this.read();
    closeList();
    this.dialogs.closeAll();
    room.putInBuilder(JSON.parse(stop.game));
    [this.good, this.whole] = [this.json(), stop.whole];
    const game = room.createGameForm.value, way = this.variants.editing(), lies = this.sent?.way === way && !isOldGame(lookedAt(this.sent, game, way), game);
    // (whatever lies on the table is over, when he goes back to before it)
    this.sent = stop.table ? sentNow(game, way) : undefined;
    for (const {id, title} of WIDGETS) if (!!this.panels.widget(id).shown !== stop.shown.includes(title)) this.panels.setWidget(id, {shown: stop.shown.includes(title)});
    this.unused.clear();
    this.handedOut.set(givenAt(LESSONS, chapter.key, stop.at, FROM_START));
    course.goBackTo(stop.at);
    if (!start) course.standAtEnd();
    this.light.show([], true);
    this.press.set('');
    for (const it of [this.made, this.did, this.here]) it.set(false);
    this.shown.update(shown => shown && {...shown, lit: [], next: null, fill: null, choices: [], task: null, asksLink: false, ideas: false, back: null});
    this.arrive(stop.at);
    this.cameBack = !start;
    this.setTable(step, stop, anew, before, lies);
    if (anew === 'round') this.reply(COMMON.roundAgain, 'laugh');
    this.keep();
  }

  /** The table and the chairs as they were, and the page he was on. `lies`: the game of the builder is on the table already. */
  private setTable(step: Step, stop: Way['stop'], anew: Way['anew'], {page, table}: State, lies: boolean) {
    const {room} = this, sam = this.guest(SAM);
    const away = !!sam && !stop.sam && this.chapter()!.steps.slice(stop.at).some(it => it.asksLink), stands = !!sam && step.on === 'lobby' && stop.sam?.seat === null && stop.seat !== SAM && table.sam?.seat === SAM;
    // (the room takes the game itself first, which has no chair for Mia: hers is lost each time)
    const mia = anew && stop.mia?.seat === MIA ? this.guest(MIA) : undefined;
    const sits = () => {
      if (mia) room.assignPlayerToUser(mia.userId, MIA);
      if (anew === 'round') room.restartGame();
      if (away) room.sendGuestsAway();
      else if (stands) room.unassignPlayerFromUser(sam.userId);
      if (stop.seat !== table.seat) room.playAs(stop.seat);
    };
    if (anew === 'round') {
      this.deck = '';
      this.knowDeck(stop.at);
    }
    if (anew === 'lobby' || anew && !lies) void room.saveAndPlay().then(sits); else sits();
    if (anew || away || stands || stop.seat !== table.seat) this.setsUp = {
      until: performance.now() + SET_UP,
      ready: now => (!anew || now.page === 'table' && now.table.game !== table.game && now.table.started === (anew === 'round')) && now.table.seat === stop.seat && !(mia && now.table.mia?.seat !== MIA) && !(away && now.table.sam) && !(stands && now.table.sam?.seat === SAM),
    };
    if (stop.table) return void (page !== 'table' && !(anew === 'lobby' || anew && !lies) && this.router.navigate(['/play']));
    const there = step.on === 'any' || step.on === 'builder' || step.on === 'table' || step.on === 'lobby' ? stop.page : step.on;
    if (there && there !== 'table' && there !== page) void this.router.navigate(['/create'], {queryParams: {page: there}});
  }

  /** "Do it for me", in a step he had done before he went back: his own work is there again, as he had made it. */
  protected makeAgain() {
    const at = this.at(), made = this.trail.made(at), {course} = this;
    if (!made) return;
    if (this.isBusy()) return void (this.later = () => { if (at === this.at()) this.makeAgain(); });
    const {last, stop} = made;
    this.made.set(false);
    this.shown.update(shown => shown && {...shown, next: null});
    closeList();
    this.dialogs.closeAll();
    if (last !== this.at()) this.goTo(last);
    this.noted = true; // (it begins with what he made)
    course.standAtEnd();
    [this.joke, this.answer] = [null, null];
    const {step} = course;
    if (step.on === 'table') for (const {id, title} of WIDGETS) if (stop.shown.includes(title)) this.panels.setWidget(id, {shown: true});
    if (step.on !== 'table') {
      this.room.putInBuilder(JSON.parse(stop.game));
      [this.good, this.whole] = [this.json(), stop.whole];
    }
    course.answered = true;
    course.asked = null;
    if (step.next) this.goTo(last + 1); else this.keep();
  }

  protected wantsToLeave() {
    this.leaving.update(leaving => !leaving);
    this.askingPart.set(null);
  }

  protected askPart() {
    // (the last one whose beginning he has seen)
    let part = this.course.partOf(this.at());
    while (part && !this.trail.from(this.course.partStart(part), this.read())) part--;
    this.askingPart.set(part);
    this.leaving.set(false);
    this.sounds.say(this.partAsk(part), 'think');
  }

  /** The game is put back to how it was when the part began, and what Sam told and handed out since then comes again. */
  protected doPartAgain() {
    const way = this.trail.from(this.course.partStart(this.askingPart()!), this.read());
    this.askingPart.set(null);
    if (way) this.goBackTo(way, true);
  }

  private finish() {
    this.light.clear();
    this.marks.clear();
    this.zone.run(() => {
      this.tutorial.finish(this.chapter()!.key, this.chapter()!.own ? null : this.room.createGameForm.value.appearance);
      this.shown.set(null);
      this.party.set(false);
      this.over.set(true);
    });
    this.sounds.happens('card');
  }

  protected async startChapter(chapter: string) {
    this.endCard()?.nativeElement.close();
    // (when it doesn't come, he can press once more)
    try { await this.tutorial.start(chapter); } catch { this.endCard()?.nativeElement.showModal(); }
  }

  /** From his own game Sam goes, and the player stays there. */
  protected goesOnAlone() {
    this.endCard()?.nativeElement.close();
    this.tutorial.stop();
  }

  protected async goHome() {
    this.endCard()?.nativeElement.close();
    // (when friends came into his own room, it closes for them too: the same question as at Leave)
    if (this.chapter()?.own && ((await firstValueFrom(this.room.roomState$))?.participants.length ?? 0) > 1) {
      const leave = this.dialogs.open(LeaveDialogComponent, {data: {isHost: true, seatKept: false}, width: 'min(92vw, 360px)', maxWidth: 'none'});
      if (!await firstValueFrom(leave.afterClosed())) return this.endCard()?.nativeElement.showModal();
    }
    this.tutorial.stop();
    this.room.leaveRoom();
  }
}
