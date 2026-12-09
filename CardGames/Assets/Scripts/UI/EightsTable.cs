using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CardGames.Audio;
using CardGames.Core;
using CardGames.Eights;
using UnityEngine;

namespace CardGames.UI
{
    public class EightsTable : MonoBehaviour
    {
        App app;
        GameSettings settings;
        ScoreBook.Match match;
        EightsGame game;
        System.Random rng;
        RectTransform layer;
        Card? pendingEight; // выбранная восьмёрка, ждём выбор масти
        readonly List<string> log = new List<string>();

        public void Init(App app, GameSettings s, RectTransform parent)
        {
            this.app = app;
            settings = s;
            rng = new System.Random();

            var players = new List<EightsPlayer> { new EightsPlayer { Name = "Вы", IsHuman = true } };
            for (int i = 0; i < s.Bots; i++)
                players.Add(new EightsPlayer { Name = $"Бот {i + 1}", Level = s.LevelFor(i) });

            game = new EightsGame(players, rng.Next());
            match = ScoreBook.Current(s, players.Select(p => p.Name).ToList());
            game.Log += AddLog;
            game.Sfx += SoundManager.Play;

            layer = UIKit.NewRect("EightsLayer", parent);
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
                if (game.Players[p].IsHuman)
                {
                    yield return null;
                    continue;
                }
                var a = EightsBot.Choose(game, p, game.Players[p].Level, rng);
                yield return new WaitForSeconds(a.Type == EightsActionType.Pass ? 0.4f : 0.9f);
                game.Apply(p, a);
                Redraw();
            }
            Redraw();
            yield return new WaitForSeconds(0.7f);
            bool won = game.Winner == 0;
            SoundManager.Play(won ? "win" : "lose");
            // места: победитель, дальше — у кого меньше карт осталось
            var places = new List<int> { game.Winner };
            places.AddRange(Enumerable.Range(0, game.Players.Count).Where(i => i != game.Winner)
                .OrderBy(i => game.Players[i].Hand.Count));
            var gained = ScoreBook.RecordPlaces(settings, match, places);
            Redraw(); // панель счёта с новыми очками — под оверлеем
            TableUI.GameOver(layer, won ? "Победа!" : "Поражение",
                won ? "Вы первым избавились от карт." : $"Первым скинул карты {game.Players[game.Winner].Name}.",
                won, app.StartGame, app.ShowMenu,
                $"Счёт · сыграно {match.Rounds} (остальные места — по числу карт)\n{ScoreBook.MatchLine(match, gained)}");
        }

        List<EightsAction> HumanLegal => game.Current == 0 && !game.GameOver ? game.GetLegalActions(0) : new List<EightsAction>();

        void Do(EightsAction a)
        {
            if (game.Apply(0, a))
            {
                pendingEight = null;
                Redraw();
            }
        }

        void OnHandClick(Card c)
        {
            var legal = HumanLegal;
            if (!legal.Any(a => a.Type == EightsActionType.Play && a.Card == c)) return;
            if (c.Rank == 8)
            {
                pendingEight = c;
                Redraw();
                return;
            }
            Do(EightsAction.Play(c));
        }

        void Redraw()
        {
            UIKit.Clear(layer);
            var L = layer;
            var legal = HumanLegal;

            UIKit.Button(L, "‹ Меню", new Vector2(-840, 505), new Vector2(200, 54), UIKit.BtnGray, app.ShowMenu, 26);
            UIKit.TextAt(L, "Восьмёрки", 34, UIKit.Gold, new Vector2(0, 505), new Vector2(800, 54), TextAnchor.MiddleCenter, FontStyle.Bold);

            int bots = game.Players.Count - 1;
            for (int j = 1; j < game.Players.Count; j++)
            {
                var p = game.Players[j];
                string role = game.Current == j && !game.GameOver ? "ходит" : (p.Hand.Count == 1 ? "последняя!" : "");
                TableUI.Opponent(L, TableUI.OpponentPos(j - 1, bots), p.Name, p.Level, p.Hand.Count, role,
                    game.Current == j && !game.GameOver, false);
            }

            // колода добора
            bool canDraw = legal.Any(a => a.Type == EightsActionType.Draw);
            var drawPos = new Vector2(-230, 60);
            if (game.DrawPile.Count > 0)
            {
                for (int i = 0; i < Mathf.Min(3, game.DrawPile.Count); i++)
                    CardView.Back(L, drawPos + new Vector2(-i * 3, i * 3), TableUI.TableCard * 1.05f, 0,
                        i == Mathf.Min(3, game.DrawPile.Count) - 1 && canDraw ? CardView.GlowPlayable : (Color?)null,
                        canDraw ? () => Do(EightsAction.Draw()) : (System.Action)null);
            }
            UIKit.TextAt(L, $"колода: {game.DrawPile.Count}", 24, Color.white, drawPos + new Vector2(0, -125), new Vector2(240, 34));

            // сброс
            var discPos = new Vector2(30, 60);
            int dn = game.DiscardPile.Count;
            for (int i = Mathf.Max(0, dn - 3); i < dn; i++)
            {
                float rot = ((i * 37) % 21) - 10;
                CardView.Face(L, game.DiscardPile[i], discPos + new Vector2((i - dn + 1) * 6, 0), TableUI.TableCard * 1.05f, rot: rot);
            }
            if (game.PendingDraw > 0)
                UIKit.TextAt(L, $"+{game.PendingDraw}", 64, new Color(1f, 0.4f, 0.35f), discPos + new Vector2(150, 70),
                    new Vector2(160, 80), TextAnchor.MiddleCenter, FontStyle.Bold);

            // масть и направление
            var suitBox = UIKit.Box(L, new Vector2(330, 60), new Vector2(220, 190), new Color(0, 0, 0, 0.35f));
            var sc = (game.CurrentSuit == Suit.Hearts || game.CurrentSuit == Suit.Diamonds) ? new Color(1f, 0.4f, 0.4f) : Color.white;
            UIKit.TextAt(suitBox.transform, "масть", 22, new Color(1, 1, 1, 0.7f), new Vector2(0, 68), new Vector2(200, 30));
            UIKit.TextAt(suitBox.transform, CardUtil.SuitSymbol(game.CurrentSuit), 96, sc, new Vector2(0, 4), new Vector2(200, 110));
            UIKit.TextAt(suitBox.transform, (game.Direction > 0 ? "по кругу →" : "← обратно"), 22, UIKit.Gold,
                new Vector2(0, -70), new Vector2(200, 30));

            UIKit.TextAt(L, "<b>8</b> — заказ масти\n<b>2</b> — следующий берёт 2\n<b>Т</b> — пропуск хода\n<b>Д</b> — разворот",
                22, new Color(0.9f, 0.95f, 0.9f, 0.85f), new Vector2(-760, 60), new Vector2(300, 140), TextAnchor.MiddleLeft);

            // рука
            var hand = game.Players[0].Hand.OrderBy(c => (int)c.Suit).ThenBy(c => c.Rank).ToList();
            var playable = new HashSet<Card>(legal.Where(a => a.Type == EightsActionType.Play).Select(a => a.Card));
            bool myTurn = legal.Count > 0;
            TableUI.Hand(L, hand,
                c => playable.Contains(c) ? CardView.GlowPlayable : (Color?)null,
                c => pendingEight.HasValue && pendingEight.Value == c,
                c => myTurn && !playable.Contains(c),
                OnHandClick);

            UIKit.TextAt(L, StatusText(legal), 32, Color.white, new Vector2(0, -205), new Vector2(1300, 50),
                TextAnchor.MiddleCenter, FontStyle.Bold).gameObject.AddComponent<UnityEngine.UI.Shadow>();

            float by = -300;
            if (canDraw)
            {
                UIKit.Button(L, game.PendingDraw > 0 ? $"Взять +{game.PendingDraw}" : "Взять карту", new Vector2(830, by),
                    new Vector2(220, 74), UIKit.BtnRed, () => Do(EightsAction.Draw()), 28);
                by -= 90;
            }
            if (legal.Any(a => a.Type == EightsActionType.Pass))
                UIKit.Button(L, "Пас", new Vector2(830, by), new Vector2(220, 74), UIKit.BtnGreen, () => Do(EightsAction.Pass()), 32);

            TableUI.ScorePanel(L, new Vector2(790, -40), match);
            TableUI.LogBox(L, new Vector2(-760, -320), new Vector2(380, 190), log.Skip(Mathf.Max(0, log.Count - 6)).ToList());

            if (pendingEight.HasValue) SuitPicker(L, pendingEight.Value);
        }

        void SuitPicker(Transform L, Card eight)
        {
            var veil = UIKit.Image(L, "SuitVeil", new Color(0, 0, 0, 0.55f), false);
            UIKit.Stretch(veil.rectTransform);
            var panel = UIKit.Box(veil.transform, new Vector2(0, 40), new Vector2(820, 320), new Color(0.1f, 0.13f, 0.17f, 0.97f));
            UIKit.TextAt(panel.transform, "Закажите масть", 40, UIKit.Gold, new Vector2(0, 105), new Vector2(700, 60),
                TextAnchor.MiddleCenter, FontStyle.Bold);
            for (int i = 0; i < 4; i++)
            {
                var s = CardUtil.AllSuits[i];
                bool red = s == Suit.Hearts || s == Suit.Diamonds;
                var b = UIKit.Button(panel.transform, CardUtil.SuitSymbol(s), new Vector2(-285 + i * 190, -10), new Vector2(160, 150),
                    red ? new Color(0.7f, 0.15f, 0.2f) : new Color(0.15f, 0.17f, 0.22f), () => Do(EightsAction.Play(eight, s)), 90);
            }
            UIKit.Button(panel.transform, "Отмена", new Vector2(0, -125), new Vector2(200, 50), UIKit.BtnGray, () =>
            {
                pendingEight = null;
                Redraw();
            }, 24);
        }

        string StatusText(List<EightsAction> legal)
        {
            if (game.GameOver) return "Игра окончена";
            if (legal.Count == 0) return $"{game.Players[game.Current].Name} думает…";
            if (game.PendingDraw > 0) return $"На вас +{game.PendingDraw}: положите двойку или возьмите карты";
            if (game.DrewThisTurn) return "Вытянутую карту можно сыграть — или «Пас»";
            return legal.Any(a => a.Type == EightsActionType.Play)
                ? "Ваш ход — положите подходящую карту"
                : "Ходить нечем — возьмите карту";
        }
    }
}
