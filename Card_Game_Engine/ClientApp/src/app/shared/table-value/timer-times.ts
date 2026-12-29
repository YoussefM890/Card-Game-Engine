import {AskField} from "../../play-game/namespace/classes/game";
import {TimerView} from "./timers";

/** What the host can choose from for a timer, in seconds, besides what the game says. */
const TIMES = [5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 300, 600, 900, 1800, 3600];

/** "30 seconds", "1 minute 30 seconds", "2 hours". */
export function timeWords(seconds: number): string {
  const part = (n: number, word: string) => n ? [`${n} ${word}${n === 1 ? '' : 's'}`] : [];
  const digits = seconds < 1 ? 1000 : 10, whole = Math.round(seconds * digits) / digits; // (v0.61: 0.25 is not 0.3)
  return [...part(Math.floor(whole / 3600), 'hour'), ...part(Math.floor(whole / 60) % 60, 'minute'), ...part(Math.round(whole % 60 * digits) / digits, 'second')].join(' ') || 'No limit';
}

/** The timers whose time the host sets before the game starts, each as a question of the lobby. */
export function timerTimes(timers: TimerView[] | undefined): { id: number, field: AskField }[] {
  return (timers ?? []).filter(t => t.hostSets && t.gameSeconds !== null).map(t => {
    const now = t.seconds ?? t.gameSeconds!, game = t.gameSeconds!;
    const times = [...new Set(t.onlyOff ? [0, game] : [0, ...TIMES, game, now])].sort((a, b) => a - b);
    return {
      id: t.timer.id,
      field: {
        variableId: 0, name: t.name, kind: 'choice', value: String(now),
        choices: times.map(s => ({value: String(s), label: t.onlyOff && s === game ? 'As the game says' : timeWords(s) + (s === game && times.length > 1 ? ' (the game’s own)' : '')})),
      } as AskField,
    };
  });
}
