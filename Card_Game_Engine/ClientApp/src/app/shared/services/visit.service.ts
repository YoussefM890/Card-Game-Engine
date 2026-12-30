import {inject, Injectable} from '@angular/core';
import {NavigationEnd, Router} from '@angular/router';
import {distinctUntilChanged, filter} from 'rxjs';
import {SignalRService} from './signalr.service';

const LAST_HERE = 'cge.lastHere', THIS_VISIT = 'cge.visit';
/** A tab that was away for longer begins another visit (as the server sees it: AppCounts.SameVisit). */
const SAME_VISIT = 30 * 60 * 1000;

/** The page of an address, as the server counts it (AppCounts.Pages). */
export function pageOf(url: string): string {
  const first = url.split(/[/?#]/).filter(Boolean)[0] ?? 'home';
  return ['home', 'join', 'create', 'play', 'manage'].includes(first) ? first : first === 'what-we-keep' ? 'keep' : 'home';
}

/** How many hours ago that was (null: never, or it can't be). */
export function hoursSince(last: string | null, now: number): number | null {
  const at = Number(last ?? NaN);
  return Number.isFinite(at) && at > 0 && at <= now ? (now - at) / 3_600_000 : null;
}

/**
 * v0.62: tells the server that a page is open, and which one, so the owner sees how many people are here and where they stop. The
 * browser has no number and no name for this: it only remembers when it was here last, and says how long ago that is.
 */
@Injectable({providedIn: 'root'})
export class VisitService {
  private signalr = inject(SignalRService);
  private router = inject(Router);

  constructor() {
    this.signalr.connectionState$.pipe(distinctUntilChanged()).subscribe(state => {
      if (state === 'connected') void this.arrive(); else this.stillHere();
    });
    this.router.events.pipe(filter(e => e instanceof NavigationEnd)).subscribe(e => {
      this.stillHere();
      void this.signalr.tell('At', pageOf(e.urlAfterRedirects));
    });
  }

  private async arrive() {
    const now = Date.now();
    const again = now - Number(read(sessionStorage, THIS_VISIT) ?? 0) < SAME_VISIT;
    // (location: right after a load the router is still on its way)
    const told = await this.signalr.tell('Here', {
      page: pageOf(location.pathname), phone: matchMedia('(pointer: coarse)').matches, hours: hoursSince(read(localStorage, LAST_HERE), now), again,
    });
    // (a visit to the owner's page only is none)
    if (!told || pageOf(location.pathname) === 'manage') return;
    write(localStorage, LAST_HERE, `${now}`);
    write(sessionStorage, THIS_VISIT, `${now}`);
  }

  /** So a connection that is lost later doesn't make another visit of this one. */
  private stillHere() {
    if (read(sessionStorage, THIS_VISIT)) write(sessionStorage, THIS_VISIT, `${Date.now()}`);
  }
}

function read(where: Storage, key: string): string | null {
  try { return where.getItem(key); } catch { return null; }
}

function write(where: Storage, key: string, value: string) {
  try { where.setItem(key, value); } catch { /* storage full or blocked */ }
}
