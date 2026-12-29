using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Cells;

/// <summary>
/// v0.61: a card with nothing behind it (<see cref="BehindCard.Nothing"/>) that lies on a neat pile shows the card under it, and
/// so on down to the first card that hides the rest: a chess piece on its square, a coin on a card. Which cards of a pile a
/// player sees is asked in one place, <see cref="Room.ShownPlaces"/>: the board, the bots' memory and the guards against telling
/// a secret all go by it. Spread-out cells don't need it, they show their cards anyway.
/// </summary>
public static class SeeThrough
{
    /// <summary>The most cards of one pile that are seen through each other.</summary>
    public const int Most = 8;

    /// <summary>
    /// What lies under the card shows through it for who sees it like this. Of a face-down card only when the game's backs are
    /// nothing at all: a back that is a picture may be another one on a player's own screen, and then it covers the pile.
    /// </summary>
    public static bool Is(Card card, bool faceUp, GamePictures? pictures) =>
        faceUp ? (card.Behind ?? pictures?.Behind) == BehindCard.Nothing : NoBacks(pictures);

    /// <summary>The same, however the card lies: whether anybody may see through it.</summary>
    public static bool May(Card card, GamePictures? pictures) => Is(card, true, pictures) || NoBacks(pictures);

    /// <summary>
    /// The card's face is a name, or a rank and suit. On another one neither could be read, so that is as far as a player sees:
    /// words lie on pictures, never on words. (The page's cardPicture says the same: "own" is a picture.)
    /// </summary>
    public static bool IsWords(Card card, GamePictures? pictures)
    {
        var face = card.Face?.Trim() ?? "";
        if (face.StartsWith("std:")) return true;
        if (face.StartsWith("pic:") && pictures?.Items.ContainsKey(face[4..]) == true) return false;
        return card.ShowName ?? pictures?.ShowName ?? true;
    }

    /// <summary>
    /// How many of a pile's cards, from the top, a viewer sees; <paramref name="faceUp"/> says which ones face up. A face-down
    /// card that lets the ones under it show has no back to see itself: with nothing seen under it, it is left out.
    /// </summary>
    public static int Shown(IReadOnlyList<Card> cards, GamePictures? pictures, Func<Card, bool> faceUp)
    {
        var words = false;
        var seen = 1;
        for (var place = 0; place < cards.Count && place < Most; place++)
        {
            var up = faceUp(cards[place]);
            if (up && IsWords(cards[place], pictures))
            {
                if (words) return seen;
                words = true;
            }

            if (!Is(cards[place], up, pictures)) return place + 1;
            if (up) seen = place + 1;
        }

        return seen;
    }

    /// <summary>The most of a pile's cards anybody may see now (those whose values are worked out).</summary>
    public static int MayShow(IReadOnlyList<Card> cards, GamePictures? pictures)
    {
        var most = Math.Min(cards.Count, Most);
        for (var place = 0; place < most; place++)
            if (!May(cards[place], pictures)) return place + 1;
        return most;
    }

    private static bool NoBacks(GamePictures? pictures) =>
        pictures?.Back == BehindCard.Nothing && !pictures.Items.ContainsKey(BehindCard.Nothing);
}
