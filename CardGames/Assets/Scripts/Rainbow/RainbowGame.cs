using System;
using System.Collections.Generic;
using System.Linq;
using CardGames.Core;

namespace CardGames.Rainbow
{
    /// <summary>
    /// «Радуга» — сбрасывалка с собственной цветной колодой (72 карты):
    /// 5 цветов × (числа 1–9, Пропуск, Разворот, +2, Дубль) + 4 «Радуги» + 3 «Бури».
    /// Кладём карту того же цвета или того же значения. Скинул все карты — вышел и занял место;
    /// игра идёт до последнего, кто остался с картами — проиграл.
    /// Пропуск — следующий пропускает ход; Разворот — смена направления;
    /// +2 — следующий берёт 2 (можно перебить своей +2, штраф копится);
    /// Дубль — сразу ходишь ещё раз; Радуга — заказ цвета; Буря — все соперники тянут по карте + заказ цвета.
    /// </summary>
    public enum RColor { Red, Yellow, Green, Blue, Purple, Wild }

    public enum RKind { Number, Skip, Reverse, Plus2, Double, Wild, Storm }

    public readonly struct RCard : IEquatable<RCard>
    {
        public readonly int Id;
        public readonly RColor Color;
        public readonly RKind Kind;
        public readonly int Number;

        public RCard(int id, RColor color, RKind kind, int number = 0)
        {
            Id = id;
            Color = color;
            Kind = kind;
            Number = number;
        }

        public bool IsWild => Kind == RKind.Wild || Kind == RKind.Storm;

        public string Symbol
        {
            get
            {
                switch (Kind)
                {
                    case RKind.Number: return Number.ToString();
                    case RKind.Skip: return "Ø";
                    case RKind.Reverse: return "↔";
                    case RKind.Plus2: return "+2";
                    case RKind.Double: return "×2";
                    case RKind.Wild: return "Р";
                    default: return "Б";
                }
            }
        }

        public string Title
        {
            get
            {
                switch (Kind)
                {
                    case RKind.Number: return Number.ToString();
                    case RKind.Skip: return "Пропуск";
                    case RKind.Reverse: return "Разворот";
                    case RKind.Plus2: return "+2";
                    case RKind.Double: return "Дубль";
                    case RKind.Wild: return "Радуга";
                    default: return "Буря";
                }
            }
        }

        public bool Equals(RCard o) => o.Id == Id;
        public override bool Equals(object obj) => obj is RCard c && Equals(c);
        public override int GetHashCode() => Id;
        public static bool operator ==(RCard a, RCard b) => a.Id == b.Id;
        public static bool operator !=(RCard a, RCard b) => a.Id != b.Id;
        public override string ToString() => IsWild ? $"«{Title}»" : $"«{Title}» ({RainbowUtil.ColorName(Color)})";
    }

    public static class RainbowUtil
    {
        public static readonly RColor[] Colors = { RColor.Red, RColor.Yellow, RColor.Green, RColor.Blue, RColor.Purple };

        public static string ColorName(RColor c)
        {
            switch (c)
            {
                case RColor.Red: return "красный";
                case RColor.Yellow: return "жёлтый";
                case RColor.Green: return "зелёный";
                case RColor.Blue: return "синий";
                case RColor.Purple: return "фиолетовый";
                default: return "любой";
            }
        }

        public static List<RCard> CreateDeck()
        {
            var deck = new List<RCard>();
            int id = 0;
            foreach (var c in Colors)
            {
                for (int n = 1; n <= 9; n++) deck.Add(new RCard(id++, c, RKind.Number, n));
                deck.Add(new RCard(id++, c, RKind.Skip));
                deck.Add(new RCard(id++, c, RKind.Reverse));
                deck.Add(new RCard(id++, c, RKind.Plus2));
                deck.Add(new RCard(id++, c, RKind.Double));
            }
            for (int i = 0; i < 4; i++) deck.Add(new RCard(id++, RColor.Wild, RKind.Wild));
            for (int i = 0; i < 3; i++) deck.Add(new RCard(id++, RColor.Wild, RKind.Storm));
            return deck;
        }
    }

    public enum RActionType { Play, Draw, Pass }

    public struct RAction
    {
        public RActionType Type;
        public RCard Card;
        public RColor ChosenColor;

        public static RAction Play(RCard c, RColor chosen) => new RAction { Type = RActionType.Play, Card = c, ChosenColor = chosen };
        public static RAction Play(RCard c) => new RAction { Type = RActionType.Play, Card = c, ChosenColor = c.Color };
        public static RAction Draw() => new RAction { Type = RActionType.Draw };
        public static RAction Pass() => new RAction { Type = RActionType.Pass };

        public bool SameAs(RAction o) =>
            o.Type == Type && (Type != RActionType.Play || (o.Card == Card && o.ChosenColor == ChosenColor));
    }

    public class RPlayer
    {
        public int Id;
        public string Name;
        public bool IsHuman;
        public BotLevel Level;
        /// <summary>Нажал «Последняя!» перед ходом, после которого останется одна карта.</summary>
        public bool AnnouncedLast;
        /// <summary>Скинул все карты и вышел из игры.</summary>
        public bool Out;
        public readonly List<RCard> Hand = new List<RCard>();
        public readonly HashSet<RColor> LacksColors = new HashSet<RColor>();
    }

    public class RainbowGame
    {
        public const int StartHand = 7;
        public const int DeckSize = 72;

        public readonly List<RPlayer> Players;
        public readonly List<RCard> DrawPile = new List<RCard>();
        public readonly List<RCard> DiscardPile = new List<RCard>();

        public RCard Top => DiscardPile[DiscardPile.Count - 1];
        public RColor CurrentColor { get; private set; }
        public int Current { get; private set; }
        public int Direction { get; private set; } = 1;
        public int PendingDraw { get; private set; }
        public bool DrewThisTurn { get; private set; }
        public RCard? DrawnCard { get; private set; }
        /// <summary>После «Дубля» игрок ходит ещё раз (без добора).</summary>
        public bool BonusPlay { get; private set; }
        public bool GameOver { get; private set; }
        /// <summary>Первый вышедший.</summary>
        public int Winner => FinishOrder.Count > 0 ? FinishOrder[0] : -1;
        /// <summary>Последний оставшийся с картами.</summary>
        public int Loser { get; private set; } = -1;
        /// <summary>Порядок мест: к концу игры — все игроки, от первого к последнему.</summary>
        public readonly List<int> FinishOrder = new List<int>();
        public int ActiveCount => Players.Count(x => !x.Out);

        public event Action<string> Log;
        public event Action<string> Sfx;

        readonly Random rng;
        int idleTurns;

        public RainbowGame(List<RPlayer> players, int seed)
        {
            Players = players;
            for (int i = 0; i < players.Count; i++) players[i].Id = i;
            rng = new Random(seed);

            var deck = RainbowUtil.CreateDeck();
            CardUtil.Shuffle(deck, rng);
            DrawPile.AddRange(deck);

            for (int r = 0; r < StartHand; r++)
                foreach (var p in Players)
                    p.Hand.Add(PopDraw());

            // стартовая карта — обычное число
            var first = PopDraw();
            while (first.Kind != RKind.Number)
            {
                DrawPile.Insert(rng.Next(DrawPile.Count), first);
                first = PopDraw();
            }
            DiscardPile.Add(first);
            CurrentColor = first.Color;
            Current = rng.Next(Players.Count);
        }

        RCard PopDraw()
        {
            var c = DrawPile[DrawPile.Count - 1];
            DrawPile.RemoveAt(DrawPile.Count - 1);
            return c;
        }

        RCard? DrawOne()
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

        public bool IsPlayable(RCard c)
        {
            if (PendingDraw > 0) return c.Kind == RKind.Plus2;
            if (c.IsWild) return true;
            if (c.Color == CurrentColor) return true;
            var top = Top;
            if (top.IsWild) return false;
            return top.Kind == RKind.Number
                ? c.Kind == RKind.Number && c.Number == top.Number
                : c.Kind == top.Kind;
        }

        /// <summary>Следующий по направлению игрок, ещё не вышедший из игры (вышедшие пропускаются).</summary>
        public int NextIndex(int from, int steps = 1)
        {
            int n = Players.Count, cur = from;
            for (int s = 0; s < steps; s++)
            {
                for (int k = 0; k < n; k++)
                {
                    cur = ((cur + Direction) % n + n) % n;
                    if (!Players[cur].Out) break;
                }
            }
            return cur;
        }

        public List<RAction> GetLegalActions(int p)
        {
            var res = new List<RAction>();
            if (GameOver || p != Current) return res;
            var hand = Players[p].Hand;

            if (BonusPlay)
            {
                foreach (var c in hand) if (IsPlayable(c)) AddPlays(res, c);
                res.Add(RAction.Pass());
                return res;
            }

            if (DrewThisTurn)
            {
                if (DrawnCard.HasValue && hand.Contains(DrawnCard.Value) && IsPlayable(DrawnCard.Value))
                    AddPlays(res, DrawnCard.Value);
                res.Add(RAction.Pass());
                return res;
            }

            foreach (var c in hand) if (IsPlayable(c)) AddPlays(res, c);
            if (CanDraw) res.Add(RAction.Draw());
            else if (res.Count == 0 || PendingDraw > 0) res.Add(RAction.Pass());
            return res;
        }

        static void AddPlays(List<RAction> res, RCard c)
        {
            if (c.IsWild)
                foreach (var col in RainbowUtil.Colors) res.Add(RAction.Play(c, col));
            else
                res.Add(RAction.Play(c));
        }

        public bool Apply(int p, RAction a)
        {
            if (!GetLegalActions(p).Any(x => x.SameAs(a))) return false;
            var pl = Players[p];

            switch (a.Type)
            {
                case RActionType.Play:
                {
                    idleTurns = 0;
                    BonusPlay = false;
                    pl.Hand.Remove(a.Card);
                    DiscardPile.Add(a.Card);
                    CurrentColor = a.Card.IsWild ? a.ChosenColor : a.Card.Color;
                    pl.LacksColors.Remove(CurrentColor);
                    Sfx?.Invoke("play");
                    Log?.Invoke(a.Card.IsWild
                        ? $"{pl.Name} кладёт {a.Card} и заказывает {RainbowUtil.ColorName(CurrentColor)}"
                        : $"{pl.Name} кладёт {a.Card}");

                    if (pl.Hand.Count == 0)
                    {
                        pl.Out = true;
                        FinishOrder.Add(p);
                        Log?.Invoke($"{pl.Name} скинул все карты — {FinishOrder.Count}-е место!");
                        Sfx?.Invoke("bito");
                        if (ActiveCount <= 1)
                        {
                            Finish();
                            return true;
                        }
                    }
                    else if (pl.Hand.Count == 1)
                    {
                        if (pl.AnnouncedLast)
                        {
                            Log?.Invoke($"{pl.Name}: «Последняя!»");
                            Sfx?.Invoke("transfer");
                        }
                        else
                        {
                            int got = 0;
                            for (int i = 0; i < 2; i++)
                            {
                                var pc = DrawOne();
                                if (pc.HasValue) { pl.Hand.Add(pc.Value); got++; }
                            }
                            Log?.Invoke($"{pl.Name} забыл сказать «Последняя!» — штраф +{got}");
                            Sfx?.Invoke("take");
                        }
                    }
                    pl.AnnouncedLast = false;

                    switch (a.Card.Kind)
                    {
                        case RKind.Plus2:
                            PendingDraw += 2;
                            Advance(1);
                            break;
                        case RKind.Skip:
                            Log?.Invoke($"{Players[NextIndex(p)].Name} пропускает ход");
                            Advance(2);
                            break;
                        case RKind.Reverse:
                            if (ActiveCount == 2 && !pl.Out)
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
                        case RKind.Double when pl.Out:
                            Advance(1);
                            break;
                        case RKind.Double:
                            DrewThisTurn = false;
                            DrawnCard = null;
                            BonusPlay = true;
                            Log?.Invoke($"{pl.Name} ходит ещё раз");
                            break;
                        case RKind.Storm:
                            foreach (var other in Players)
                            {
                                if (other == pl || other.Out) continue;
                                var c = DrawOne();
                                if (c.HasValue) other.Hand.Add(c.Value);
                                other.LacksColors.Clear();
                            }
                            Log?.Invoke("Буря! Все соперники тянут по карте");
                            Sfx?.Invoke("take");
                            Advance(1);
                            break;
                        default:
                            Advance(1);
                            break;
                    }
                    break;
                }

                case RActionType.Draw:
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
                        pl.LacksColors.Clear();
                        Sfx?.Invoke("take");
                        Advance(1);
                    }
                    else
                    {
                        var c = DrawOne();
                        if (!c.HasValue) { Advance(1); break; }
                        pl.Hand.Add(c.Value);
                        pl.LacksColors.Add(CurrentColor);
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

                case RActionType.Pass:
                    if (!BonusPlay) idleTurns++;
                    BonusPlay = false;
                    PendingDraw = 0;
                    Log?.Invoke($"{pl.Name} пасует");
                    Advance(1);
                    break;
            }

            if (!GameOver && idleTurns >= ActiveCount * 3 && !CanDraw)
            {
                Log?.Invoke("Ходить некому — места по числу карт на руках");
                Finish();
            }
            return true;
        }

        /// <summary>Конец игры: оставшиеся получают места по числу карт (меньше — выше).</summary>
        void Finish()
        {
            foreach (var x in Players.Where(x => !x.Out).OrderBy(x => x.Hand.Count))
                FinishOrder.Add(x.Id);
            GameOver = true;
            Loser = FinishOrder[FinishOrder.Count - 1];
            Log?.Invoke($"Последним остался {Players[Loser].Name}");
        }

        void Advance(int steps)
        {
            DrewThisTurn = false;
            DrawnCard = null;
            BonusPlay = false;
            Players[Current].AnnouncedLast = false;
            Current = NextIndex(Current, steps);
        }
    }
}
