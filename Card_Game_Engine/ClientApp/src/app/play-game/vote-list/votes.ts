import {VoteGiven} from '../../shared/models/classes/game-message';

/** Who sits on a seat, as the table calls them: "You", their name, else the seat's own (a bot, a free seat). */
export function seatName(game: any, player: number, me: number | null, you = 'You'): string {
  if (player === me) return you;
  return game?.userAssignments?.find((a: any) => a.playerId === player)?.userName ?? game?.players?.find((p: any) => p.id === player)?.role ?? '';
}

/** One choice of a vote on own choices or players, with who voted for it. */
export interface VotedFor {
  key: string;
  name: string;
  won: boolean;
  voters: number[];
}

/** The choices that got votes, the most first; who gave none is in none of them. */
export function votedFor(votes: VoteGiven[], nameOf: (player: number) => string): VotedFor[] {
  const groups = new Map<string, VotedFor>();
  for (const vote of votes) {
    if (vote.choice == null) continue;
    const key = String(vote.chosen ?? vote.choice);
    const group = groups.get(key) ?? {key, name: vote.chosen != null ? nameOf(vote.chosen) || vote.choice : vote.choice, won: false, voters: []};
    groups.set(key, {...group, won: group.won || !!vote.won, voters: [...group.voters, vote.player]});
  }
  return [...groups.values()].sort((a, b) => b.voters.length - a.voters.length);
}
