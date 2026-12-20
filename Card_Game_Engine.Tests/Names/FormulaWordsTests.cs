using System.Reflection;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Tests.Names;

/// <summary>
/// v0.51 (layer 2): the one list of formula words says something about every word the engine reads, and nothing it
/// doesn't, so the Formula words page, the list as you type and the hover notes can't drift from the engine.
/// </summary>
public class FormulaWordsTests
{
    [Fact]
    public void Every_word_is_in_at_least_one_place_of_the_page_filters()
    {
        // v0.53 (l-v052-leftovers 13): the page filters by place, read from each word's Where sentence
        Assert.All(FormulaWords.All, w => Assert.True(w.Places.Count > 0, $"{w.Word} ({w.Group}): \"{w.Where}\" names no place"));
    }

    [Fact]
    public void Every_function_the_engine_works_out_is_listed_and_no_other()
    {
        var listed = FormulaWords.In(WordGroup.Function).Select(w => w.Word).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(Expression.BuiltInFunctions.OrderBy(w => w), listed.OrderBy(w => w));
    }

    [Fact]
    public void Every_list_word_the_engine_works_out_is_listed_and_no_other()
    {
        var listed = FormulaWords.In(WordGroup.List).Select(w => w.Word).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(Expression.ListWordNames.OrderBy(w => w, StringComparer.OrdinalIgnoreCase),
            listed.OrderBy(w => w, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_words_a_name_cannot_be_are_the_listed_ones()
    {
        // The parser keeps its own set (it is read before the triggers are known); it must say the same as the list
        var keywords = (HashSet<string>)typeof(Expression).GetField("Keywords", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        Assert.Equal(FormulaWords.Reserved.OrderBy(w => w), keywords.OrderBy(w => w), StringComparer.OrdinalIgnoreCase);
        Assert.True(Expression.LanguageWords.SetEquals(FormulaWords.Reserved.Append("top")));
    }

    [Fact]
    public void Each_trigger_word_comes_from_its_trigger()
    {
        var moved = FormulaWords.Of("moved", WordGroup.Rule);
        Assert.NotNull(moved);
        Assert.Contains("Card Moved", moved!.Where);
        Assert.Equal("moved.first.Cost", moved.Example);
        Assert.NotNull(FormulaWords.Of("changed", WordGroup.Rule));
    }

    [Fact]
    public void Every_word_says_what_it_is_where_and_gives_an_example()
    {
        foreach (var word in FormulaWords.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(word.Note), word.Word);
            Assert.False(string.IsNullOrWhiteSpace(word.What), word.Word);
            Assert.False(string.IsNullOrWhiteSpace(word.Where), word.Word);
            Assert.False(string.IsNullOrWhiteSpace(word.Example), word.Word);
        }
    }

    [Fact]
    public void Every_example_reads_as_a_formula()
    {
        // (players and sides named in examples are plain words; every example must at least be written right)
        foreach (var word in FormulaWords.All.Where(w => w.Group != WordGroup.Sign || w.Word.All(char.IsLetter)))
        {
            var problem = Record.Exception(() => Expression.Check(word.Example, null, Array.Empty<string>(), new[] { "c", "p" }));
            Assert.True(problem == null, $"{word.Word}: {word.Example}: {problem?.Message}");
        }
    }
}
