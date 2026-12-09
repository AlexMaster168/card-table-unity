using System;
using System.Collections.Generic;

namespace CardGames.Core
{
    public enum Suit { Spades = 0, Clubs = 1, Diamonds = 2, Hearts = 3 }

    public enum BotLevel { Easy, Medium, Hard }

    /// <summary>Игральная карта. Ранг 2..14 (11 — валет, 12 — дама, 13 — король, 14 — туз).</summary>
    public readonly struct Card : IEquatable<Card>
    {
        public readonly Suit Suit;
        public readonly int Rank;

        public Card(Suit suit, int rank)
        {
            Suit = suit;
            Rank = rank;
        }

        public bool IsRed => Suit == Suit.Diamonds || Suit == Suit.Hearts;

        public bool Equals(Card other) => other.Suit == Suit && other.Rank == Rank;
        public override bool Equals(object obj) => obj is Card c && Equals(c);
        public override int GetHashCode() => (int)Suit * 100 + Rank;
        public static bool operator ==(Card a, Card b) => a.Equals(b);
        public static bool operator !=(Card a, Card b) => !a.Equals(b);
        public override string ToString() => CardUtil.RankName(Rank) + CardUtil.SuitSymbol(Suit);
    }

    public static class CardUtil
    {
        public static readonly Suit[] AllSuits = { Suit.Spades, Suit.Clubs, Suit.Diamonds, Suit.Hearts };

        public static string RankName(int rank)
        {
            switch (rank)
            {
                case 11: return "В";
                case 12: return "Д";
                case 13: return "К";
                case 14: return "Т";
                default: return rank.ToString();
            }
        }

        public static string SuitSymbol(Suit s)
        {
            switch (s)
            {
                case Suit.Spades: return "♠";
                case Suit.Clubs: return "♣";
                case Suit.Diamonds: return "♦";
                default: return "♥";
            }
        }

        public static string SuitName(Suit s)
        {
            switch (s)
            {
                case Suit.Spades: return "пики";
                case Suit.Clubs: return "трефы";
                case Suit.Diamonds: return "бубны";
                default: return "черви";
            }
        }

        public static List<Card> CreateDeck(int minRank)
        {
            var deck = new List<Card>();
            foreach (var s in AllSuits)
                for (int r = minRank; r <= 14; r++)
                    deck.Add(new Card(s, r));
            return deck;
        }

        public static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        public static string LevelName(BotLevel l)
        {
            switch (l)
            {
                case BotLevel.Easy: return "лёгкий";
                case BotLevel.Medium: return "средний";
                default: return "сложный";
            }
        }
    }
}
