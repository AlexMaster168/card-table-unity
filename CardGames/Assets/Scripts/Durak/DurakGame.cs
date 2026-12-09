using System;
using System.Collections.Generic;
using System.Linq;
using CardGames.Core;

namespace CardGames.Durak
{
    public enum DurakMode { Podkidnoy, Perevodnoy }

    public enum DurakPhase
    {
        Attack,   // атакующий выкладывает первую карту
        Defend,   // защищающийся отбивается / переводит / берёт
        ThrowIn,  // остальные подкидывают или пасуют
        GameOver
    }

    /// <summary>Show — «проездной»: показать козырь ранга атаки и перевести, не выкладывая его.</summary>
    public enum DurakActionType { Attack, Defend, Transfer, Take, Pass, Show }

    public struct DurakAction
    {
        public DurakActionType Type;
        public Card Card;
        public int Target; // индекс пары на столе (для Defend)

        public static DurakAction Attack(Card c) => new DurakAction { Type = DurakActionType.Attack, Card = c, Target = -1 };
        public static DurakAction Defend(Card c, int target) => new DurakAction { Type = DurakActionType.Defend, Card = c, Target = target };
        public static DurakAction Transfer(Card c) => new DurakAction { Type = DurakActionType.Transfer, Card = c, Target = -1 };
        public static DurakAction Take() => new DurakAction { Type = DurakActionType.Take, Target = -1 };
        public static DurakAction Show(Card c) => new DurakAction { Type = DurakActionType.Show, Card = c, Target = -1 };
        public static DurakAction Pass() => new DurakAction { Type = DurakActionType.Pass, Target = -1 };

        public bool SameAs(DurakAction o) => o.Type == Type && o.Card == Card && o.Target == Target;
        public override string ToString() => Type + " " + Card + (Target >= 0 ? " -> " + Target : "");
    }

    public class DurakPlayer
    {
        public int Id;
        public string Name;
        public bool IsHuman;
        public BotLevel Level;
        public bool Out;
        public readonly List<Card> Hand = new List<Card>();
        /// <summary>Карты, которые этот игрок взял со стола — их видели все.</summary>
        public readonly HashSet<Card> KnownCards = new HashSet<Card>();
    }

    public class TablePair
    {
        public Card Attack;
        public bool Beaten;
        public Card Defense;
    }

    public class DurakGame
    {
        public const int HandSize = 6;
        public const int MaxAttacks = 6;

        public readonly DurakMode Mode;
        /// <summary>Разрешены «проездные» (только в переводном).</summary>
        public readonly bool Proezdnye;
        public readonly List<DurakPlayer> Players;
        public readonly List<Card> Deck = new List<Card>();     // последний элемент — верх колоды, [0] — козырь
        public readonly List<Card> Discard = new List<Card>();
        public readonly List<TablePair> Table = new List<TablePair>();

        public Card TrumpCard { get; private set; }
        public Suit Trump => TrumpCard.Suit;

        public int Attacker { get; private set; }
        public int Defender { get; private set; }
        public int CurrentActor { get; private set; }
        public DurakPhase Phase { get; private set; }
        public bool DefenderTaking { get; private set; }
        public int Loser { get; private set; } = -1;
        public int BoutNumber { get; private set; }
        public readonly List<int> FinishOrder = new List<int>();
        /// <summary>Погоны: сколько шестёрок (1–2) «повесили» дураку последним ходом. 0 — без погон.</summary>
        public int Pogony { get; private set; }
        /// <summary>Кто повесил погоны (-1 — никто).</summary>
        public int PogonyBy { get; private set; } = -1;

        public event Action<string> Log;
        /// <summary>Тип события для звуков/анимаций: "play", "beat", "take", "bito", "transfer", "deal".</summary>
        public event Action<string> Sfx;

        readonly List<int> throwOrder = new List<int>();
        int throwCursor;
        int throwPasses;
        /// <summary>Козыри, уже показанные проездным в этом коне.</summary>
        readonly HashSet<Card> shownThisBout = new HashSet<Card>();
        /// <summary>Карты, которые каждый игрок выложил в текущем коне (по порядку).</summary>
        readonly Dictionary<int, List<Card>> playedThisBout = new Dictionary<int, List<Card>>();

        public DurakGame(DurakMode mode, List<DurakPlayer> players, int seed, bool proezdnye = false)
        {
            Mode = mode;
            Proezdnye = proezdnye && mode == DurakMode.Perevodnoy;
            Players = players;
            for (int i = 0; i < players.Count; i++) players[i].Id = i;

            var rng = new Random(seed);
            var deck = CardUtil.CreateDeck(6);
            CardUtil.Shuffle(deck, rng);
            Deck.AddRange(deck);
            TrumpCard = Deck[0];

            for (int r = 0; r < HandSize; r++)
                foreach (var p in Players)
                    p.Hand.Add(DrawTop());

            // Первым ходит обладатель младшего козыря
            int first = 0, best = 99;
            for (int i = 0; i < Players.Count; i++)
                foreach (var c in Players[i].Hand)
                    if (c.Suit == Trump && c.Rank < best) { best = c.Rank; first = i; }

            StartBout(first);
        }

        // ---------- вспомогательное ----------

        Card DrawTop()
        {
            var c = Deck[Deck.Count - 1];
            Deck.RemoveAt(Deck.Count - 1);
            return c;
        }

        public bool CanBeat(Card attack, Card defense) =>
            (defense.Suit == attack.Suit && defense.Rank > attack.Rank) ||
            (defense.Suit == Trump && attack.Suit != Trump);

        public int UnbeatenCount
        {
            get { int n = 0; foreach (var p in Table) if (!p.Beaten) n++; return n; }
        }

        public int ActiveCount => Players.Count(p => !p.Out);

        public int NextActive(int from)
        {
            int n = Players.Count;
            for (int k = 1; k <= n; k++)
            {
                int j = (from + k) % n;
                if (!Players[j].Out && j != from) return j;
            }
            return from;
        }

        public HashSet<int> TableRanks()
        {
            var set = new HashSet<int>();
            foreach (var p in Table)
            {
                set.Add(p.Attack.Rank);
                if (p.Beaten) set.Add(p.Defense.Rank);
            }
            return set;
        }

        public bool CanAddAttack() =>
            Table.Count < MaxAttacks && UnbeatenCount + 1 <= Players[Defender].Hand.Count;

        public bool CanTransfer(out int newDefender) => TransferTarget(1, out newDefender);

        /// <summary>Можно ли перевести проездным (карта не добавляется на стол).</summary>
        public bool CanShow(out int newDefender)
        {
            newDefender = -1;
            return Proezdnye && TransferTarget(0, out newDefender);
        }

        public bool IsShowCard(Card c) =>
            Table.Count > 0 && c.Suit == Trump && c.Rank == Table[0].Attack.Rank && !shownThisBout.Contains(c);

        bool TransferTarget(int added, out int newDefender)
        {
            newDefender = -1;
            if (Mode != DurakMode.Perevodnoy || Phase != DurakPhase.Defend || DefenderTaking) return false;
            if (Table.Count == 0 || Table.Any(p => p.Beaten)) return false;
            int rank = Table[0].Attack.Rank;
            if (Table.Any(p => p.Attack.Rank != rank)) return false;
            newDefender = NextActive(Defender);
            if (newDefender == Defender) return false;
            if (Table.Count + added > MaxAttacks) return false;
            if (Players[newDefender].Hand.Count < Table.Count + added) return false;
            return true;
        }

        /// <summary>Все карты, ещё не вышедшие из игры и не видимые игроку me (для подсчёта ботом).</summary>
        public List<Card> UnseenFor(int me)
        {
            var seen = new HashSet<Card>(Players[me].Hand);
            foreach (var c in Discard) seen.Add(c);
            foreach (var p in Table) { seen.Add(p.Attack); if (p.Beaten) seen.Add(p.Defense); }
            return CardUtil.CreateDeck(6).Where(c => !seen.Contains(c)).ToList();
        }

        // ---------- ходы ----------

        public List<DurakAction> GetLegalActions(int p)
        {
            var res = new List<DurakAction>();
            if (Phase == DurakPhase.GameOver || p != CurrentActor) return res;
            var hand = Players[p].Hand;

            switch (Phase)
            {
                case DurakPhase.Attack:
                    foreach (var c in hand) res.Add(DurakAction.Attack(c));
                    break;

                case DurakPhase.Defend:
                    for (int i = 0; i < Table.Count; i++)
                    {
                        if (Table[i].Beaten) continue;
                        foreach (var c in hand)
                            if (CanBeat(Table[i].Attack, c)) res.Add(DurakAction.Defend(c, i));
                    }
                    if (CanTransfer(out _))
                    {
                        int rank = Table[0].Attack.Rank;
                        foreach (var c in hand)
                            if (c.Rank == rank) res.Add(DurakAction.Transfer(c));
                    }
                    if (CanShow(out _))
                        foreach (var c in hand)
                            if (IsShowCard(c)) res.Add(DurakAction.Show(c));
                    res.Add(DurakAction.Take());
                    break;

                case DurakPhase.ThrowIn:
                    if (CanAddAttack())
                    {
                        var ranks = TableRanks();
                        foreach (var c in hand)
                            if (ranks.Contains(c.Rank)) res.Add(DurakAction.Attack(c));
                    }
                    res.Add(DurakAction.Pass());
                    break;
            }
            return res;
        }

        public bool Apply(int p, DurakAction a)
        {
            if (!GetLegalActions(p).Any(x => x.SameAs(a))) return false;
            var pl = Players[p];

            switch (a.Type)
            {
                case DurakActionType.Attack:
                    RemoveFromHand(pl, a.Card);
                    Table.Add(new TablePair { Attack = a.Card });
                    Sfx?.Invoke("play");
                    if (Phase == DurakPhase.Attack)
                    {
                        Log?.Invoke($"{pl.Name} ходит {a.Card}");
                        Phase = DurakPhase.Defend;
                        CurrentActor = Defender;
                    }
                    else
                    {
                        Log?.Invoke($"{pl.Name} подкидывает {a.Card}");
                        if (DefenderTaking)
                        {
                            throwPasses = 0; // этот же игрок может подкинуть ещё
                            AdvanceThrowIn();
                        }
                        else
                        {
                            Phase = DurakPhase.Defend;
                            CurrentActor = Defender;
                        }
                    }
                    break;

                case DurakActionType.Defend:
                    RemoveFromHand(pl, a.Card);
                    Table[a.Target].Beaten = true;
                    Table[a.Target].Defense = a.Card;
                    Log?.Invoke($"{pl.Name} бьёт {Table[a.Target].Attack} картой {a.Card}");
                    Sfx?.Invoke("beat");
                    if (UnbeatenCount == 0) StartThrowIn();
                    break;

                case DurakActionType.Transfer:
                    CanTransfer(out int nd);
                    RemoveFromHand(pl, a.Card);
                    Table.Add(new TablePair { Attack = a.Card });
                    Log?.Invoke($"{pl.Name} переводит {a.Card} на {Players[nd].Name}");
                    Sfx?.Invoke("transfer");
                    Defender = nd;
                    CurrentActor = nd;
                    break;

                case DurakActionType.Show:
                {
                    CanShow(out int sd);
                    shownThisBout.Add(a.Card);
                    pl.KnownCards.Add(a.Card); // все видели этот козырь
                    Log?.Invoke($"{pl.Name} показывает проездной {a.Card} — перевод на {Players[sd].Name}");
                    Sfx?.Invoke("transfer");
                    Defender = sd;
                    CurrentActor = sd;
                    break;
                }

                case DurakActionType.Take:
                    DefenderTaking = true;
                    Log?.Invoke($"{pl.Name} берёт");
                    StartThrowIn();
                    break;

                case DurakActionType.Pass:
                    throwPasses++;
                    throwCursor++;
                    AdvanceThrowIn();
                    break;
            }
            return true;
        }

        void RemoveFromHand(DurakPlayer pl, Card c)
        {
            if (!playedThisBout.TryGetValue(pl.Id, out var list))
                playedThisBout[pl.Id] = list = new List<Card>();
            list.Add(c);
            pl.Hand.Remove(c);
            pl.KnownCards.Remove(c);
        }

        void StartBout(int attacker)
        {
            BoutNumber++;
            Attacker = attacker;
            Defender = NextActive(attacker);
            DefenderTaking = false;
            shownThisBout.Clear();
            playedThisBout.Clear();
            Table.Clear();
            Phase = DurakPhase.Attack;
            CurrentActor = attacker;
        }

        void StartThrowIn()
        {
            Phase = DurakPhase.ThrowIn;
            throwOrder.Clear();
            int n = Players.Count;
            for (int k = 0; k < n; k++)
            {
                int i = (Attacker + k) % n;
                if (i != Defender && !Players[i].Out) throwOrder.Add(i);
            }
            throwCursor = 0;
            throwPasses = 0;
            AdvanceThrowIn();
        }

        bool HasThrowOption(int p)
        {
            if (!CanAddAttack()) return false;
            var ranks = TableRanks();
            return Players[p].Hand.Any(c => ranks.Contains(c.Rank));
        }

        void AdvanceThrowIn()
        {
            while (true)
            {
                if (throwOrder.Count == 0 || throwPasses >= throwOrder.Count)
                {
                    EndBout();
                    return;
                }
                int p = throwOrder[throwCursor % throwOrder.Count];
                if (HasThrowOption(p))
                {
                    CurrentActor = p;
                    return;
                }
                throwPasses++;
                throwCursor++;
            }
        }

        void EndBout()
        {
            var def = Players[Defender];
            var cards = new List<Card>();
            foreach (var p in Table)
            {
                cards.Add(p.Attack);
                if (p.Beaten) cards.Add(p.Defense);
            }

            if (DefenderTaking)
            {
                def.Hand.AddRange(cards);
                foreach (var c in cards) def.KnownCards.Add(c);
                Log?.Invoke($"{def.Name} забирает {cards.Count} карт");
                Sfx?.Invoke("take");
            }
            else
            {
                Discard.AddRange(cards);
                Log?.Invoke("Бито");
                Sfx?.Invoke("bito");
            }
            Table.Clear();

            // Добор: сначала атакующий, потом остальные по кругу, защищающийся последним
            int n = Players.Count;
            var order = new List<int>();
            for (int k = 0; k < n; k++)
            {
                int i = (Attacker + k) % n;
                if (i != Defender && !Players[i].Out) order.Add(i);
            }
            order.Add(Defender);
            bool dealt = false;
            foreach (int i in order)
                while (Players[i].Hand.Count < HandSize && Deck.Count > 0)
                {
                    Players[i].Hand.Add(DrawTop());
                    dealt = true;
                }
            if (dealt) Sfx?.Invoke("deal");

            var newlyOut = new List<int>();
            for (int i = 0; i < n; i++)
            {
                var p = Players[i];
                if (!p.Out && Deck.Count == 0 && p.Hand.Count == 0)
                {
                    p.Out = true;
                    FinishOrder.Add(i);
                    newlyOut.Add(i);
                    Log?.Invoke($"{p.Name} вышел из игры");
                }
            }

            int active = ActiveCount;
            if (active <= 1)
            {
                Phase = DurakPhase.GameOver;
                Loser = active == 1 ? Players.FindIndex(p => !p.Out) : -1;
                Log?.Invoke(Loser >= 0 ? $"Дурак — {Players[Loser].Name}!" : "Ничья!");
                if (Loser >= 0) CheckPogony(newlyOut);
                return;
            }

            int next = DefenderTaking
                ? NextActive(Defender)
                : (Players[Defender].Out ? NextActive(Defender) : Defender);
            StartBout(next);
        }

        /// <summary>
        /// Погоны: тот, кто последним ходом вышел и оставил дурака, сбросил последней картой шестёрку.
        /// Сколько шестёрок он выложил в этом коне — столько погон (максимум 2, плеч всего два).
        /// </summary>
        void CheckPogony(List<int> newlyOut)
        {
            foreach (int i in newlyOut)
            {
                if (!playedThisBout.TryGetValue(i, out var cards) || cards.Count == 0) continue;
                if (cards[cards.Count - 1].Rank != 6) continue;
                Pogony = Math.Min(2, cards.Count(c => c.Rank == 6));
                PogonyBy = i;
                Log?.Invoke($"{Players[i].Name} вышел на шестёрке — дураку погоны{(Pogony == 2 ? " (двойные)" : "")}!");
                Sfx?.Invoke("win");
                return;
            }
        }
    }
}
