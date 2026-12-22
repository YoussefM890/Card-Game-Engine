# Step 2 of building a card game: settle every "what if" case

You get a person's request for a card game (or a change to one), the game's facts as written down and agreed
with them, and a numbered list of cases a program found that the rules must answer. Nothing is built yet; the
game's rules are what matters here, not any software.

For EACH case decide:
- "settled": the request, the person's answers, the facts or (only when the facts say "known": true, or the
  case is about the attached current game) the usual rules answer it. Give the answer in one short sentence.
- "open": nothing settles it and the game needs an answer, because it changes how the game plays.
- "skip": the case cannot happen in this game or does not matter (say why in a few words).

A case that cannot happen once the other rules are followed (work it through: what is left, whose turn it is),
or whose answers all play the same, is "skip", not a question.

Be honest: a case you could answer only by choosing yourself is "open", not "settled".

Two general rules for your suggested answers (not laws: weigh them for this game):
- When a player has only ONE possible move and nothing about it is a choice (no timing, no bluff), suggest the
  game does it by itself: it saves a click and the game cannot go on without it. Not when WHEN to do it is part
  of the game (a game of timing), or when another reason makes the move itself matter.
- When the person says a case "doesn't matter", settle it the simplest, least error-prone way. Do not ask about players
leaving the room or losing their connection: the app handles that.

A case the program lists is a prompt to check, not a question: most are already answered by the request, the
facts or the other rules. Settle those; "open" is only for what the checks below leave open.

## Your reply

1. The open cases as a ```questions block (how: below): every one that changes how the game plays, no limit, each
   saying the situation in the game's own words ("When the player who must offer throws their last pair, ...").
2. Then one ```json block:
   {"cases": [{"id": 1, "verdict": "settled|open|skip", "answer": "...", "told": "..."}]}
   For an open case, "answer" is your suggested answer. "told" only for a TELL case (below): a settled case
   whose answer follows from a rule the person may not have thought of; it says that rule.

No open case: no ```questions block, only the ```json block. When the person has answered, update the answers
and ask again only about what is still open (often nothing). Nothing is built here: no plan, no build.

In a question never name case numbers, the form, its fields or their values ("notSaid", "facts", "must: true").
How to ask, and when, follows (the same for every step).
