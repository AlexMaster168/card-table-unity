using System;
using System.Collections.Generic;
using System.Linq;
using CardGames.Core;

namespace CardGames.Elevens
{
    /// <summary>
    /// «Одиннадцать» — пасьянс на колоде из 52 карт.
    /// На столе 9 открытых карт. Убираем пару карт с суммой 11 (туз = 1, 2–10 по номиналу)
    /// или тройку валет + дама + король. Освободившиеся места закрываются картами из колоды.
    /// Убрал все 52 карты — пасьянс сошёлся; ходов нет — не сошёлся.
    /// </summary>
    public class ElevensGame
    {
        public const int Slots = 9;

        public readonly Card?[] Layout = new Card?[Slots];
        public readonly List<Card> Stock = new List<Card>(); // последний элемент — верх
        public int Cleared { get; private set; }
        public bool GameOver { get; private set; }
        public bool Won { get; private set; }

        public event Action<string> Log;
        public event Action<string> Sfx;

        public ElevensGame(int seed)
        {
            var deck = CardUtil.CreateDeck(2);
            CardUtil.Shuffle(deck, new Random(seed));
            Stock.AddRange(deck);
            for (int i = 0; i < Slots; i++) Layout[i] = Pop();
            CheckEnd();
        }

        Card Pop()
        {
            var c = Stock[Stock.Count - 1];
            Stock.RemoveAt(Stock.Count - 1);
            return c;
        }

        public static bool IsFace(Card c) => c.Rank >= 11 && c.Rank <= 13;

        /// <summary>Очки карты для пары на 11: туз = 1, 2–10 по номиналу, картинки — 0 (в пары не идут).</summary>
        public static int Value(Card c) => c.Rank == 14 ? 1 : (c.Rank <= 10 ? c.Rank : 0);

        public bool IsValidSet(IList<int> slots)
        {
            if (GameOver || slots == null) return false;
            if (slots.Distinct().Count() != slots.Count) return false;
            if (slots.Any(i => i < 0 || i >= Slots || !Layout[i].HasValue)) return false;
            var cards = slots.Select(i => Layout[i].Value).ToList();
            if (cards.Count == 2)
                return !IsFace(cards[0]) && !IsFace(cards[1]) && Value(cards[0]) + Value(cards[1]) == 11;
            if (cards.Count == 3)
                return cards.Select(c => c.Rank).OrderBy(r => r).SequenceEqual(new[] { 11, 12, 13 });
            return false;
        }

        /// <summary>Может ли выбор ещё дорасти до правильного набора (для подсветки в UI).</summary>
        public bool IsPartialSet(IList<int> slots)
        {
            if (slots.Count == 0) return true;
            if (IsValidSet(slots)) return true;
            var cards = slots.Where(i => Layout[i].HasValue).Select(i => Layout[i].Value).ToList();
            if (cards.Count != slots.Count) return false;
            if (cards.All(IsFace)) return cards.Count < 3 && cards.Select(c => c.Rank).Distinct().Count() == cards.Count;
            return cards.Count == 1; // одна карта-число — ждём вторую
        }

        public List<int[]> AllMoves()
        {
            var res = new List<int[]>();
            for (int a = 0; a < Slots; a++)
                for (int b = a + 1; b < Slots; b++)
                    if (IsValidSet(new[] { a, b })) res.Add(new[] { a, b });
            var j = Enumerable.Range(0, Slots).Where(i => Layout[i]?.Rank == 11);
            var q = Enumerable.Range(0, Slots).Where(i => Layout[i]?.Rank == 12);
            var k = Enumerable.Range(0, Slots).Where(i => Layout[i]?.Rank == 13);
            foreach (int x in j)
                foreach (int y in q)
                    foreach (int z in k)
                        res.Add(new[] { x, y, z });
            return res;
        }

        public bool Remove(IList<int> slots)
        {
            if (!IsValidSet(slots)) return false;
            var names = string.Join(" + ", slots.Select(i => Layout[i].Value.ToString()));
            foreach (int i in slots)
            {
                Layout[i] = null;
                Cleared++;
            }
            Log?.Invoke($"Убрано: {names}");
            Sfx?.Invoke("bito");
            bool dealt = false;
            foreach (int i in slots.OrderBy(i => i))
                if (Stock.Count > 0)
                {
                    Layout[i] = Pop();
                    dealt = true;
                }
            if (dealt) Sfx?.Invoke("deal");
            CheckEnd();
            return true;
        }

        void CheckEnd()
        {
            if (Layout.All(c => !c.HasValue) && Stock.Count == 0)
            {
                GameOver = true;
                Won = true;
                Log?.Invoke("Пасьянс сошёлся!");
                return;
            }
            if (AllMoves().Count == 0)
            {
                GameOver = true;
                Won = false;
                Log?.Invoke("Ходов больше нет");
            }
        }
    }
}
