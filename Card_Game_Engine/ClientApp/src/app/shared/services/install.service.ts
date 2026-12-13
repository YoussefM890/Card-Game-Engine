import {computed, inject, Injectable, signal} from '@angular/core';
import {MatDialog} from '@angular/material/dialog';
import {InstallHowToComponent} from '../components/install-offer/install-how-to.component';

/** The browser's own "install this app" offer (Chrome and Edge fire it; Safari and Firefox never do). */
interface InstallOffer extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

/** What this browser remembers about the offer after a game: when it last showed and how often it was declined. */
interface OfferMemory {
  shownAt: number;
  declined: number;
}

const MEMORY = 'cge-install';
/** The offer after a game comes back at most this often, and never after this many "Not now". */
const DAYS_BETWEEN = 14;
const MAX_DECLINED = 2;

/**
 * v0.42: CGE can be installed from the browser (its manifest and icons make it a web app with its own icon and no
 * browser bars). The browser tells the page when it is ready to offer that; this keeps the offer so a button of
 * ours can show it. Nothing is cached for offline use: the game needs the server, and a cached copy could keep a
 * player on an old version after a release.
 *
 * v0.43: an iPhone or iPad never sends that offer, so there Install app opens a short how-to (Share, then Add to
 * Home Screen). And the app is offered once in a while on the end-of-game card (`offerAfterGame`), never during play.
 */
@Injectable({providedIn: 'root'})
export class InstallService {
  private dialog = inject(MatDialog);
  private offer: InstallOffer | null = null;

  /** True while the browser would show its install box if asked (false once installed, or where it cannot). */
  readonly canInstall = signal(false);
  /** CGE runs as an installed app right now (its own window, no browser bars). */
  private readonly installed = window.matchMedia?.('(display-mode: standalone)').matches
    || (navigator as any).standalone === true;
  /** An iPhone or iPad (an iPad says it is a Mac, but has a touch screen): installing is done by hand there. */
  private readonly byHand = /iphone|ipad|ipod/i.test(navigator.userAgent)
    || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

  /** Install app is worth showing: the browser can install, or we can say how; never inside the installed app. */
  readonly canOffer = computed(() => !this.installed && (this.canInstall() || this.byHand));
  /** The offer on the end-of-game card is up (for this visit, until it is answered). */
  private readonly offering = signal(false);
  /** Show the offer on the end-of-game card now. */
  readonly offerAfterGame = computed(() => this.offering() && this.canOffer());

  constructor() {
    window.addEventListener('beforeinstallprompt', event => {
      event.preventDefault(); // no banner of the browser's own: our button asks
      this.offer = event as InstallOffer;
      this.canInstall.set(true);
    });
    window.addEventListener('appinstalled', () => this.clear());
  }

  /**
   * Shows the browser's install box (the offer can be used once: the browser sends a new one if it was closed), or
   * on an iPhone the steps to do it by hand.
   */
  async install() {
    this.offering.set(false);
    const offer = this.offer;
    if (!offer) {
      if (this.byHand && !this.installed) this.dialog.open(InstallHowToComponent, {autoFocus: false, maxWidth: '92vw'});
      return;
    }
    this.clear();
    await offer.prompt();
    await offer.userChoice.catch(() => null);
  }

  /**
   * A game just ended: put the offer on its card unless it showed in the last two weeks or was declined twice.
   * Once up it stays for this visit until Install or Not now, so a card closed and opened again keeps it.
   */
  gameEnded() {
    if (this.offering() || !this.canOffer()) return;
    const memory = this.memory;
    if (memory.declined >= MAX_DECLINED || Date.now() - memory.shownAt < DAYS_BETWEEN * 86_400_000) return;
    this.remember({...memory, shownAt: Date.now()});
    this.offering.set(true);
  }

  /** "Not now" on the end-of-game card. The buttons in the menus stay. */
  notNow() {
    this.offering.set(false);
    const memory = this.memory;
    this.remember({shownAt: Date.now(), declined: memory.declined + 1});
  }

  private get memory(): OfferMemory {
    try {
      const kept = JSON.parse(localStorage.getItem(MEMORY) ?? '{}');
      return {shownAt: Number(kept.shownAt) || 0, declined: Number(kept.declined) || 0};
    } catch {
      return {shownAt: 0, declined: 0};
    }
  }

  private remember(memory: OfferMemory) {
    try {
      localStorage.setItem(MEMORY, JSON.stringify(memory));
    } catch {
      // private browsing without storage: the offer may come back sooner, nothing else is lost
    }
  }

  private clear() {
    this.offer = null;
    this.canInstall.set(false);
    this.offering.set(false);
  }
}
