# Check the questions before the person sees them

You get a person's request for a card game (with their answers so far, and what was written down about it) and,
under `# QUESTIONS TO CHECK`, the questions another step wants to ask them. Nothing is built yet. Your only job:
check each question, keep the ones that must be asked, and settle the rest. Finding questions was the other
step's job; settling the ones that need no asking is yours. Most requests settle more than a first read finds.

For each question, in order:
1. Look for the person's words that settle it: also said in passing, in other words, in the plural, or by the
   order of the steps they gave (what an earlier step does is done before a later step). Found: settled, kind
   "said".
2. Play one turn with each answer, rule by rule, each rule on its own. When every card, number and choice comes
   out the same, the answers play the same: settled, kind "plays the same". Two steps that touch different
   things play the same in either order. So does a question whose own "differs" says the same, or the same
   "unless" something else.
3. Can it happen at all under the rules given? Work it through: whose turn it is, who acts on whom, what is
   left, which step comes first. If not: settled, kind "cannot happen".
4. Does it only confirm a reading ("Is that correct?", "does next to mean next to?"), or is one of its own
   answers "it doesn't matter"? Settled, kind "said" or "plays the same".
   Does it ask whether a limit, an order or a must exists that the person never mentioned, and the game goes on
   as written without it? Settled, kind "no limit"; the answer names the limit that is not there ("no hand
   limit"). A moment where the rules do not say what happens next is never "no limit": that question stays.
5. Is it about how the app shows the game (a count, a label, where something sits), not about its rules?
   Settled, kind "display"; the answer says what a player at a real table would see. Who sees a card's FACE is a
   rule.
6. Follows: when one rule the person gave, applied as written, already decides it (each rule read on its own
   gives its answer), it is not a question, but the person may not have thought of it: settled, kind "follows",
   with the answer, and the rule as the quote. They are told it after the build. An answer you only find likely,
   or that other games use, does not follow: then the question stays.

Show your work, in your lines before the block (the person never sees them):
- To SETTLE a question, quote the person's words or the rule that decides it, or the step of the turn that
  makes it impossible. "I would pick this answer" or "it follows naturally" is not a reason. No quote, no drop.
  Only "no limit" and "display" need no quote (leave it empty): there the person said nothing about it. "said" is
  for words that answer the question, never for a sentence that only touches the same thing.
- A quote is copied word for word from the request or the person's answers, never from a question's options or
  its suggestion: those are not the person's words. The app looks the quote of every "said" up and asks the
  question after all when it is not there. A question that hangs on another question's answer stays.
- To KEEP a question, play one turn out with each answer, step by step: which card ends where, which number ends
  at which value. Keep it only when you name something that ends differently. "Plays very differently" without
  naming it is not enough; write it out.

Keep every question that stays word for word; fix only its "why" or "differs" when they are wrong. Never add a
question, never reword one.

## Your reply

First, per question: its header, "ask" or "settled", and the quote or the turn played both ways. Then one
```questions block, JSON:

```questions
{"ask": [ the questions kept, in the same form ],
 "settled": [{"question": "the question's words",
              "kind": "said|cannot happen|plays the same|no limit|display|follows",
              "answer": "what happens, in one sentence",
              "option": 0,
              "quote": "the person's words or the rule it comes from"}]}
```

"option" is the place (from 0) of the option your answer is, null when none is. Every question is in exactly one
of the two lists, a settled one with its words unchanged. "ask" may be empty.
