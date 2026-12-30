import {whenText} from './when-text';

/** What putting a file of the whole Library back would do with one game (Services/Library/LibraryReturn.cs). */
export interface ReturnGame {
  id: string;
  title: string;
  kind: 'New' | 'Deleted' | 'Changed' | 'Versions' | 'Hide';
  /** Ticked from the start: the file has what was lost here. */
  byItself: boolean;
  /** The version the Library shows now; null: it hasn't got the game. */
  basedOn: number | null;
  /** Who sees it afterwards. */
  everyone: boolean;
  fileAt: string;
  hereAt: string | null;
  /** How many versions are added. */
  versions: number;
  problem: string | null;
  blocked: string | null;
}

export interface ReturnPlan {
  key: string;
  made: string;
  /** The version of the app that made the file. */
  app: string;
  /** How many games are in the file. */
  all: number;
  /** How many of them the Library has just like that. */
  same: number;
  /** The ones something would happen with. */
  games: ReturnGame[];
}

/** What the file is, above the list. */
export function fileText({made, app, all, same, games}: ReturnPlan, when: (at: string) => string = whenText): string {
  const from = `Made ${when(made)} with v${app} of the app. It has ${all} ${all === 1 ? 'game' : 'games'}`;
  if (!games.length) return `${from}, and the Library has all of it already. There is nothing to put back.`;
  return same ? `${from}, and ${same} of them ${same === 1 ? 'is' : 'are'} the same here.` : `${from}.`;
}

const versions = (count: number) => `${count} ${count === 1 ? 'version' : 'versions'}`;

/** What would happen with a game, in words. `seenNow`: everyone sees it now. */
export function returnText(game: ReturnGame, seenNow: boolean, when: (at: string) => string = whenText): string {
  const said: string[] = [];
  switch (game.kind) {
    case 'New':
    case 'Deleted':
      if (game.kind === 'Deleted') said.push('You deleted it here.');
      said.push(`Comes in with ${versions(game.versions)}. ${game.everyone ? 'Everyone sees it then.' : 'Only you see it then.'}`);
      if (game.problem) said.push(`It doesn't work with this app any more: ${game.problem}`);
      break;
    case 'Changed':
      said.push(`The file has one of ${when(game.fileAt)}. It takes the place of the one here (${when(game.hereAt!)}), which stays under the versions.`);
      if (seenNow && !game.everyone) said.push('Only you see it then, as in the file.');
      break;
    case 'Versions':
      if (game.problem) said.push(`The one in the file doesn't work with this app any more, so it only comes under the versions: ${game.problem}`);
      else said.push(`The same as here. ${game.versions === 1 ? 'One earlier version comes' : `${game.versions} earlier versions come`} back.`);
      break;
    case 'Hide':
      said.push('The same as here, but hidden or deleted in the file. Only you see it then.');
  }

  return said.join(' ');
}
