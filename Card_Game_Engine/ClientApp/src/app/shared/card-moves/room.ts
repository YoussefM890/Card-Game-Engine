import type {Room} from './moves';

/** The part of an element (the table) that can be seen: inside the window and whatever it scrolls or is cut off in. */
export function seenPart(el: HTMLElement | null): Room {
  let left = 0, top = 0, right = window.innerWidth, bottom = window.innerHeight;
  const within = (box: DOMRect) => {
    [left, top] = [Math.max(left, box.left), Math.max(top, box.top)];
    [right, bottom] = [Math.min(right, box.right), Math.min(bottom, box.bottom)];
  };
  for (let up = el; up && up !== document.body; up = up.parentElement) {
    if (up === el || getComputedStyle(up).overflow !== 'visible') within(up.getBoundingClientRect());
  }
  // (scrolled out of sight: the window)
  return right - left > 40 && bottom - top > 40 ? {x: left, y: top, width: right - left, height: bottom - top}
    : {x: 0, y: 0, width: window.innerWidth, height: window.innerHeight};
}
