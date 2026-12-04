using Card_Game_Engine.Functions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>Card Moved's Card Count: an exact number, or 0 for any number (v0.35: a book of 4, a hand-over).</summary>
public class CardMovedTests
{
    private static List<GridItem> Cells(params int[] counts) => counts.Select((n, i) => new GridItem(i)
    {
        Cards = Enumerable.Range(0, n).Select(_ => new Card()).ToList(),
    }).ToList();

    [Fact]
    public void Card_count_is_exact_and_zero_means_any_number()
    {
        var before = Cells(5, 0);
        var after = Cells(1, 4);
        Assert.False(TriggerFunctions.IsCardMoved(before, after, null, 1, 1));
        Assert.True(TriggerFunctions.IsCardMoved(before, after, null, 1, 4));
        Assert.True(TriggerFunctions.IsCardMoved(before, after, 0, 1, 0));
        Assert.False(TriggerFunctions.IsCardMoved(before, before, null, 1, 0)); // nothing moved
    }
}
