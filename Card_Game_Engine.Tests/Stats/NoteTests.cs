using Card_Game_Engine.Models.Global;
using Card_Game_Engine.Services.Stats;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.62: "Send a note".</summary>
public class NoteTests
{
    private static List<NoteRow> Notes(StatsBench at) => at.Stats.Read(d => d.Notes())!;

    private static SentNotes Taking(StatsBench at)
    {
        at.Switches.SwitchNotes(true);
        return new SentNotes(at.Stats, at.Switches, at.Clock);
    }

    [Fact]
    public void A_note_is_kept_as_it_was_written_without_who_wrote_it()
    {
        using var at = new StatsBench();
        var notes = Taking(at);
        const string text = "The Finish button did nothing.\nI pressed it twice!  Write to me: ada@example.org";
        Assert.Equal(NoteAnswerEnum.Kept, notes.Add("198.51.100.77", new SentNote($"  {text}\n", "play", "Quick One", true)));
        var note = Assert.Single(Notes(at));
        Assert.Equal(new NoteRow(note.Id, at.Clock.Unix, text, "play", "Quick One", true, AppVersion.Now, false), note);
        Assert.DoesNotContain("198.51.100.77", at.Written());
        Assert.Equal(1, at.Stats.Read(d => d.OpenNotes()));

        at.Stats.Change(d => d.NoteIsDone(note.Id, true));
        Assert.Equal((0, true), (at.Stats.Read(d => d.OpenNotes()), Assert.Single(Notes(at)).Done));
        at.Stats.Change(d => d.DeleteNote(note.Id));
        Assert.Empty(Notes(at));
    }

    [Fact]
    public void A_key_that_slipped_in_is_taken_out()
    {
        using var at = new StatsBench();
        Taking(at).Add("a", new SentNote("My key sk-ant-api03-Made_up-0123456789 doesn't work", "create", "AIzaMade_up-0123456789", false));
        var note = Assert.Single(Notes(at));
        Assert.Equal(("My key [left out] doesn't work", "[left out]"), (note.Text, note.Game));
    }

    [Fact]
    public void Notes_are_off_until_the_owner_wants_them()
    {
        using var at = new StatsBench();
        at.Stats.Read(_ => 0);
        var notes = new SentNotes(at.Stats, at.Switches, at.Clock);
        NoteAnswerEnum Send() => notes.Add("a", new SentNote("Hello", "home", null, false));
        Assert.Equal((false, NoteAnswerEnum.Off), (at.Switches.Now.Notes, Send()));
        at.Switches.SwitchNotes(true);
        Assert.Equal(NoteAnswerEnum.Kept, Send());
        Assert.True(at.Hub.All.Last(s => s.Method == "ReceiveAppState").What is AppState { Notes: true });
        at.Switches.SwitchNotes(false);
        Assert.Equal(NoteAnswerEnum.Off, Send());
        Assert.Single(Notes(at));
    }

    [Fact]
    public void A_note_is_short_and_seldom()
    {
        using var at = new StatsBench();
        var notes = Taking(at);
        NoteAnswerEnum Send(string? text, string address = "a", string? page = "home", string? game = null) => notes.Add(address, new SentNote(text, page, game, false));
        Assert.Equal(NoteAnswerEnum.Empty, Send(" \n "));
        Assert.Equal(NoteAnswerEnum.Empty, Send(null));
        Assert.Equal(NoteAnswerEnum.TooLong, Send(new string('x', SentNotes.LongestNote + 1)));
        // (what is refused doesn't count)
        Assert.Equal(NoteAnswerEnum.Kept, Send(new string('x', SentNotes.LongestNote), page: "no such page", game: new string('g', 500)));
        Assert.Equal(("home", AppProblems.LongestTitle), (Notes(at)[0].Page, Notes(at)[0].Game!.Length));
        for (var i = 1; i < SentNotes.MostADay; i++) Assert.Equal(NoteAnswerEnum.Kept, Send($"{i}"));
        Assert.Equal(NoteAnswerEnum.TooMany, Send("one more"));
        Assert.Equal(NoteAnswerEnum.Kept, Send("somebody else", "b"));
        at.Clock.Goes(TimeSpan.FromDays(1));
        Assert.Equal(NoteAnswerEnum.Kept, Send("tomorrow"));
    }

    /// <summary>The done ones go first, then the oldest; and all of them after 400 days.</summary>
    [Fact]
    public void Notes_do_not_pile_up()
    {
        using var at = new StatsBench();
        at.Stats.Change(d =>
        {
            for (var i = 0; i < StatsDatabase.MostNotes; i++) d.Add(new NoteRow(0, at.Clock.Unix, $"note {i}", "home", null, false, "0.62", false));
        });
        at.Stats.Change(d => d.NoteIsDone(Notes(at)[0].Id, true));
        var notes = Taking(at);
        notes.Add("a", new SentNote("first more", "home", null, false));
        Assert.Equal((StatsDatabase.MostNotes, "first more", "note 0"), (Notes(at).Count, Notes(at)[0].Text, Notes(at)[^1].Text));
        Assert.DoesNotContain(Notes(at), n => n.Done);
        notes.Add("a", new SentNote("second more", "home", null, false));
        Assert.Equal("note 1", Notes(at)[^1].Text);

        at.Stats.Change(d => d.Forget(at.Clock.Unix + 1));
        Assert.Empty(Notes(at));
    }
}
