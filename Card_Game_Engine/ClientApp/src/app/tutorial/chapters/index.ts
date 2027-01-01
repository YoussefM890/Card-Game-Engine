import {Chapter} from '../chapter';
import {ACE_LOST} from './ace';
import {BREAK_IT} from './break';
import {NO_CHEATING} from './cheating';
import {DEALS} from './deals';
import {FIRST_TO_THREE} from './first-to-three';
import {TAKES_FOREVER} from './forever';
import {JOINS} from './joins';
import {LUCK} from './luck';
import {ONE} from './one';
import {OWN} from './own';
import {POWER} from './power';
import {SISTER} from './sister';
import {SAM_TWICE} from './twice';
import {WHO_WON} from './won';
import {YOURS} from './yours';

export const LESSONS: readonly Chapter[] = [ONE, JOINS, NO_CHEATING, WHO_WON, FIRST_TO_THREE, YOURS, LUCK, SAM_TWICE, BREAK_IT, TAKES_FOREVER, ACE_LOST, SISTER, DEALS, POWER];

/** The chapters in which something is taught, and after them the one in which he makes a game of his own. */
export const chapterOf = (key?: string): Chapter | null => [...LESSONS, OWN].find(chapter => chapter.key === key) ?? null;

/** What nobody needs to be told is there from the start (and all that places.ts says is always there). */
export const FROM_START: readonly string[] = ['menu:players'];
