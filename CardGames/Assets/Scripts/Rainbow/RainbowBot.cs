using System;
using System.Linq;
using CardGames.Core;

namespace CardGames.Rainbow
{
    /// <summary>
    /// Лёгкий — случайная подходящая карта.
    /// Средний — бережёт «Радугу»/«Бурю», держит самый частый цвет, «Дубль» играет, когда есть продолжение.
    /// Сложный — плюс помнит, каких цветов нет у соседа, бьёт +2/Пропуском и «Бурей» почти победивших,
    /// разворачивается от лидера.
    /// </summary>
    public static class RainbowBot
    {
        public static RAction Choose(RainbowGame g, int me, BotLevel level, Random rng)
        {
            var legal = g.GetLegalActions(me);
            if (legal.Count == 0) throw new InvalidOperationException("Нет доступных ходов");
            var plays = legal.Where(a => a.Type == RActionType.Play).ToList();
            var fallback = legal.Any(a => a.Type == RActionType.Draw) ? RAction.Draw() : RAction.Pass();
            if (plays.Count == 0) return fallback;

            if (level == BotLevel.Easy)
            {
                g.Players[me].AnnouncedLast = hand0(g, me) == 2 && ShouldAnnounce(level, rng);
                if (g.PendingDraw > 0 && rng.NextDouble() < 0.4) return fallback;
                if (g.BonusPlay && rng.NextDouble() < 0.3) return RAction.Pass();
                return plays[rng.Next(plays.Count)];
            }

            bool hard = level == BotLevel.Hard;
            var hand = g.Players[me].Hand;
            int n = g.Players.Count;
            int active = g.ActiveCount;
            int minOpp = g.Players.Where(p => p.Id != me && !p.Out).Min(p => p.Hand.Count);

            RAction best = plays[0];
            double bestScore = double.MinValue;
            foreach (var a in plays)
            {
                var c = a.Card;
                var rest = hand.Where(x => x != c).ToList();
                double score = rest.Count(x => !x.IsWild && x.Color == a.ChosenColor);

                if (c.IsWild)
                {
                    if (rest.Count > 1) score -= 5;
                    if (rest.Count > 0 && !rest.Any(x => x.Color == a.ChosenColor)) score -= 3;
                    if (c.Kind == RKind.Storm) score += minOpp <= 2 ? 5 : 0.5;
                }

                int dir = g.Direction;
                if (c.Kind == RKind.Reverse && active > 2) dir = -dir;
                int next = me;
                do next = (((next + dir) % n) + n) % n; while (g.Players[next].Out && next != me);
                int nextCards = g.Players[next].Hand.Count;

                if (c.Kind == RKind.Plus2) score += nextCards <= 3 ? 4 : 1;
                if (c.Kind == RKind.Skip) score += nextCards <= 3 ? 3 : 0.5;
                if (c.Kind == RKind.Double)
                    score += rest.Any(x => x.IsWild || x.Color == c.Color) ? 3 : -2;

                if (hard)
                {
                    if (g.Players[next].LacksColors.Contains(a.ChosenColor)) score += 2.5;
                    // запас ходов: карты того же значения сыграем при любом цвете
                    if (!c.IsWild)
                        score += 0.6 * rest.Count(x => !x.IsWild && x.Color != a.ChosenColor &&
                            (c.Kind == RKind.Number ? x.Kind == RKind.Number && x.Number == c.Number : x.Kind == c.Kind));
                    // «Дубль» с продолжением = минус две карты за ход
                    bool extraTurn = c.Kind == RKind.Double ||
                                     (active == 2 && (c.Kind == RKind.Skip || c.Kind == RKind.Reverse));
                    if (extraTurn && rest.Any(x => !x.IsWild && x.Color == c.Color)) score += 2.5;
                    // вдвоём +2 тоже бьёт по единственному сопернику — отдаём сразу
                    if (active == 2 && c.Kind == RKind.Plus2) score += 1.5;
                    if (c.Kind == RKind.Reverse && active > 2)
                    {
                        int oldNext = g.NextIndex(me);
                        score += g.Players[oldNext].Hand.Count < nextCards ? 2.5 : -1;
                    }
                    if (rest.Count == 1 && rest[0].IsWild) score += 3;
                    if (c.Kind == RKind.Number) score += c.Number * 0.03;
                }
                else
                {
                    score += rng.NextDouble() * 1.5;
                }

                if (score > bestScore) { bestScore = score; best = a; }
            }

            g.Players[me].AnnouncedLast = hand.Count == 2 && ShouldAnnounce(level, rng);

            // в бонусном ходу не тратим джокеры зря
            if (g.BonusPlay && bestScore < 0) return RAction.Pass();
            return best;
        }

        static int hand0(RainbowGame g, int me) => g.Players[me].Hand.Count;

        /// <summary>Не забыть крикнуть «Последняя!»: лёгкий забывает часто, средний иногда, сложный никогда.</summary>
        public static bool ShouldAnnounce(BotLevel level, Random rng)
        {
            switch (level)
            {
                case BotLevel.Easy: return rng.NextDouble() > 0.35;
                case BotLevel.Medium: return rng.NextDouble() > 0.1;
                default: return true;
            }
        }
    }
}
