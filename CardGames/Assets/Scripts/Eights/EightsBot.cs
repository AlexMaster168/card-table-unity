using System;
using System.Collections.Generic;
using System.Linq;
using CardGames.Core;

namespace CardGames.Eights
{
    /// <summary>
    /// Лёгкий — случайная подходящая карта, масть наугад.
    /// Средний — бережёт восьмёрки, держит масть, которой больше всего на руке.
    /// Сложный — плюс давит двойками/тузами того, кто близок к победе,
    /// заказывает масть, которой у следующего игрока нет, использует смену направления.
    /// </summary>
    public static class EightsBot
    {
        public static EightsAction Choose(EightsGame g, int me, BotLevel level, Random rng)
        {
            var legal = g.GetLegalActions(me);
            if (legal.Count == 0) throw new InvalidOperationException("Нет доступных ходов");
            var plays = legal.Where(a => a.Type == EightsActionType.Play).ToList();
            var fallback = legal.Any(a => a.Type == EightsActionType.Draw) ? EightsAction.Draw() : EightsAction.Pass();

            if (plays.Count == 0) return fallback;

            if (level == BotLevel.Easy)
            {
                if (g.PendingDraw > 0 && rng.NextDouble() < 0.4) return fallback;
                return plays[rng.Next(plays.Count)];
            }

            bool hard = level == BotLevel.Hard;
            var hand = g.Players[me].Hand;
            int n = g.Players.Count;

            EightsAction best = plays[0];
            double bestScore = double.MinValue;
            foreach (var a in plays)
            {
                var c = a.Card;
                var rest = hand.Where(x => x != c).ToList();
                double score = 0;

                // держим масть, которой у нас много
                score += rest.Count(x => x.Suit == a.ChosenSuit && x.Rank != 8) * 1.0;

                if (c.Rank == 8)
                {
                    if (rest.Count > 1) score -= 6;  // восьмёрку бережём
                    // масть заказываем только ту, что есть на руке
                    if (rest.Count > 0 && !rest.Any(x => x.Suit == a.ChosenSuit)) score -= 3;
                }

                int dir = g.Direction;
                if (c.Rank == 12 && n > 2) dir = -dir;
                int next = (((me + dir) % n) + n) % n;
                int nextCards = g.Players[next].Hand.Count;

                if (c.Rank == 2) score += nextCards <= 3 ? 4 : 1;
                if (c.Rank == 14) score += nextCards <= 3 ? 3 : 0.5;

                if (hard)
                {
                    if (g.Players[next].LacksSuits.Contains(a.ChosenSuit)) score += 2.5;
                    if (c.Rank == 12 && n > 2)
                    {
                        int oldNext = (((me + g.Direction) % n) + n) % n;
                        // разворачиваемся от того, кто близок к победе
                        score += g.Players[oldNext].Hand.Count < nextCards ? 2.5 : -1;
                    }
                    if (rest.Count == 1 && rest[0].Rank == 8) score += 3; // закончим восьмёркой
                    score += c.Rank * 0.03; // крупные сбрасываем раньше
                }
                else
                {
                    score += rng.NextDouble() * 1.5;
                }

                if (score > bestScore) { bestScore = score; best = a; }
            }
            return best;
        }
    }
}
