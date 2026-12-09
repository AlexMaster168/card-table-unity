using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CardGames.UI
{
    /// <summary>
    /// Счёт.
    /// Матч — серия партий с одинаковыми настройками (игра, число ботов, сложность): очки копятся,
    /// пока настройки не поменяли. Дурак: все, кроме дурака, получают +1;
    /// кто повесил погоны — ещё +1 за каждый погон.
    /// Радуга и Восьмёрки: очки по местам — первый получает (игроков − 1), последний 0.
    /// Одиннадцать (пасьянс): +1 за каждый сошедшийся расклад.
    /// Статистика — по каждой игре отдельно, хранится между запусками (PlayerPrefs).
    /// Игрок-человек всегда сидит на месте 0.
    /// </summary>
    public static class ScoreBook
    {
        public class Match
        {
            public string Key;
            public string[] Names;
            public int[] Points;
            public int Rounds;
        }

        static Match match;

        static string KeyOf(GameSettings s) => $"{s.Kind}|{s.Bots}|{s.LevelIndex}|{s.Proezdnye}";

        /// <summary>Текущий матч для этих настроек; новые настройки — новый матч с нуля.</summary>
        public static Match Current(GameSettings s, IList<string> names)
        {
            string key = KeyOf(s);
            if (match == null || match.Key != key || match.Names.Length != names.Count)
                match = new Match { Key = key, Names = names.ToArray(), Points = new int[names.Count] };
            return match;
        }

        public static void ResetMatch() => match = null;

        /// <summary>Записать партию дурака. loser = -1 — ничья.</summary>
        public static int[] RecordDurak(GameSettings s, Match m, int loser, int pogony = 0, int pogonyBy = -1)
        {
            var gained = new int[m.Points.Length];
            for (int i = 0; i < gained.Length; i++) gained[i] = i == loser ? 0 : 1;
            if (pogonyBy >= 0) gained[pogonyBy] += pogony;
            Commit(s, m, gained, won: loser != 0, lost: loser == 0);
            string k = "st_" + s.Kind;
            if (pogonyBy == 0) Inc(k + "_pgiven");
            if (pogony > 0 && loser == 0) Inc(k + "_pgot");
            PlayerPrefs.Save();
            return gained;
        }

        /// <summary>Записать партию по местам: places[0] — первое место, places[^1] — последнее.</summary>
        public static int[] RecordPlaces(GameSettings s, Match m, IList<int> places)
        {
            int n = m.Points.Length;
            var gained = new int[n];
            for (int k = 0; k < places.Count; k++) gained[places[k]] = n - 1 - k;
            Commit(s, m, gained, won: places[0] == 0, lost: places[places.Count - 1] == 0);
            return gained;
        }

        /// <summary>Пасьянс: очко матча — за каждый сошедшийся расклад.</summary>
        public static int[] RecordSolo(GameSettings s, Match m, bool won)
        {
            var gained = new[] { won ? 1 : 0 };
            Commit(s, m, gained, won, lost: !won);
            return gained;
        }

        static void Commit(GameSettings s, Match m, int[] gained, bool won, bool lost)
        {
            for (int i = 0; i < gained.Length; i++) m.Points[i] += gained[i];
            m.Rounds++;
            string k = "st_" + s.Kind;
            PlayerPrefs.SetInt(k + "_played", PlayerPrefs.GetInt(k + "_played") + 1);
            if (won) PlayerPrefs.SetInt(k + "_wins", PlayerPrefs.GetInt(k + "_wins") + 1);
            if (lost) PlayerPrefs.SetInt(k + "_losses", PlayerPrefs.GetInt(k + "_losses") + 1);
            PlayerPrefs.Save();
        }

        static void Inc(string key) => PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key) + 1);

        public static (int played, int wins, int losses) Stats(GameKind kind)
        {
            string k = "st_" + kind;
            return (PlayerPrefs.GetInt(k + "_played"), PlayerPrefs.GetInt(k + "_wins"), PlayerPrefs.GetInt(k + "_losses"));
        }

        public static void ResetStats(GameKind kind)
        {
            string k = "st_" + kind;
            PlayerPrefs.DeleteKey(k + "_played");
            PlayerPrefs.DeleteKey(k + "_wins");
            PlayerPrefs.DeleteKey(k + "_losses");
            PlayerPrefs.DeleteKey(k + "_pgiven");
            PlayerPrefs.DeleteKey(k + "_pgot");
            PlayerPrefs.Save();
        }

        static bool IsDurak(GameKind k) => k == GameKind.DurakPodkidnoy || k == GameKind.DurakPerevodnoy;

        public static string StatsLine(GameKind kind)
        {
            var (played, wins, losses) = Stats(kind);
            if (played == 0) return "Статистика: ещё не играли";
            if (kind == GameKind.Elevens)
                return $"Статистика: раскладов {played} · сошлось {wins}";
            if (IsDurak(kind))
            {
                string k = "st_" + kind;
                int given = PlayerPrefs.GetInt(k + "_pgiven"), got = PlayerPrefs.GetInt(k + "_pgot");
                return $"Статистика: сыграно {played} · не дурак {wins} · дураком {losses}" +
                       (given + got > 0 ? $" · погоны: повесили {given}, получили {got}" : "");
            }
            return $"Статистика: сыграно {played} · первым {wins} · последним {losses}";
        }

        /// <summary>«Вы 5 · Бот 1 3 · …» — очки матча, лидер первым.</summary>
        public static string MatchLine(Match m, int[] gained = null)
        {
            return string.Join("   ", Enumerable.Range(0, m.Names.Length)
                .OrderByDescending(i => m.Points[i])
                .Select(i => $"{m.Names[i]} <b>{m.Points[i]}</b>" + (gained != null && gained[i] > 0 ? $" <color=#8fe08f>+{gained[i]}</color>" : "")));
        }
    }
}
