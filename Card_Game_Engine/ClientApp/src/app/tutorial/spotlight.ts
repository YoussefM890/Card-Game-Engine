import {findPlace, placeOf} from '../shared/places/places';

/** A light that is out of sight this long (ms) brings its place back into view: the player scrolled away and stayed there. */
const LOST = 5000;

/** Something that is lit already shows itself once more. */
export const glow = (element: Element) => element.animate(
  [{filter: 'none', scale: 1}, {filter: 'brightness(1.7) drop-shadow(0 0 14px var(--accent))', scale: 1.08}, {filter: 'none', scale: 1}], {duration: 380, iterations: 2, easing: 'ease-in-out'});

/**
 * v0.63: the rings of light around the places to press or to look at. They lie over everything, dialogs and menus too, let
 * every click through, and follow their place while it moves. Works outside Angular; `clear` takes them all away.
 */
export class Spotlight {
  /** `mark`: no ring, but a small word at the corner of the place ("new"). */
  constructor(private readonly mark = '', private readonly find: (ref: string) => HTMLElement | null = findPlace) {}

  private rings = new Map<string, HTMLElement>();
  private toPress = true;
  private frame = 0;
  private seen = 0;
  private layers = 0;
  /** Something of the page lies on the place (a dialog that was opened, say). */
  covered = false;
  private coveredSince = 0;
  private addedAt = 0;
  private scrolledAt = 0;

  show(refs: readonly string[], toPress: boolean) {
    this.toPress = toPress;
    for (const [ref, ring] of this.rings) if (!refs.includes(ref)) this.drop(ref, ring);
    const fresh = refs.some(ref => !this.rings.has(ref));
    for (const ref of refs) if (!this.rings.has(ref)) this.add(ref);
    if (fresh && !this.mark) this.toView(refs[0]);
    for (const ring of this.rings.values()) ring.classList.toggle('press', toPress);
    if (this.rings.size && !this.frame) this.follow();
  }

  clear() {
    this.show([], true);
    cancelAnimationFrame(this.frame);
    this.frame = 0;
  }

  /** The player pressed somewhere else: here it is! */
  again() {
    const first = [...this.rings.keys()][0];
    if (first) this.toView(first);
    for (const ring of this.rings.values()) glow(ring);
  }

  private add(ref: string) {
    const ring = document.createElement('div');
    ring.className = this.mark ? 'sam-new' : 'sam-light';
    ring.textContent = this.mark;
    ring.setAttribute('aria-hidden', 'true');
    ring.setAttribute('popover', 'manual');
    ring.hidden = true;
    document.body.append(ring);
    this.rings.set(ref, ring);
    this.seen = this.addedAt = performance.now();
  }

  private drop(ref: string, ring: HTMLElement) {
    ring.remove();
    this.rings.delete(ref);
  }

  private toView(ref: string) {
    const element = this.find(ref);
    if (!element) return;
    const box = element.getBoundingClientRect(), high = Math.min(innerHeight, box.height);
    const end = this.pageEnd(element);
    // (scrolled only when it is needed: the page stays where the player put it)
    const middle = document.elementFromPoint(box.left + box.width / 2, box.top + high / 2);
    if (middle && element.contains(middle) && box.top >= 0 && box.bottom <= end) return;
    element.scrollIntoView({block: box.height > innerHeight / 2 ? 'start' : 'center', inline: 'nearest', behavior: 'smooth'});
  }

  /** The page ends where Sam's strip begins; an open list lies over the strip. */
  private pageEnd = (element: HTMLElement) => element.closest('.cdk-overlay-pane') ? innerHeight : document.querySelector('.sam-strip')?.getBoundingClientRect().top ?? innerHeight;

  /** ... and it begins under the bar at the top; that bar, and what lies over the page, begin at the edge. */
  private pageStart = (element: HTMLElement) => element.closest('.cdk-overlay-pane, app-nav') ? 0 : document.querySelector('app-nav')?.getBoundingClientRect().bottom ?? 0;

  private follow = () => {
    this.frame = requestAnimationFrame(this.follow);
    // A dialog or a menu that opened later lies above the rings: they come out again on top of it
    const layers = document.querySelectorAll('.cdk-overlay-pane').length;
    const again = layers !== this.layers;
    this.layers = layers;
    let covered = 0, further = '';
    const marked: DOMRect[] = [];
    for (const [ref, ring] of this.rings) {
      const element = this.find(ref);
      const box = element?.getBoundingClientRect();
      const free = !!element && this.isFree(element, box!);
      // (nothing lies on an entry of an open list: it is only further down)
      if (element && !free) if (element.closest('mat-option')) further ||= ref; else covered++;
      if (free) this.seen = performance.now();
      // (one word is enough for things that lie side by side)
      const near = !!this.mark && !!box && marked.some(other => Math.abs(other.right - box.right) < 110 && Math.abs(other.top - box.top) < 60);
      if (!element || !free || near) {
        if (ring.matches(':popover-open')) ring.hidePopover();
        ring.hidden = true;
        continue;
      }
      if (again && ring.matches(':popover-open')) ring.hidePopover();
      ring.hidden = false;
      if (!ring.matches(':popover-open')) ring.showPopover();
      if (this.mark) {
        marked.push(box!);
        ring.style.cssText = `left:${box!.right}px;top:${box!.top}px`;
        continue;
      }
      const round = parseFloat(getComputedStyle(element).borderTopLeftRadius) || 0;
      const gap = placeOf(ref)?.id === 'board.cell' ? 0 : 4, end = this.pageEnd(element), start = this.pageStart(element);
      // (of something taller than the page the ring goes around the part that is seen)
      const top = Math.max(box!.top - gap, box!.bottom > start ? start + 2 : 2), bottom = box!.top < end ? Math.min(box!.bottom + gap, end - 4) : box!.bottom + gap;
      ring.style.cssText = `left:${box!.left - gap}px;top:${top}px;width:${box!.width + 2 * gap}px;height:${bottom - top}px;`
        + `border-radius:${Math.min(round + gap, 28) || 8}px`;
    }
    // A list that is just opening goes to a place of its own first. (Later the player may look around in it.)
    const now = performance.now();
    if (!this.mark && further && now - this.addedAt < 1500 && now - this.scrolledAt > 400) {
      this.scrolledAt = now;
      this.toView(further);
    }
    // (a dialog that is just opening lies there for a moment)
    this.coveredSince = covered > 0 && covered === this.rings.size ? this.coveredSince || performance.now() : 0;
    this.covered = this.coveredSince > 0 && performance.now() - this.coveredSince > 900;
    if (!this.mark && this.rings.size && performance.now() - this.seen > LOST) {
      this.seen = performance.now();
      if (further || !document.querySelector('.cdk-overlay-backdrop')) this.toView([...this.rings.keys()][0]);
    }
  };

  /** The place can be seen, at least a part of it (not scrolled out of its list, nothing lies on it). */
  private isFree(element: HTMLElement, box: DOMRect): boolean {
    // (what lets every click through is never hit itself: only a dialog or a menu can lie on it)
    const through = getComputedStyle(element).pointerEvents === 'none';
    const spots = [[.5, .5], [.2, .5], [.8, .5], [.5, .15], [.5, .85]];
    return spots.some(([x, y]) => {
      const there = document.elementFromPoint(box.left + box.width * x, box.top + Math.min(box.height, innerHeight) * y);
      return !!there && (through ? !there.closest('.cdk-overlay-container') : element.contains(there) || there.contains(element));
    });
  }
}
