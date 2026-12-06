using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global;

public class Constants
{
    public static readonly List<Card> DistinctCards = new List<Card>()
    {
        new Card(1, 1, (int)SuitEnum.Hearts),
        new Card(2, 2, (int)SuitEnum.Hearts),
        new Card(3, 3, (int)SuitEnum.Hearts),
        new Card(4, 4, (int)SuitEnum.Hearts),
        new Card(5, 5, (int)SuitEnum.Hearts),
        new Card(6, 6, (int)SuitEnum.Hearts),
        new Card(7, 7, (int)SuitEnum.Hearts),
        new Card(8, 8, (int)SuitEnum.Hearts),
        new Card(9, 9, (int)SuitEnum.Hearts),
        new Card(10, 10, (int)SuitEnum.Hearts),
        new Card(11, 11, (int)SuitEnum.Hearts),
        new Card(12, 12, (int)SuitEnum.Hearts),
        new Card(13, 13, (int)SuitEnum.Hearts),
        new Card(14, 1, (int)SuitEnum.Diamonds),
        new Card(15, 2, (int)SuitEnum.Diamonds),
        new Card(16, 3, (int)SuitEnum.Diamonds),
        new Card(17, 4, (int)SuitEnum.Diamonds),
        new Card(18, 5, (int)SuitEnum.Diamonds),
        new Card(19, 6, (int)SuitEnum.Diamonds),
        new Card(20, 7, (int)SuitEnum.Diamonds),
        new Card(21, 8, (int)SuitEnum.Diamonds),
        new Card(22, 9, (int)SuitEnum.Diamonds),
        new Card(23, 10, (int)SuitEnum.Diamonds),
        new Card(24, 11, (int)SuitEnum.Diamonds),
        new Card(25, 12, (int)SuitEnum.Diamonds),
        new Card(26, 13, (int)SuitEnum.Diamonds),
        new Card(27, 1, (int)SuitEnum.Clubs),
        new Card(28, 2, (int)SuitEnum.Clubs),
        new Card(29, 3, (int)SuitEnum.Clubs),
        new Card(30, 4, (int)SuitEnum.Clubs),
        new Card(31, 5, (int)SuitEnum.Clubs),
        new Card(32, 6, (int)SuitEnum.Clubs),
        new Card(33, 7, (int)SuitEnum.Clubs),
        new Card(34, 8, (int)SuitEnum.Clubs),
        new Card(35, 9, (int)SuitEnum.Clubs),
        new Card(36, 10, (int)SuitEnum.Clubs),
        new Card(37, 11, (int)SuitEnum.Clubs),
        new Card(38, 12, (int)SuitEnum.Clubs),
        new Card(39, 13, (int)SuitEnum.Clubs),
        new Card(40, 1, (int)SuitEnum.Spades),
        new Card(41, 2, (int)SuitEnum.Spades),
        new Card(42, 3, (int)SuitEnum.Spades),
        new Card(43, 4, (int)SuitEnum.Spades),
        new Card(44, 5, (int)SuitEnum.Spades),
        new Card(45, 6, (int)SuitEnum.Spades),
        new Card(46, 7, (int)SuitEnum.Spades),
        new Card(47, 8, (int)SuitEnum.Spades),
        new Card(48, 9, (int)SuitEnum.Spades),
        new Card(49, 10, (int)SuitEnum.Spades),
        new Card(50, 11, (int)SuitEnum.Spades),
        new Card(51, 12, (int)SuitEnum.Spades),
        new Card(52, 13, (int)SuitEnum.Spades)
    };
}