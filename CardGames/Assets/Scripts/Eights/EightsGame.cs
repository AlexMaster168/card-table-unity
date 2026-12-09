using System;
using System.Collections.Generic;
using System.Linq;
using CardGames.Core;

namespace CardGames.Eights
{
    /// <summary>
    /// «Восьмёрки» — сбрасывалка на колоде из 52 карт.
    /// Кладём карту той же масти или того же ранга. Кто первый скинул всё — победил.
    /// 8 — любая масть по выбору, 2 — следующий берёт 2 (двойки складываются),
    /// Т — следующий пропускает ход, Д — смена направления.
    /// </summary>
    public enum EightsActionType { Play, Draw, Pass }

    public struct EightsAction
    {
        public EightsActionType Type;
        public Card Card;
        public Suit ChosenSuit;

        public static EightsAction Play(Card c, Suit chosen) => new EightsAction { Type = EightsActionType.Play, Card = c, ChosenSuit = chosen };
        public static EightsAction Play(Card c) => new EightsAction { Type = EightsActionType.Play, Card = c, ChosenSuit = c.Suit };
        public static EightsAction Draw() => new EightsAction { Type = EightsActionType.Draw };
        public static EightsAction Pass() => new EightsAction { Type = EightsActionType.Pass };

        public bool SameAs(EightsAction o) =>
            o.Type == Type && (Type != EightsActionType.Play || (o.Card == Card && o.ChosenSuit == ChosenSuit));
    }

    public class EightsPlayer
    {
        public int Id;
        public string Name;
        public bool IsHuman;
        public BotLevel Level;
        public readonly List<Card> Hand = new List<Card>();
        /// <summary>Масти, которых у игрока, судя по его ходам, нет (публичная информация).</summary>
        public readonly HashSet<Suit> LacksSuits = new HashSet<Suit>();
    }

    public class EightsGame
    {
        public const int StartHand = 7;

        public readonly List<EightsPlayer> Players;
        public readonly List<Card> DrawPile = new List<Card>();
        public readonly List<Card> DiscardPile = new List<Card>();

        public Card Top => DiscardPile[DiscardPile.Count - 1];
        public Suit CurrentSuit { get; private set; }
        public int Current { get; private set; }
        public int Direction { get; private set; } = 1;
        public int PendingDraw { get; private set; }
        public bool DrewThisTurn { get; private set; }
        public Card? DrawnCard { get; private set; }
        public bool GameOver { get; private set; }
        public int Winner { get; private set; } = -1;
        public int TurnCount { get; private set; }

        public event Action<string> Log;
        public event Action<string> Sfx;

        readonly Random rng;
        int idleTurns; // защита от вечного «пасa», когда колода кончилась и ходить нечем

        public EightsGame(List<EightsPlayer> players, int seed)
        {
            Players = players;
            for (int i = 0; i < players.Count; i++) players[i].Id = i;
            rng = new Random(seed);

            var deck = CardUtil.CreateDeck(2);
            CardUtil.Shuffle(deck, rng);
            DrawPile.AddRange(deck);

            for (int r = 0; r < StartHand; r++)
                foreach (var p in Players)
                    p.Hand.Add(PopDraw());

            // Первая карта — не восьмёрка
            var first = PopDraw();
            while (first.Rank == 8)
            {
                DrawPile.Insert(rng.Next(DrawPile.Count), first);
                first = PopDraw();
            }
            DiscardPile.Add(first);
            CurrentSuit = first.Suit;
            Current = rng.Next(Players.Count);
        }

        Card PopDraw()
        {
            var c = DrawPile[DrawPile.Count - 1];
            DrawPile.RemoveAt(DrawPile.Count - 1);
            return c;
        }

        Card? DrawOne()
        {
            if (DrawPile.Count == 0)
            {
                if (DiscardPile.Count <= 1) return null;
                var top = Top;
                DiscardPile.RemoveAt(DiscardPile.Count - 1);
                DrawPile.AddRange(DiscardPile);
                DiscardPile.Clear();
                DiscardPile.Add(top);
                CardUtil.Shuffle(DrawPile, rng);
                Log?.Invoke("Сброс перемешан в колоду");
            }
            return PopDraw();
        }

        public bool CanDraw => DrawPile.Count > 0 || DiscardPile.Count > 1;

        public bool IsPlayable(Card c)
        {
            if (PendingDraw > 0) return c.Rank == 2;
            return c.Rank == 8 || c.Suit == CurrentSuit || c.Rank == Top.Rank;
        }

        public int NextIndex(int from, int steps = 1)
        {
            int n = Players.Count;
            return (((from + Direction * steps) % n) + n) % n;
        }

        public List<EightsAction> GetLegalActions(int p)
        {
            var res = new List<EightsAction>();
            if (GameOver || p != Current) return res;
            var hand = Players[p].Hand;

            if (DrewThisTurn)
            {
                if (DrawnCard.HasValue && hand.Contains(DrawnCard.Value) && IsPlayable(DrawnCard.Value))
                    AddPlays(res, DrawnCard.Value);
                res.Add(EightsAction.Pass());
                return res;
            }

            foreach (var c in hand)
                if (IsPlayable(c)) AddPlays(res, c);

            if (CanDraw) res.Add(EightsAction.Draw());
            else if (res.Count == 0 || PendingDraw > 0) res.Add(EightsAction.Pass());
            return res;
        }

        static void AddPlays(List<EightsAction> res, Card c)
        {
            if (c.Rank == 8)
                foreach (var s in CardUtil.AllSuits) res.Add(EightsAction.Play(c, s));
            else
                res.Add(EightsAction.Play(c));
        }

        public bool Apply(int p, EightsAction a)
        {
            if (!GetLegalActions(p).Any(x => x.SameAs(a))) return false;
            var pl = Players[p];
            TurnCount++;

            switch (a.Type)
            {
                case EightsActionType.Play:
                {
                    idleTurns = 0;
                    pl.Hand.Remove(a.Card);
                    DiscardPile.Add(a.Card);
                    CurrentSuit = a.Card.Rank == 8 ? a.ChosenSuit : a.Card.Suit;
                    pl.LacksSuits.Remove(a.Card.Suit);
                    Sfx?.Invoke("play");
                    Log?.Invoke(a.Card.Rank == 8
                        ? $"{pl.Name} кладёт {a.Card} и заказывает {CardUtil.SuitName(CurrentSuit)} {CardUtil.SuitSymbol(CurrentSuit)}"
                        : $"{pl.Name} кладёт {a.Card}");

                    if (pl.Hand.Count == 0)
                    {
                        GameOver = true;
                        Winner = p;
                        Log?.Invoke($"{pl.Name} скинул все карты и победил!");
                        return true;
                    }
                    if (pl.Hand.Count == 1) Log?.Invoke($"{pl.Name}: последняя карта!");

                    switch (a.Card.Rank)
                    {
                        case 2:
                            PendingDraw += 2;
                            Advance(1);
                            break;
                        case 14:
                            Log?.Invoke($"{Players[NextIndex(p)].Name} пропускает ход");
                            Advance(2);
                            break;
                        case 12:
                            if (Players.Count == 2)
                            {
                                Log?.Invoke($"{pl.Name} ходит ещё раз");
                                Advance(2);
                            }
                            else
                            {
                                Direction = -Direction;
                                Log?.Invoke("Направление изменилось");
                                Advance(1);
                            }
                            break;
                        default:
                            Advance(1);
                            break;
                    }
                    break;
                }

                case EightsActionType.Draw:
                    if (PendingDraw > 0)
                    {
                        int got = 0;
                        for (int i = 0; i < PendingDraw; i++)
                        {
                            var c = DrawOne();
                            if (!c.HasValue) break;
                            pl.Hand.Add(c.Value);
                            got++;
                        }
                        Log?.Invoke($"{pl.Name} берёт {got} карт(ы)");
                        PendingDraw = 0;
                        pl.LacksSuits.Clear();
                        Sfx?.Invoke("take");
                        Advance(1);
                    }
                    else
                    {
                        var c = DrawOne();
                        if (!c.HasValue) { Advance(1); break; }
                        pl.Hand.Add(c.Value);
                        pl.LacksSuits.Add(CurrentSuit);
                        Sfx?.Invoke("deal");
                        Log?.Invoke($"{pl.Name} тянет карту");
                        if (IsPlayable(c.Value))
                        {
                            DrewThisTurn = true;
                            DrawnCard = c.Value;
                        }
                        else
                        {
                            idleTurns++;
                            Advance(1);
                        }
                    }
                    break;

                case EightsActionType.Pass:
                    idleTurns++;
                    PendingDraw = 0;
                    Log?.Invoke($"{pl.Name} пасует");
                    Advance(1);
                    break;
            }

            if (!GameOver && idleTurns >= Players.Count * 3 && !CanDraw)
            {
                // все застряли — побеждает тот, у кого меньше карт
                GameOver = true;
                Winner = Players.OrderBy(x => x.Hand.Count).First().Id;
                Log?.Invoke($"Ходить некому. Меньше всего карт у {Players[Winner].Name} — победа!");
            }
            return true;
        }

        void Advance(int steps)
        {
            DrewThisTurn = false;
            DrawnCard = null;
            Current = NextIndex(Current, steps);
        }
    }
}
