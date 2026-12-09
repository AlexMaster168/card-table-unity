using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CardGames.Audio;
using CardGames.Rainbow;
using UnityEngine;

namespace CardGames.UI
{
    public class RainbowTable : MonoBehaviour
    {
        App app;
        GameSettings settings;
        ScoreBook.Match match;
        RainbowGame game;
        System.Random rng;
        RectTransform layer;
        RCard? pendingWild;      // выбранный джокер, ждём выбор цвета
        int lastTopId = -1;
        int lastPlayer = -1;     // кто положил последнюю карту — для анимации полёта
        readonly List<string> log = new List<string>();

        static readonly Vector2 Big = new Vector2(132, 185);

        public void Init(App app, GameSettings s, RectTransform parent)
        {
            this.app = app;
            settings = s;
            rng = new System.Random();

            var players = new List<RPlayer> { new RPlayer { Name = "Вы", IsHuman = true } };
            for (int i = 0; i < s.Bots; i++)
                players.Add(new RPlayer { Name = $"Бот {i + 1}", Level = s.LevelFor(i) });

            game = new RainbowGame(players, rng.Next());
            match = ScoreBook.Current(s, players.Select(p => p.Name).ToList());
            game.Log += AddLog;
            game.Sfx += SoundManager.Play;
            lastTopId = game.Top.Id;

            layer = UIKit.NewRect("RainbowLayer", parent);
            UIKit.Stretch(layer);
            AddLog($"Первым ходит {players[game.Current].Name}.");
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
            while (!game.GameOver)
            {
                int p = game.Current;
                if (game.Players[p].IsHuman && !App.DebugAutoHuman)
                {
                    yield return null;
                    continue;
                }
                var a = RainbowBot.Choose(game, p, game.Players[p].Level, rng);
                float delay = a.Type == RActionType.Pass ? 0.45f : 0.9f;
                if (game.Players[0].Out) delay *= 0.5f; // вы уже вышли — боты доигрывают быстрее
                yield return new WaitForSeconds(delay);
                lastPlayer = p;
                game.Apply(p, a);
                Redraw();
            }
            Redraw();
            yield return new WaitForSeconds(0.8f);
            int place = game.FinishOrder.IndexOf(0) + 1;
            int n = game.Players.Count;
            bool won = place == 1, last = place == n;
            SoundManager.Play(last ? "lose" : "win");
            string places = string.Join("   ", game.FinishOrder.Select((id, k) => $"{k + 1}. {game.Players[id].Name}"));
            var gained = ScoreBook.RecordPlaces(settings, match, game.FinishOrder);
            Redraw(); // панель счёта с новыми очками — под оверлеем
            TableUI.GameOver(layer, won ? "Победа!" : last ? "Последнее место" : $"{place}-е место",
                (won ? "Вы первым избавились от карт." : last ? "Вы остались с картами последним." : "Неплохо, но можно и выше.") +
                "\nМеста:  " + places,
                !last, app.StartGame, app.ShowMenu,
                $"Счёт · сыграно {match.Rounds}\n{ScoreBook.MatchLine(match, gained)}");
        }

        /// <summary>Только для автоскриншотов: показать окно выбора цвета.</summary>
        public bool DebugOpenColorPicker()
        {
            if (game.GameOver) return false;
            var wild = game.Players[0].Hand.Where(c => c.IsWild).Select(c => (RCard?)c).FirstOrDefault();
            pendingWild = wild ?? new RCard(-1, RColor.Wild, RKind.Storm);
            Redraw();
            return true;
        }

        List<RAction> HumanLegal => game.Current == 0 && !game.GameOver ? game.GetLegalActions(0) : new List<RAction>();

        void Do(RAction a)
        {
            lastPlayer = 0;
            if (game.Apply(0, a))
            {
                pendingWild = null;
                Redraw();
            }
        }

        void OnHandClick(RCard c)
        {
            if (!HumanLegal.Any(a => a.Type == RActionType.Play && a.Card == c)) return;
            if (c.IsWild)
            {
                pendingWild = c;
                Redraw();
                return;
            }
            Do(RAction.Play(c));
        }

        Vector2 PlayerAnchor(int p)
        {
            if (p <= 0) return new Vector2(0, -395);
            return TableUI.OpponentPos(p - 1, game.Players.Count - 1);
        }

        void Redraw()
        {
            UIKit.Clear(layer);
            var L = layer;
            var legal = HumanLegal;
            var me = game.Players[0];

            UIKit.Button(L, "‹ Меню", new Vector2(-840, 505), new Vector2(200, 54), UIKit.BtnGray, app.ShowMenu, 26);
            UIKit.TextAt(L, "Радуга", 34, UIKit.Gold, new Vector2(0, 505), new Vector2(800, 54), TextAnchor.MiddleCenter, FontStyle.Bold);

            int bots = game.Players.Count - 1;
            for (int j = 1; j < game.Players.Count; j++)
            {
                var p = game.Players[j];
                string role = game.Current == j && !game.GameOver ? "ходит" : (p.Hand.Count == 1 ? "последняя!" : "");
                int pl = game.FinishOrder.IndexOf(j) + 1;
                bool done = p.Out || (game.GameOver && pl > 0);
                TableUI.Opponent(L, TableUI.OpponentPos(j - 1, bots), p.Name, p.Level, p.Hand.Count, role,
                    game.Current == j && !game.GameOver, done, rainbowBacks: true,
                    outText: pl == game.Players.Count ? "последнее место" : $"{pl}-е место");
            }

            // колода
            bool canDraw = legal.Any(a => a.Type == RActionType.Draw);
            var drawPos = new Vector2(-250, 60);
            int dc = Mathf.Min(3, game.DrawPile.Count);
            for (int i = 0; i < dc; i++)
                RainbowCardView.Back(L, drawPos + new Vector2(-i * 3, i * 3), Big, 0,
                    i == dc - 1 && canDraw ? CardView.GlowPlayable : (Color?)null,
                    canDraw ? () => Do(RAction.Draw()) : (System.Action)null);
            UIKit.TextAt(L, $"колода: {game.DrawPile.Count}", 24, Color.white, drawPos + new Vector2(0, -130), new Vector2(240, 34));

            // сброс
            var discPos = new Vector2(20, 60);
            int dn = game.DiscardPile.Count;
            for (int i = Mathf.Max(0, dn - 4); i < dn; i++)
            {
                var card = game.DiscardPile[i];
                float rot = ((card.Id * 37) % 25) - 12;
                var rt = RainbowCardView.Face(L, card, discPos + new Vector2((i - dn + 1) * 5, 0), Big, rot: rot);
                if (i == dn - 1 && card.Id != lastTopId)
                    PopIn.Play(rt, PlayerAnchor(lastPlayer) - discPos);
            }
            lastTopId = game.Top.Id;

            if (game.PendingDraw > 0)
                UIKit.TextAt(L, $"+{game.PendingDraw}", 70, new Color(1f, 0.4f, 0.35f), discPos + new Vector2(150, 80),
                    new Vector2(160, 90), TextAnchor.MiddleCenter, FontStyle.Bold).gameObject.AddComponent<UnityEngine.UI.Outline>();

            // текущий цвет и направление
            var colBox = UIKit.Box(L, new Vector2(330, 60), new Vector2(230, 200), new Color(0, 0, 0, 0.35f));
            UIKit.TextAt(colBox.transform, "цвет", 22, new Color(1, 1, 1, 0.75f), new Vector2(0, 74), new Vector2(200, 30));
            var swatch = UIKit.Box(colBox.transform, new Vector2(0, 8), new Vector2(180, 90), RainbowCardView.ColorOf(game.CurrentColor));
            UIKit.Text(swatch.transform, RainbowUtil.ColorName(game.CurrentColor), 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold)
                .gameObject.AddComponent<UnityEngine.UI.Outline>();
            UIKit.TextAt(colBox.transform, game.Direction > 0 ? "по кругу →" : "← обратно", 22, UIKit.Gold,
                new Vector2(0, -72), new Vector2(200, 30));

            UIKit.TextAt(L,
                "Клади тот же <b>цвет</b> или то же <b>значение</b>\n" +
                "<b>Ø</b> пропуск · <b>↔</b> разворот\n<b>+2</b> следующий берёт 2 (копится)\n" +
                "<b>×2</b> Дубль — ходишь ещё раз\n<b>Радуга</b> — заказ цвета\n<b>Буря</b> — всем по карте + цвет\n" +
                "Осталось 2 карты — жми «Последняя!»\nИграем до последнего",
                20, new Color(0.9f, 0.95f, 0.9f, 0.85f), new Vector2(-745, 60), new Vector2(380, 240), TextAnchor.MiddleLeft);

            // рука
            var hand = me.Hand.OrderBy(c => (int)c.Color).ThenBy(c => (int)c.Kind).ThenBy(c => c.Number).ToList();
            var playable = new HashSet<RCard>(legal.Where(a => a.Type == RActionType.Play).Select(a => a.Card));
            bool myTurn = legal.Count > 0;
            for (int i = 0; i < hand.Count; i++)
            {
                var c = hand[i];
                bool sel = pendingWild.HasValue && pendingWild.Value == c;
                TableUI.HandSlot(i, hand.Count, sel, out var pos, out float rot);
                RainbowCardView.Face(L, c, pos, TableUI.HandCard,
                    sel ? CardView.GlowTarget : (playable.Contains(c) ? CardView.GlowPlayable : (Color?)null),
                    () => OnHandClick(c), rot, myTurn && !playable.Contains(c));
            }

            UIKit.TextAt(L, StatusText(legal), 32, Color.white, new Vector2(0, -205), new Vector2(1300, 50),
                TextAnchor.MiddleCenter, FontStyle.Bold).gameObject.AddComponent<UnityEngine.UI.Shadow>();

            // кнопки
            float by = -300;
            if (myTurn && me.Hand.Count == 2)
            {
                bool on = me.AnnouncedLast;
                UIKit.Button(L, on ? "Сказано!" : "Последняя!", new Vector2(830, -205), new Vector2(230, 74),
                    on ? new Color(0.85f, 0.6f, 0.15f) : new Color(0.55f, 0.3f, 0.8f), () =>
                    {
                        me.AnnouncedLast = true;
                        SoundManager.Play("transfer");
                        Redraw();
                    }, 28);
            }
            if (canDraw)
            {
                UIKit.Button(L, game.PendingDraw > 0 ? $"Взять +{game.PendingDraw}" : "Взять карту", new Vector2(830, by),
                    new Vector2(230, 74), UIKit.BtnRed, () => Do(RAction.Draw()), 28);
                by -= 90;
            }
            if (legal.Any(a => a.Type == RActionType.Pass))
                UIKit.Button(L, game.BonusPlay ? "Закончить ход" : "Пас", new Vector2(830, by), new Vector2(230, 74),
                    UIKit.BtnGreen, () => Do(RAction.Pass()), 28);

            TableUI.ScorePanel(L, new Vector2(790, -40), match);
            TableUI.LogBox(L, new Vector2(-745, -320), new Vector2(400, 190), log.Skip(Mathf.Max(0, log.Count - 6)).ToList());

            if (pendingWild.HasValue) ColorPicker(L, pendingWild.Value);
        }

        void ColorPicker(Transform L, RCard wild)
        {
            var veil = UIKit.Image(L, "ColorVeil", new Color(0, 0, 0, 0.55f), false);
            UIKit.Stretch(veil.rectTransform);
            var panel = UIKit.Box(veil.transform, new Vector2(0, 40), new Vector2(900, 330), new Color(0.1f, 0.13f, 0.17f, 0.97f));
            UIKit.TextAt(panel.transform, wild.Kind == RKind.Storm ? "Буря! Закажите цвет" : "Закажите цвет", 40, UIKit.Gold,
                new Vector2(0, 110), new Vector2(800, 60), TextAnchor.MiddleCenter, FontStyle.Bold);
            var hand = game.Players[0].Hand;
            for (int i = 0; i < RainbowUtil.Colors.Length; i++)
            {
                var col = RainbowUtil.Colors[i];
                int have = hand.Count(c => c.Color == col);
                UIKit.Button(panel.transform, have > 0 ? $"{have}" : "", new Vector2(-340 + i * 170, -5), new Vector2(150, 150),
                    RainbowCardView.ColorOf(col), () => Do(RAction.Play(wild, col)), 44);
            }
            UIKit.TextAt(panel.transform, "цифра — сколько карт этого цвета у вас", 20, new Color(1, 1, 1, 0.6f),
                new Vector2(0, -95), new Vector2(700, 30));
            UIKit.Button(panel.transform, "Отмена", new Vector2(0, -135), new Vector2(200, 46), UIKit.BtnGray, () =>
            {
                pendingWild = null;
                Redraw();
            }, 24);
        }

        string StatusText(List<RAction> legal)
        {
            if (game.GameOver) return "Игра окончена";
            if (game.Players[0].Out)
                return $"Вы вышли — {game.FinishOrder.IndexOf(0) + 1}-е место. Боты доигрывают за остальные места";
            if (legal.Count == 0) return $"{game.Players[game.Current].Name} думает…";
            if (game.PendingDraw > 0) return $"На вас +{game.PendingDraw}: положите свою +2 или возьмите карты";
            if (game.BonusPlay) return "Дубль! Положите ещё карту или закончите ход";
            if (game.DrewThisTurn) return "Вытянутую карту можно сыграть — или «Пас»";
            return legal.Any(a => a.Type == RActionType.Play)
                ? "Ваш ход — положите подходящую карту"
                : "Ходить нечем — возьмите карту";
        }
    }
}
