import {Injectable} from '@angular/core';
import {CdkDropList} from '@angular/cdk/drag-drop';
import {Subject} from 'rxjs';

@Injectable({
  providedIn: 'root'
})
export class RuleDragDropService {
  private triggerLists: CdkDropList[] = [];
  private actionLists: CdkDropList[] = [];
  private ruleLists: CdkDropList[] = [];

  private listsChangedSubject = new Subject<void>();
  listsChanged$ = this.listsChangedSubject.asObservable();

  registerTriggerList(list: CdkDropList): void {
    if (!this.triggerLists.includes(list)) {
      this.triggerLists.push(list);
      this.notifyChange();
    }
  }

  unregisterTriggerList(list: CdkDropList): void {
    const index = this.triggerLists.indexOf(list);
    if (index > -1) {
      this.triggerLists.splice(index, 1);
      this.notifyChange();
    }
  }

  registerActionList(list: CdkDropList): void {
    if (!this.actionLists.includes(list)) {
      this.actionLists.push(list);
      this.notifyChange();
    }
  }

  unregisterActionList(list: CdkDropList): void {
    const index = this.actionLists.indexOf(list);
    if (index > -1) {
      this.actionLists.splice(index, 1);
      this.notifyChange();
    }
  }

  registerRuleList(list: CdkDropList): void {
    if (!this.ruleLists.includes(list)) {
      this.ruleLists.push(list);
      this.notifyChange();
    }
  }

  unregisterRuleList(list: CdkDropList): void {
    const index = this.ruleLists.indexOf(list);
    if (index > -1) {
      this.ruleLists.splice(index, 1);
      this.notifyChange();
    }
  }

  getTriggerLists(): CdkDropList[] {
    return this.triggerLists;
  }

  getActionLists(): CdkDropList[] {
    return this.actionLists;
  }

  getRuleLists(): CdkDropList[] {
    return this.ruleLists;
  }

  /**
   * v0.52: where the pointer is while something is dragged. A rule's list holds blocks and inner rules with lists of
   * their own: a list takes an item only while it is the nearest list under the pointer (canEnterHere), so the
   * outer list does not take what is dropped into a block inside it. Read at the window, before the drag reads it.
   */
  private pointer: { x: number, y: number } | null = null;
  private tracking = false;

  /** Starts following the pointer (once). */
  trackPointer(): void {
    if (this.tracking || typeof window === 'undefined') return;
    this.tracking = true;
    const at = (x: number, y: number) => {
      this.pointer = {x, y};
      this.refreshWhileDragging();
    };
    window.addEventListener('mousemove', e => at(e.clientX, e.clientY), {capture: true, passive: true});
    window.addEventListener('touchmove', e => {
      const t = e.touches[0] ?? e.changedTouches[0];
      if (t) at(t.clientX, t.clientY);
    }, {capture: true, passive: true});
  }

  private refreshing = false;

  /**
   * v0.52: while something is dragged, the lists inside blocks and inner rules move (the list around them makes room
   * for the dragged item, and its items slide), but the drag library keeps where each list was when the drag began
   * and takes an item only into a list under the pointer by that old place: dragging a step from a rule's list into
   * a block below it never went in. So the lists' places are read again as the pointer moves (once a frame).
   * Reaches into the CDK's DropListRef (_cacheParentPositions): no public way exists; a missing method does nothing.
   */
  private refreshWhileDragging(): void {
    if (this.refreshing || !document.querySelector('.cdk-drop-list-dragging')) return;
    this.refreshing = true;
    requestAnimationFrame(() => {
      this.refreshing = false;
      for (const list of this.actionLists) {
        try {
          (list as any)._dropListRef?._cacheParentPositions?.();
        } catch {
          // a list the CDK has not set up for this drag yet (no scroll parents read): it keeps its own place
        }
      }
    });
  }

  /** Whether `list` is the nearest list of items (class "items-list") under the pointer. */
  isNearestList(list: HTMLElement): boolean {
    if (!this.pointer) return true;
    const under = document.elementFromPoint(this.pointer.x, this.pointer.y);
    const nearest = under?.closest('.items-list');
    return !nearest || nearest === list;
  }

  private changePending = false;

  /**
   * Tells the rules the lists changed, once per batch: opening or leaving the Rules page registers or removes
   * hundreds of lists in one go, and telling every rule about each one made switching pages take seconds on big
   * games (every rule redrew itself for every list). Public so components can ask for an update too.
   */
  notifyChange(): void {
    if (this.changePending) return;
    this.changePending = true;
    queueMicrotask(() => {
      this.changePending = false;
      this.listsChangedSubject.next();
    });
  }
}
