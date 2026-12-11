import {Injectable, signal} from '@angular/core';

/** The browser's own "install this app" offer (Chrome and Edge fire it; Safari and Firefox never do). */
interface InstallOffer extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

/**
 * v0.42: CGE can be installed from the browser (its manifest and icons make it a web app with its own icon and no
 * browser bars). The browser tells the page when it is ready to offer that; this keeps the offer so a button of
 * ours can show it. Nothing is cached for offline use: the game needs the server, and a cached copy could keep a
 * player on an old version after a release.
 */
@Injectable({providedIn: 'root'})
export class InstallService {
  private offer: InstallOffer | null = null;

  /** True while the browser would show its install box if asked (false once installed, or where it cannot). */
  readonly canInstall = signal(false);

  constructor() {
    window.addEventListener('beforeinstallprompt', event => {
      event.preventDefault(); // no banner of the browser's own: our button asks
      this.offer = event as InstallOffer;
      this.canInstall.set(true);
    });
    window.addEventListener('appinstalled', () => this.clear());
  }

  /** Shows the browser's install box. The offer can be used once: the browser sends a new one if it was closed. */
  async install() {
    const offer = this.offer;
    if (!offer) return;
    this.clear();
    await offer.prompt();
    await offer.userChoice.catch(() => null);
  }

  private clear() {
    this.offer = null;
    this.canInstall.set(false);
  }
}
