using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CardGames.Audio;
using CardGames.Core;
using CardGames.Durak;
using UnityEngine;

namespace CardGames.UI
{
    public class DurakTable : MonoBehaviour
    {
        App app;
        GameSettings settings;
        DurakGame game;
        System.Random rng;
        RectTransform layer;
        Card? selected;
        ScoreBook.Match match;
        readonly List<string> log = new List<string>();

        public void Init(App app, GameSettings s, RectTransform parent)
        {
            this.app = app;
            settings = s;
            rng = new System.Random();

            var players = new List<DurakPlayer> { new DurakPlayer { Name = "Вы", IsHuman = true } };
            for (int i = 0; i < s.Bots; i++)
                players.Add(new DurakPlayer { Name = $"Бот {i + 1}", Level = s.LevelFor(i) });

            var mode = s.Kind == GameKind.DurakPerevodnoy ? DurakMode.Perevodnoy : DurakMode.Podkidnoy;
            game = new DurakGame(mode, players, rng.Next(), s.Proezdnye);
            match = ScoreBook.Current(s, players.Select(p => p.Name).ToList());
            game.Log += AddLog;
            game.Sfx += SoundManager.Play;

            layer = UIKit.NewRect("DurakLayer", parent);
            UIKit.Stretch(layer);
            AddLog($"Козырь — {CardUtil.SuitName(game.Trump)} {CardUtil.SuitSymbol(game.Trump)}. Первым ходит {players[game.Attacker].Name}.");
            SoundManager.Play("deal");
            Redraw();
            StartCoroutine(Loop());
        }

        void OnDestroy()
        {
            if (layer) Destroy(layer.gameObject);
        }

        void AddLog(string m)
        {
            log.Add(m);
            while (log.Count > 7) log.RemoveAt(0);
        }

        IEnumerator Loop()
        {
            yield return new WaitForSeconds(0.6f);
            while (game.Phase != DurakPhase.GameOver)
            {
                int p = game.CurrentActor;
                if (game.Players[p].IsHuman && !App.DebugAutoHuman)
                {
                    yield return null;
                    continue;
                }
                var a = DurakBot.Choose(game, p, game.Players[p].Level, rng);
                float delay = a.Type == DurakActionType.Pass ? 0.35f : 0.85f;
                if (game.Players[0].Out) delay *= 0.5f;
                yield return new WaitForSeconds(delay);
                game.Apply(p, a);
                Redraw();
            }
            Redraw();
            yield return new WaitForSeconds(0.7f);
            ShowGameOver();
        }

        // ---------- ввод игрока ----------

        List<DurakAction> HumanLegal =>
            game.CurrentActor == 0 && game.Phase != DurakPhase.GameOver ? game.GetLegalActions(0) : new List<DurakAction>();

        void Do(DurakAction a)
        {
            if (game.Apply(0, a))
            {
                selected = null;
                Redraw();
            }
        }

        void OnHandClick(Card c)
        {
            var legal = HumanLegal;
            if (legal.Count == 0) return;

            if (game.Phase == DurakPhase.Defend)
            {
                var defs = legal.Where(a => a.Type == DurakActionType.Defend && a.Card == c).ToList();
                bool canTransfer = legal.Any(a => a.Type == DurakActionType.Transfer && a.Card == c);
                bool canShow = legal.Any(a => a.Type == DurakActionType.Show && a.Card == c);
                int options = defs.Count + (canTransfer ? 1 : 0) + (canShow ? 1 : 0);
                if (options == 0) return;
                if (options == 1)
                {
                    Do(defs.Count == 1 ? defs[0] : canTransfer ? DurakAction.Transfer(c) : DurakAction.Show(c));
                    return;
                }
                selected = selected == c ? (Card?)null : c;
                Redraw();
                return;
            }

            var atk = legal.Where(a => a.Type == DurakActionType.Attack && a.Card == c).ToList();
            if (atk.Count > 0) Do(atk[0]);
        }

        void OnTableClick(int index)
        {
            if (!selected.HasValue) return;
            var a = DurakAction.Defend(selected.Value, index);
            if (HumanLegal.Any(x => x.SameAs(a))) Do(a);
        }

        // ---------- отрисовка ----------

        void Redraw()
        {
            UIKit.Clear(layer);
            var L = layer;
            var legal = HumanLegal;
            var me = game.Players[0];

            UIKit.Button(L, "‹ Меню", new Vector2(-840, 505), new Vector2(200, 54), UIKit.BtnGray, app.ShowMenu, 26);
            UIKit.TextAt(L, game.Mode == DurakMode.Perevodnoy ? (game.Proezdnye ? "Дурак переводной · проездные" : "Дурак переводной") : "Дурак подкидной", 34, UIKit.Gold,
                new Vector2(0, 505), new Vector2(800, 54), TextAnchor.MiddleCenter, FontStyle.Bold);

            // соперники
            int bots = game.Players.Count - 1;
            for (int j = 1; j < game.Players.Count; j++)
            {
                var p = game.Players[j];
                TableUI.Opponent(L, TableUI.OpponentPos(j - 1, bots), p.Name, p.Level, p.Hand.Count, RoleOf(j),
                    game.CurrentActor == j && game.Phase != DurakPhase.GameOver, p.Out);
            }

            // колода и козырь
            var deckPos = new Vector2(-780, 40);
            if (game.Deck.Count > 0)
            {
                CardView.Face(L, game.TrumpCard, deckPos + new Vector2(55, 0), TableUI.TableCard, rot: -90);
                if (game.Deck.Count > 1)
                    CardView.Back(L, deckPos, TableUI.TableCard, 4);
                UIKit.TextAt(L, $"колода: {game.Deck.Count}", 24, Color.white, deckPos + new Vector2(20, -125), new Vector2(240, 34));
            }
            else
            {
                UIKit.TextAt(L, "колода пуста", 24, new Color(1, 1, 1, 0.7f), deckPos, new Vector2(240, 34));
            }
            var trumpCol = (game.Trump == Suit.Hearts || game.Trump == Suit.Diamonds) ? new Color(1f, 0.45f, 0.45f) : Color.white;
            UIKit.TextAt(L, $"Козырь: <size=46>{CardUtil.SuitSymbol(game.Trump)}</size>", 28, trumpCol,
                deckPos + new Vector2(20, -175), new Vector2(260, 60), TextAnchor.MiddleCenter, FontStyle.Bold);

            // бито
            if (game.Discard.Count > 0)
            {
                var dp = new Vector2(790, 175);
                int show = Mathf.Min(4, game.Discard.Count / 2 + 1);
                for (int i = 0; i < show; i++)
                    CardView.Back(L, dp + new Vector2(i * 4, i * 3), new Vector2(84, 118), 15 + i * 13);
                UIKit.TextAt(L, $"бито: {game.Discard.Count}", 22, Color.white, dp + new Vector2(0, -95), new Vector2(200, 30));
            }

            // стол
            int m = game.Table.Count;
            float spacing = 155f;
            float x0 = -(m - 1) * spacing / 2f;
            for (int i = 0; i < m; i++)
            {
                var pair = game.Table[i];
                int idx = i;
                var pos = new Vector2(x0 + i * spacing, 70);
                bool target = selected.HasValue && !pair.Beaten &&
                              legal.Any(a => a.Type == DurakActionType.Defend && a.Card == selected.Value && a.Target == idx);
                CardView.Face(L, pair.Attack, pos, TableUI.TableCard, target ? CardView.GlowTarget : (Color?)null,
                    target ? () => OnTableClick(idx) : (System.Action)null);
                if (pair.Beaten)
                    CardView.Face(L, pair.Defense, pos + new Vector2(24, -42), TableUI.TableCard, rot: -12);
            }

            // рука игрока
            var hand = me.Hand.OrderBy(c => c.Suit == game.Trump ? 1 : 0).ThenBy(c => (int)c.Suit).ThenBy(c => c.Rank).ToList();
            var playable = new HashSet<Card>(legal.Where(a => a.Type != DurakActionType.Take && a.Type != DurakActionType.Pass).Select(a => a.Card));
            var showCard = legal.Where(a => a.Type == DurakActionType.Show).Select(a => (Card?)a.Card).FirstOrDefault();
            bool myTurn = legal.Count > 0;
            TableUI.Hand(L, hand,
                c => playable.Contains(c) ? CardView.GlowPlayable : (Color?)null,
                c => selected.HasValue && selected.Value == c,
                c => myTurn && !playable.Contains(c),
                OnHandClick);

            // статус и кнопки
            UIKit.TextAt(L, StatusText(legal), 32, Color.white, new Vector2(0, -205), new Vector2(1300, 50),
                TextAnchor.MiddleCenter, FontStyle.Bold).gameObject.AddComponent<UnityEngine.UI.Shadow>();

            float by = -300;
            if (showCard.HasValue)
            {
                var sc = showCard.Value;
                UIKit.Button(L, $"Проездной {sc}", new Vector2(830, by), new Vector2(230, 74), new Color(0.55f, 0.3f, 0.8f),
                    () => Do(DurakAction.Show(sc)), 26);
                by -= 90;
            }
            if (selected.HasValue && legal.Any(a => a.Type == DurakActionType.Transfer && a.Card == selected.Value))
            {
                var c = selected.Value;
                UIKit.Button(L, "Перевести", new Vector2(830, by), new Vector2(210, 74), UIKit.Btn, () => Do(DurakAction.Transfer(c)), 30);
                by -= 90;
            }
            if (legal.Any(a => a.Type == DurakActionType.Take))
            {
                UIKit.Button(L, "Беру", new Vector2(830, by), new Vector2(210, 74), UIKit.BtnRed, () => Do(DurakAction.Take()), 32);
                by -= 90;
            }
            if (legal.Any(a => a.Type == DurakActionType.Pass))
                UIKit.Button(L, game.DefenderTaking ? "Пас" : "Бито", new Vector2(830, by), new Vector2(210, 74),
                    UIKit.BtnGreen, () => Do(DurakAction.Pass()), 32);

            TableUI.ScorePanel(L, new Vector2(790, -40), match);
            TableUI.LogBox(L, new Vector2(-760, -320), new Vector2(380, 190), log.Skip(Mathf.Max(0, log.Count - 6)).ToList());
        }

        string RoleOf(int j)
        {
            if (game.Phase == DurakPhase.GameOver)
                return j == game.Loser ? (game.Pogony > 0 ? "ДУРАК · погоны" : "ДУРАК") : (j == game.PogonyBy ? "погоны!" : "");
            if (j == game.Defender) return game.DefenderTaking ? "берёт" : "отбивается";
            if (j == game.Attacker) return "ходит";
            return "";
        }

        string StatusText(List<DurakAction> legal)
        {
            if (game.Phase == DurakPhase.GameOver) return "Игра окончена";
            if (game.Players[0].Out) return "Вы вышли из игры — смотрим, кто останется дураком";
            if (legal.Count == 0)
                return $"{game.Players[game.CurrentActor].Name} думает…";
            switch (game.Phase)
            {
                case DurakPhase.Attack:
                    return "Ваш ход — выберите карту для атаки";
                case DurakPhase.Defend:
                    if (selected.HasValue) return "Теперь кликните подсвеченную карту на столе";
                    if (legal.Any(a => a.Type == DurakActionType.Show))
                        return "Можно показать проездной козырь — перевод без потери карты";
                    return legal.Any(a => a.Type == DurakActionType.Transfer)
                        ? "Отбивайтесь, переводите или берите"
                        : "Отбивайтесь или берите";
                default:
                    return game.DefenderTaking
                        ? "Соперник берёт — подкиньте ещё или нажмите «Пас»"
                        : "Можно подкинуть карту или нажать «Бито»";
            }
        }

        void ShowGameOver()
        {
            bool lost = game.Loser == 0;
            bool draw = game.Loser < 0;
            SoundManager.Play(lost ? "lose" : "win");
            bool pog = game.Pogony > 0;
            string pogWord = game.Pogony == 2 ? "двойные погоны" : "погоны";
            string title = draw ? "Ничья!" : lost ? (pog ? "Дурак с погонами!" : "Вы — дурак!") :
                game.PogonyBy == 0 ? "Победа с погонами!" : "Победа!";
            string sub = draw ? "Все вышли одновременно." :
                lost ? (pog ? $"{game.Players[game.PogonyBy].Name} вышел на шестёрке — вам {pogWord}." : "Не повезло. Реванш?") :
                game.PogonyBy == 0 ? $"Вы вышли на шестёрке — {game.Players[game.Loser].Name} в погонах (+{game.Pogony} к счёту)." :
                $"Дураком остался {game.Players[game.Loser].Name}" +
                (pog ? $" — {game.Players[game.PogonyBy].Name} повесил ему {pogWord}." : ".");
            var gained = ScoreBook.RecordDurak(settings, match, game.Loser, game.Pogony, game.PogonyBy);
            Redraw(); // панель счёта с новыми очками — под оверлеем
            TableUI.GameOver(layer, title, sub, !lost, app.StartGame, app.ShowMenu,
                $"Счёт · сыграно {match.Rounds}\n{ScoreBook.MatchLine(match, gained)}");
        }
    }
}
