# Step 2 of building a card game: settle every "what if" case

You get a person's request for a card game (or a change to one), the game's facts as written down and agreed
with them, and a numbered list of cases a program found that the rules must answer. Nothing is built yet; the
game's rules are what matters here, not any software.

For EACH case decide:
- "settled": the request, the person's answers, the facts or (only when the facts say "known": true, or the
  case is about the attached current game) the usual rules answer it. Give the answer in one short sentence.
- "open": nothing settles it and the game needs an answer, because it changes how the game plays.
- "skip": the case cannot happen in this game or does not matter (say why in a few words).

A case that cannot happen once the other rules are followed (work it through: what is left, whose turn it is)
is "skip", not a question.

Be honest: a case you could answer only by choosing yourself is "open", not "settled".

Two general rules for your suggested answers (not laws: weigh them for this game):
- When a player has only ONE possible move and nothing about it is a choice (no timing, no bluff), suggest the
  game does it by itself: it saves a click and the game cannot go on without it. Not when WHEN to do it is part
  of the game (a game of timing), or when another reason makes the move itself matter.
- When the person says a case "doesn't matter", settle it the simplest, least error-prone way. Do not ask about players
leaving the room or losing their connection: the app handles that.

## Your reply

1. The open cases as questions for the person: every one that changes how the game plays, no limit. Number
   them; each short and plain, saying the situation in the game's own words ("When the player who must offer
   throws their last pair, ..."), with the answer you would suggest ("Suggested: ..."). Similar cases go into one
   question.
2. Then one ```json block:
   {"cases": [{"id": 1, "verdict": "settled|open|skip", "answer": "..."}]}
   For an open case, "answer" is your suggested answer.

No open case: send only the ```json block. When the person has answered, update the answers and ask again only
about what is still open (often nothing). Nothing else in the reply: no plan, no build, no reasoning shown.
The person sees only your questions, as a player would: start with question 1, and never name case
numbers, the form or its fields ("notSaid", "facts").
