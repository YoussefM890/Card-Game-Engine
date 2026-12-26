using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;

namespace Card_Game_Engine.Services;

/// <summary>v0.60: what a timer's end does (Engine/Timers has the timers, RoomClocks says when their time is over).</summary>
public partial class RuleService
{
    /// <summary>
    /// The timers whose time has been over for <paramref name="grace"/> milliseconds end: who is still asked a question one
    /// of them limits gets the default answer, and the rules that start with their end run. Rules that wait (a question
    /// without that limit, the debugger) are told once they are done (<see cref="TellTimerEnds"/>), as they are of the
    /// moments the timers came to (RuleService.TimeLeft). False: nothing happened.
    /// </summary>
    public bool EndTimers(double grace = 0)
    {
        var over = _room.Timers.MarkOver(grace);
        AnswerForTimers();
        return TellTimerEnds() || over.Count > 0;
    }

    /// <summary>
    /// The timer with the least time left ends now, and as much time is over for the others: in Simulate and in pretend games,
    /// where no time passes by itself. One that ended before, while the rules waited, is told first. False: none runs.
    /// A timer comes to its moments before: only that much time is over then, or (<paramref name="toAnEnd"/>) it goes on until one ends.
    /// </summary>
    public bool EndNextTimer(bool toAnEnd = false)
    {
        if (Current == null && _room.Timers.All.Any(t => t.Over))
        {
            TellTimerEnds();
            return true;
        }

        var moments = 0;
        for (; _room.Timers.Next is { } next; moments++)
        {
            var end = next.LeftAt(_room.Timers.Time.Now);
            var ends = moments == MostMoments || !(NextMoment() < end);
            _room.Timers.Time.Skip((ends ? end : NextMoment()!.Value) + 0.5); // (a half millisecond: never short of its end by a rounding)
            // (a moment nobody could be told of, while a question is open: on to the next)
            if (EndTimers() && !toAnEnd || ends || _room.Ended) return true;
        }

        return moments > 0; // (the rules stopped the last one)
    }

    /// <summary>
    /// Runs the rules of the timers that ended, one after the other, while no other rules wait. The rules may have started,
    /// stopped or lengthened one meanwhile (the answer passed the turn on): then its end is nothing to tell any more.
    /// The moments timers came to are told in between, as they came. False: there was nothing to tell.
    /// </summary>
    public bool TellTimerEnds()
    {
        var told = TellMoments();
        while (Current == null && _room.Timers.TakeOver() is { } over)
        {
            told = true;
            if (!_room.Started || _room.Ended || _room.Timer(over.TimerId) is not { } timer) continue;
            _room.Debugger?.Save(_room);
            var whose = over.For is { } id ? $" ({PlayerName(id)})" : "";
            var run = new RunState(over.For is { } player ? SeatUser.IdFor(player) : null, $"{timer.Shown} ended{whose}") { ByTimer = true };
            var live = GameSnapshot.LiveOf(_room);
            var context = new TriggerContext(_room, live, live) { IsEventCheck = true, Me = over.For };
            var families = new Dictionary<string, object>();
            foreach (var rule in _room.Rules.Where(r => r.Triggers.Any(t => t.Id == (int)TriggerEnum.TimerEnds && Engine.Triggers.TimerEndsTrigger.Fits(t, timer))))
                run.Queue.AddRange(ActionsOf(rule, context, FamilyGroup(rule, families), run));
            Start(run);
            TellMoments();
        }

        if (Current == null) _room.Timers.ForgetAside();
        return told;
    }

    // ---- a question with a time limit

    /// <summary>
    /// The question is asked: its timer begins, for whom it doesn't run already (a turn clock goes on, and what is left of
    /// it counts). Nobody told that its time was over yet: there is no time left.
    /// </summary>
    private void BeginLimit(Question question)
    {
        if (question.TimerId is not { } id || _room.Timer(id) is not { } timer) return;
        var starts = new List<(int? Owner, int? For, double Seconds)>();
        foreach (var owner in timer.Each ? question.Waiting.Select(p => (int?)p).ToList() : new List<int?> { null })
        {
            var running = _room.Timers.Of(id, owner);
            if (running is { Over: true } or { Runs: true }) continue;
            if (running != null)
            {
                _room.Timers.Continue(id, owner);
                question.Limits[owner ?? 0] = LimitEnum.Continued;
            }
            else
            {
                var forWhom = owner ?? (question.Waiting.Count == 1 ? question.Waiting[0] : null);
                starts.Add((owner, forWhom, _room.SecondsOf(timer, null, new ExpressionContext(_room, GameSnapshot.LiveOf(_room), forWhom))));
            }
        }

        foreach (var (owner, forWhom, seconds) in starts) // (once every time could be worked out)
        {
            _room.Timers.Start(timer, owner, forWhom, seconds, TimeLeft(question, owner));
            question.Limits[owner ?? 0] = LimitEnum.Started;
        }
    }

    /// <summary>Somebody answered (or everybody has): the timer the question started for them goes away, one it continued is paused again.</summary>
    private void EndLimit(Question question, int? player)
    {
        if (question.TimerId is not { } id || _room.Timer(id) is not { } timer || (!timer.Each && player != null)) return;
        foreach (var (owner, how) in question.Limits.Where(l => player == null || l.Key == player).ToList())
        {
            int? whose = timer.Each ? owner : null;
            question.Limits.Remove(owner);
            // One that ended, or came to a moment, is still told to the rules, also when the next question starts it again
            if (how == LimitEnum.Started && IsUntold(_room.Timers.Of(id, whose))) _room.Timers.SetAside(id, whose);
            else if (how == LimitEnum.Started) _room.Timers.Stop(id, whose);
            else _room.Timers.Pause(id, whose);
        }
    }

    /// <summary>Whoever is asked and has no time left gets the default answer (a vote: none), and the rules carry on.</summary>
    private void AnswerForTimers()
    {
        if (Current is not { Question: not null } run) return;
        AnswerLate(run);
        if (run.Question == null) Drive(run, singleStep: false, resuming: false);
    }

    /// <summary>The same without carrying on. Also for a question asked when its timer's time was over already, and the rules not told yet.</summary>
    private void AnswerLate(RunState run)
    {
        if (run.Question is not { TimerId: { } id } question || _room.Timer(id) is not { } timer) return;
        foreach (var player in question.Waiting.Where(p => _room.Timers.Of(id, timer.Each ? p : null) is { Over: true }).ToList())
        {
            if (run.Question != question) return; // a vote is over as soon as nothing can change it
            AnswerFor(run, question, player);
        }
    }

    /// <summary>The answer of somebody who gives none: the default; in a vote what no answer counts as.</summary>
    private void AnswerFor(RunState run, Question question, int player)
    {
        run.WayBack = null; // (v0.59: what the time decided isn't theirs to take back)
        var def = question.Def(_room, player);
        if (question.Vote != null) Store(run, question, Vote.YesOrNo, player, null);
        else if (def != null)
        {
            var wanted = question.Defaults.GetValueOrDefault(player, "");
            Store(run, question, def, player, question.Cards != null ? Card_Game_Engine.Engine.Variables.CardChoice.Nearest(_room, question, wanted)
                : Card_Game_Engine.Engine.Variables.Asking.Nearest(def, wanted, _room.Players));
        }
        else
        {
            question.Waiting.Remove(player);
            if (question.Waiting.Count == 0) run.Question = null;
        }
    }

    // ---- a vote

    /// <summary>One vote (null: none was given), and once nothing can change the result any more: the result.</summary>
    private void Cast(RunState run, Question question, int playerId, string? value)
    {
        var vote = question.Vote!;
        if (value == null) vote.Missing.Add(playerId);
        else vote.Given[playerId] = value;
        question.Waiting.Remove(playerId);
        _room.Log.Event(value == null ? $"{PlayerName(playerId)} didn't vote"
            : $"{PlayerName(playerId)} voted{(vote.Seen != VotesSeenEnum.AtOnce ? "" : vote.On != VoteOnEnum.YesOrNo ? $" for {vote.NameOf(_room, value)}" : value == "true" ? " yes" : " no")}");
        if (!vote.Open(question.Waiting)) question.Waiting.Clear();
    }

    /// <summary>A vote waits for a seat nobody plays (its player left, no bot plays on): nobody waits for that vote.</summary>
    public void VoteWithoutWhoLeft()
    {
        if (Current is not { Question: { Vote: not null } question } run) return;
        foreach (var player in question.Waiting.Where(_room.NobodyPlays).ToList())
            if (run.Question == question) AnswerFor(run, question, player);
        if (run.Question == null) Drive(run, singleStep: false, resuming: false);
    }

    /// <summary>The vote is over: everybody reads it, and its variable holds the result.</summary>
    private void Count(Question question)
    {
        var vote = question.Vote!;
        if (_room.GetVariable(vote.ResultId) is { } variable && Vote.Problem(variable, vote.On) == null)
            _room.VariableValues.Set(variable.Id, Card_Game_Engine.Engine.Variables.VariableStore.GameOwner, vote.StoredIn(variable));
        var votes = vote.Shown(_room, over: true);
        string Who(IEnumerable<int> players) => string.Join(", ", players.Select(PlayerName).DefaultIfEmpty("nobody"));
        var said = vote.Said(_room, question.Text);
        _room.Log.Event(said + (votes == null ? "" : vote.On == VoteOnEnum.YesOrNo ? $". Yes: {Who(votes.Where(v => v.Yes == true).Select(v => v.Player))}. No: {Who(votes.Where(v => v.Yes == false).Select(v => v.Player))}"
            : string.Concat(vote.Counts.Select(c => $". {vote.NameOf(_room, c.Value)}: {Who(vote.Voters.Where(p => vote.Given.GetValueOrDefault(p) == c.Value))}"))));
        if (_room.IsPretend || !vote.SayResult && votes == null) return;
        // Who voted what is a card in the middle for a moment, only the numbers a small message
        _room.PendingMessages.Add(new Engine.Actions.GameMessage(null, vote.SayResult ? said : question.Text,
            votes == null ? Engine.Actions.MessageStyleEnum.Toast : Engine.Actions.MessageStyleEnum.Splash, null, _room.MotionStep)
        {
            Vote = votes == null ? null : vote.On == VoteOnEnum.YesOrNo
                ? new VoteShown(question.Text, vote.SayResult ? vote.Result : null, vote.Yes, vote.No, votes)
                : new VoteShown(question.Text, null, 0, 0, votes)
                {
                    Outcome = vote.SayResult ? vote.Outcome(_room) : null,
                },
        });
    }
}
