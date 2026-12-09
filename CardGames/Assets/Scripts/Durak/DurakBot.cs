using System;
using System.Collections.Generic;
using System.Linq;
using CardGames.Core;

namespace CardGames.Durak
{
    /// <summary>
    /// Боты для дурака.
    /// Лёгкий — случайные ходы, часто берёт и подкидывает невпопад.
    /// Средний — играет младшими картами, бережёт козыри.
    /// Сложный — плюс считает вышедшие карты, решает «взять выгоднее, чем отбиться»,
    /// переводит с умом и в эндшпиле атакует картами, которые нечем бить.
    /// Проездным (показ козыря) средний и сложный пользуются всегда, когда можно.
    /// </summary>
    public static class DurakBot
    {
        public static DurakAction Choose(DurakGame g, int me, BotLevel level, Random rng)
        {
            var legal = g.GetLegalActions(me);
            if (legal.Count == 0) throw new InvalidOperationException("Нет доступных ходов");
            if (legal.Count == 1) return legal[0];
            return level == BotLevel.Easy ? Easy(g, legal, rng) : Smart(g, me, legal, rng, level == BotLevel.Hard);
        }

        static int Value(DurakGame g, Card c) => c.Rank + (c.Suit == g.Trump ? 20 : 0);

        static T Pick<T>(List<T> list, Random rng) => list[rng.Next(list.Count)];

        // ---------- лёгкий ----------

        static DurakAction Easy(DurakGame g, List<DurakAction> legal, Random rng)
        {
            var attacks = legal.Where(a => a.Type == DurakActionType.Attack).ToList();
            switch (g.Phase)
            {
                case DurakPhase.Attack:
                    return Pick(attacks, rng);
                case DurakPhase.Defend:
                {
                    if (rng.NextDouble() < 0.15) return DurakAction.Take();
                    var transfers = legal.Where(a => a.Type == DurakActionType.Transfer || a.Type == DurakActionType.Show).ToList();
                    if (transfers.Count > 0 && rng.NextDouble() < 0.5) return Pick(transfers, rng);
                    var defends = legal.Where(a => a.Type == DurakActionType.Defend).ToList();
                    return defends.Count > 0 ? Pick(defends, rng) : DurakAction.Take();
                }
                default:
                    return attacks.Count > 0 && rng.NextDouble() < 0.5 ? Pick(attacks, rng) : DurakAction.Pass();
            }
        }

        // ---------- средний / сложный ----------

        static DurakAction Smart(DurakGame g, int me, List<DurakAction> legal, Random rng, bool hard)
        {
            var hand = g.Players[me].Hand;
            switch (g.Phase)
            {
                case DurakPhase.Attack: return SmartAttack(g, me, hand, hard);
                case DurakPhase.Defend: return SmartDefend(g, me, hand, legal, hard);
                default: return SmartThrow(g, me, legal, hard);
            }
        }

        static int Danger(DurakGame g, Card c, List<Card> unseen) => unseen.Count(u => g.CanBeat(c, u));

        static DurakAction SmartAttack(DurakGame g, int me, List<Card> hand, bool hard)
        {
            bool endgame = g.Deck.Count == 0;
            List<Card> unseen = hard ? g.UnseenFor(me) : null;
            var defender = g.Players[g.Defender];

            Card best = hand[0];
            double bestScore = double.MaxValue;
            foreach (var c in hand)
            {
                double score = Value(g, c);
                if (hard)
                {
                    int same = hand.Count(x => x.Rank == c.Rank);
                    score -= 3 * (same - 1); // парами ходить выгодно — потом подкинем
                    if (endgame)
                    {
                        // в эндшпиле давим картами, которые сопернику нечем побить
                        var pool = defender.KnownCards.Count >= defender.Hand.Count
                            ? defender.KnownCards.ToList()
                            : unseen;
                        if (Danger(g, c, pool) == 0) score -= 40;
                    }
                }
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return DurakAction.Attack(best);
        }

        /// <summary>Жадно подбирает самые дешёвые карты для отбоя всех неотбитых. null — если не отбиться.</summary>
        static List<(int target, Card card)> DefensePlan(DurakGame g, List<Card> hand)
        {
            var plan = new List<(int, Card)>();
            var used = new HashSet<Card>();
            var targets = Enumerable.Range(0, g.Table.Count)
                .Where(i => !g.Table[i].Beaten)
                .OrderByDescending(i => Value(g, g.Table[i].Attack))
                .ToList();
            foreach (int t in targets)
            {
                var atk = g.Table[t].Attack;
                var options = hand.Where(c => !used.Contains(c) && g.CanBeat(atk, c))
                                  .OrderBy(c => Value(g, c)).ToList();
                if (options.Count == 0) return null;
                used.Add(options[0]);
                plan.Add((t, options[0]));
            }
            return plan;
        }

        static DurakAction SmartDefend(DurakGame g, int me, List<Card> hand, List<DurakAction> legal, bool hard)
        {
            // проездной ничего не стоит — карта остаётся в руке
            var show = legal.Where(a => a.Type == DurakActionType.Show).ToList();
            if (show.Count > 0) return show[0];

            var plan = DefensePlan(g, hand);
            var transfers = legal.Where(a => a.Type == DurakActionType.Transfer)
                                 .OrderBy(a => Value(g, a.Card)).ToList();

            if (transfers.Count > 0)
            {
                var tc = transfers[0].Card;
                bool cheap = tc.Suit != g.Trump;
                if (plan == null || cheap) return transfers[0];
                if (hard)
                {
                    int planCost = plan.Sum(x => Value(g, x.card));
                    if (Value(g, tc) < planCost) return transfers[0];
                }
            }

            if (plan == null) return DurakAction.Take();

            if (hard && g.Deck.Count >= 8)
            {
                // отбиваться старшими козырями против мелочи в начале игры — расточительно
                int highTrumps = plan.Count(x => x.card.Suit == g.Trump && x.card.Rank >= 12);
                int trumps = plan.Count(x => x.card.Suit == g.Trump);
                bool lowAttack = g.Table.All(p => p.Attack.Suit != g.Trump && p.Attack.Rank <= 10);
                if (lowAttack && g.Table.Count <= 2 && (highTrumps > 0 || trumps >= 2))
                    return DurakAction.Take();
            }

            var first = plan[0];
            return DurakAction.Defend(first.card, first.target);
        }

        static DurakAction SmartThrow(DurakGame g, int me, List<DurakAction> legal, bool hard)
        {
            var attacks = legal.Where(a => a.Type == DurakActionType.Attack).ToList();
            if (attacks.Count == 0) return DurakAction.Pass();

            bool deckEmpty = g.Deck.Count == 0;
            var candidates = attacks.Where(a =>
            {
                var c = a.Card;
                if (c.Suit != g.Trump)
                    return deckEmpty || c.Rank <= (hard ? 11 : 10) || (g.DefenderTaking && c.Rank <= 11);
                // козыри подкидываем только в конце игры
                return deckEmpty && (hard || c.Rank <= 10);
            }).ToList();

            if (candidates.Count == 0) return DurakAction.Pass();

            if (hard && deckEmpty && !g.DefenderTaking)
            {
                var unseen = g.UnseenFor(me);
                return candidates.OrderBy(a => Danger(g, a.Card, unseen)).ThenBy(a => Value(g, a.Card)).First();
            }
            return candidates.OrderBy(a => Value(g, a.Card)).First();
        }
    }
}
