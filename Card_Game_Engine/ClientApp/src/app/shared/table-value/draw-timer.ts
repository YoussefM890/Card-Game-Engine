import {ReadyShow} from "../card-values/settings";
import {drawTableValue, readyLook, sizeOfTableValue} from "./table-value";
import {LAST_COLOR, TimerDefinition, TimerPlace, USUAL_LAST, USUAL_LOOK, clockText} from "./timers";

export const timerLook = (timer: TimerDefinition): ReadyShow => readyLook(timer, USUAL_LOOK);

/** How much bigger or smaller than usual a timer may be drawn. */
export const TIMER_SIZES = {least: 0.5, most: 2.5};

interface Room {
  w: number;
  h: number;
}

/** Where there is little room (a bar, a name) a timer doesn't grow as big as the game wants. */
const SMALL = 1.3;

/**
 * The room (px) a timer has where it stands, at size 1, and how many times that it may be there. In the middle and on a cell
 * the table measures the room (table-spot); what is said here is that of a usual table on a laptop, for the preview.
 */
export const TIMER_ROOMS = {
  bar: {w: 120, h: 34, most: SMALL},
  plate: {w: 64, h: 22, most: SMALL},
  list: {w: 70, h: 24, most: SMALL},
  question: {w: 150, h: 44, most: 1.6},
  middle: {w: 150, h: 150, most: TIMER_SIZES.most},
  cell: {w: 65, h: 86, most: TIMER_SIZES.most},
};
export type TimerRoom = keyof typeof TIMER_ROOMS;

export const roomAt = (place: TimerPlace): TimerRoom =>
  ({'turn bar': 'bar', middle: 'middle', cell: 'cell', player: 'plate', hidden: 'question'} as const)[place];

/** How big a timer is drawn of the usual, where it may be at most `most` times that. */
export const sizeOf = (timer: TimerDefinition, most: number): number => Math.min(most, Math.max(TIMER_SIZES.least, timer.size ?? 1));

/** How much higher than usual (px) the plates of the players get by the clocks the game shows there. */
export const plateGrowth = (timers: { timer: TimerDefinition, place: TimerPlace }[] | null | undefined): number =>
  Math.max(0, ...(timers ?? []).filter(t => t.place === 'player').map(t => TIMER_ROOMS.plate.h * (sizeOf(t.timer, TIMER_ROOMS.plate.most) - 1)));

/** The last seconds of a timer have begun. */
export const inItsLastSeconds = (timer: TimerDefinition, left: number): boolean => {
  const last = timer.last ?? USUAL_LAST;
  return last > 0 && left <= last;
};

/**
 * Draws a timer with `left` of `length` seconds into its picture, in the room it has at size 1 (px), on the table and in the
 * builder alike. `limit`: what it never gets bigger than, however big the game wants it.
 */
export function drawTimer(svg: SVGSVGElement, show: ReadyShow, timer: TimerDefinition, left: number, length: number, room: Room,
                          id: string, {turned = false, most = TIMER_SIZES.most, limit = null as Room | null} = {}) {
  const size = sizeOf(timer, most);
  drawTableValue(svg, show, {n: left, full: length, text: clockText(left), color: inItsLastSeconds(timer, left) ? timer.lastColor || LAST_COLOR : null},
    {w: Math.min(room.w * size, limit?.w ?? Infinity), h: Math.min(room.h * size, limit?.h ?? Infinity)}, clockText(length), id, turned);
}

/** How big its picture is (px) in this room, at size 1. */
export const timerBox = (timer: TimerDefinition, length: number, room: Room): Room =>
  sizeOfTableValue(timerLook(timer), {n: length, full: length, text: clockText(length)}, room, 'timer-box');
