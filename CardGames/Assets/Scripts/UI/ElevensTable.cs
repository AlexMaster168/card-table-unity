using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CardGames.Audio;
using CardGames.Elevens;
using UnityEngine;

namespace CardGames.UI
{
    /// <summary>Стол пасьянса «Одиннадцать»: сетка 3×3, выбор карт кликом.</summary>
    public class ElevensTable : MonoBehaviour
    {
        App app;
        GameSettings settings;
        ScoreBook.Match match;
        ElevensGame game;
        RectTransform layer;
        readonly List<int> selected = new List<int>();
        int[] hint;
        bool finished;
        readonly List<string> log = new List<string>();

        static readonly Vector2 CardSize = new Vector2(150, 210);

        public void Init(App app, GameSettings s, RectTransform parent)
        {
            this.app = app;
            settings = s;
            game = new ElevensGame(new System.Random().Next());
            game.Log += AddLog;
            game.Sfx += SoundManager.Play;
            match = ScoreBook.Current(s, new[] { "Сошлось" });

            layer = UIKit.NewRect("ElevensLayer", parent);
            UIKit.Stretch(layer);
            AddLog("Убирайте пары на 11 и тройки В+Д+К.");
            SoundManager.Play("deal");
            Redraw();
            if (App.DebugAutoHuman) StartCoroutine(AutoPlay());
            else if (game.GameOver) StartCoroutine(Finish());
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

        static Vector2 SlotPos(int i) => new Vector2((i % 3 - 1) * 185, 245 - (i / 3) * 240);

        void OnCardClick(int slot)
        {
            if (game.GameOver) return;
            hint = null;
            if (selected.Contains(slot)) selected.Remove(slot);
            else
            {
                selected.Add(slot);
                if (!game.IsPartialSet(selected))
                {
                    selected.Clear(); // не складывается — начинаем выбор с этой карты
                    selected.Add(slot);
                }
            }
            SoundManager.Play("click");
            if (game.IsValidSet(selected))
            {
                game.Remove(selected.ToList());
                selected.Clear();
                if (game.GameOver) StartCoroutine(Finish());
            }
            Redraw();
        }

        IEnumerator AutoPlay()
        {
            while (!game.GameOver)
            {
                yield return new WaitForSeconds(0.5f);
                var moves = game.AllMoves();
                if (moves.Count == 0) break;
                game.Remove(moves[0]);
                Redraw();
            }
            yield return Finish();
        }

        IEnumerator Finish()
        {
            if (finished) yield break;
            finished = true;
            Redraw();
            yield return new WaitForSeconds(0.8f);
            SoundManager.Play(game.Won ? "win" : "lose");
            var gained = ScoreBook.RecordSolo(settings, match, game.Won);
            Redraw(); // панель счёта с новыми очками — под оверлеем
            TableUI.GameOver(layer, game.Won ? "Сошлось!" : "Не сошлось",
                game.Won ? "Все 52 карты убраны." : $"Ходов больше нет. Убрано {game.Cleared} из 52 карт.",
                game.Won, app.StartGame, app.ShowMenu,
                $"Раскладов {match.Rounds} · сошлось {match.Points[0]}" + (gained[0] > 0 ? " <color=#8fe08f>+1</color>" : ""));
        }

        void Redraw()
        {
            UIKit.Clear(layer);
            var L = layer;

            UIKit.Button(L, "‹ Меню", new Vector2(-840, 505), new Vector2(200, 54), UIKit.BtnGray, app.ShowMenu, 26);
            UIKit.TextAt(L, "Одиннадцать", 34, UIKit.Gold, new Vector2(0, 505), new Vector2(800, 54), TextAnchor.MiddleCenter, FontStyle.Bold);

            // колода
            var stockPos = new Vector2(-560, 130);
            int sc = Mathf.Min(3, game.Stock.Count);
            for (int i = 0; i < sc; i++)
                CardView.Back(L, stockPos + new Vector2(-i * 3, i * 3), CardSize);
            UIKit.TextAt(L, game.Stock.Count > 0 ? $"в колоде: {game.Stock.Count}" : "колода пуста", 24, Color.white,
                stockPos + new Vector2(0, -140), new Vector2(240, 34));
            UIKit.TextAt(L, $"убрано: {game.Cleared} из 52", 24, UIKit.Gold, stockPos + new Vector2(0, -175), new Vector2(260, 34));

            // сетка 3×3
            var hintSet = hint != null ? new HashSet<int>(hint) : new HashSet<int>();
            for (int i = 0; i < ElevensGame.Slots; i++)
            {
                var pos = SlotPos(i);
                var c = game.Layout[i];
                if (!c.HasValue)
                {
                    UIKit.Box(L, pos, CardSize, new Color(0, 0, 0, 0.18f));
                    continue;
                }
                int slot = i;
                bool sel = selected.Contains(i);
                Color? glow = sel ? CardView.GlowTarget : hintSet.Contains(i) ? CardView.GlowPlayable : (Color?)null;
                CardView.Face(L, c.Value, pos + (sel ? new Vector2(0, 14) : Vector2.zero), CardSize, glow,
                    game.GameOver ? (System.Action)null : () => OnCardClick(slot));
            }

            // правила
            UIKit.TextAt(L,
                "Убирайте <b>пары с суммой 11</b>:\nТ+10, 2+9, 3+8, 4+7, 5+6\n\n" +
                "Картинки убираются только\n<b>тройкой В + Д + К</b>\n\n" +
                "Пустые места закрываются\nкартами из колоды.\nУбрали все 52 — сошлось!",
                22, new Color(0.9f, 0.95f, 0.9f, 0.85f), new Vector2(-745, -250), new Vector2(380, 300), TextAnchor.MiddleLeft);

            string status = game.GameOver
                ? (game.Won ? "Пасьянс сошёлся!" : "Ходов больше нет")
                : selected.Count > 0 ? "Выберите карты в пару (сумма 11) или В+Д+К" : "Кликайте карты, чтобы убрать набор";
            UIKit.TextAt(L, status, 30, Color.white, new Vector2(0, -400), new Vector2(1100, 50),
                TextAnchor.MiddleCenter, FontStyle.Bold).gameObject.AddComponent<UnityEngine.UI.Shadow>();

            if (!game.GameOver)
            {
                UIKit.Button(L, "Подсказка", new Vector2(830, -300), new Vector2(230, 74), UIKit.Btn, () =>
                {
                    var moves = game.AllMoves();
                    hint = moves.Count > 0 ? moves[0] : null;
                    selected.Clear();
                    Redraw();
                }, 28);
                UIKit.Button(L, "Новый расклад", new Vector2(830, -390), new Vector2(230, 74), UIKit.BtnRed, app.StartGame, 26);
            }

            TableUI.ScorePanel(L, new Vector2(790, -40), match);
            TableUI.LogBox(L, new Vector2(560, 300), new Vector2(380, 150), log.Skip(Mathf.Max(0, log.Count - 4)).ToList());
        }
    }
}
