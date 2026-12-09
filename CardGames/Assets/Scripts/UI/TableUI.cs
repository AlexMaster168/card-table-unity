using System;
using System.Collections.Generic;
using CardGames.Core;
using UnityEngine;

namespace CardGames.UI
{
    /// <summary>Общие куски стола: панели соперников, рука, лог, экран конца игры.</summary>
    public static class TableUI
    {
        public static readonly Vector2 HandCard = new Vector2(130, 182);
        public static readonly Vector2 TableCard = new Vector2(120, 168);

        public static Vector2 OpponentPos(int index, int count)
        {
            float spacing = count <= 2 ? 620 : 520;
            float x = (index - (count - 1) / 2f) * spacing;
            return new Vector2(x, 335);
        }

        public static void Opponent(Transform parent, Vector2 pos, string name, BotLevel level, int cards,
            string role, bool active, bool isOut, bool rainbowBacks = false)
        {
            if (active)
            {
                var glow = UIKit.Box(parent, pos, new Vector2(392, 212), new Color(1f, 0.82f, 0.3f, 0.9f));
                glow.name = "ActiveGlow";
            }
            var panel = UIKit.Box(parent, pos, new Vector2(380, 200), isOut ? new Color(0.05f, 0.07f, 0.08f, 0.5f) : UIKit.Dark);
            var t = panel.transform;

            UIKit.TextAt(t, $"<b>{name}</b>  <size=20><color=#9fb3c8>{CardUtil.LevelName(level)}</color></size>", 28,
                Color.white, new Vector2(0, 74), new Vector2(360, 40));

            if (isOut)
            {
                UIKit.TextAt(t, "вышел из игры", 26, new Color(0.6f, 0.9f, 0.6f), new Vector2(0, -5), new Vector2(360, 60));
                return;
            }

            var small = new Vector2(56, 78);
            int shown = Mathf.Min(cards, 18);
            float spacing = shown <= 1 ? 0 : Mathf.Min(26f, 260f / (shown - 1));
            float x0 = -(shown - 1) * spacing / 2f;
            for (int i = 0; i < shown; i++)
            {
                var p = new Vector2(x0 + i * spacing, 8);
                float r = (i - (shown - 1) / 2f) * -1.5f;
                if (rainbowBacks) RainbowCardView.Back(t, p, small, r);
                else CardView.Back(t, p, small, r);
            }

            UIKit.TextAt(t, $"карт: {cards}", 22, new Color(0.85f, 0.9f, 1f), new Vector2(-110, -76), new Vector2(150, 30), TextAnchor.MiddleLeft);
            if (!string.IsNullOrEmpty(role))
                UIKit.TextAt(t, role, 24, UIKit.Gold, new Vector2(90, -76), new Vector2(190, 30), TextAnchor.MiddleRight, FontStyle.Bold);
        }

        public static void Hand(Transform parent, List<Card> hand, Func<Card, Color?> glowOf, Func<Card, bool> isSelected,
            Func<Card, bool> isDim, Action<Card> onClick)
        {
            int n = hand.Count;
            for (int i = 0; i < n; i++)
            {
                var c = hand[i];
                bool sel = isSelected(c);
                HandSlot(i, n, sel, out var pos, out float rot);
                CardView.Face(parent, c, pos, HandCard,
                    sel ? CardView.GlowTarget : glowOf(c), () => onClick(c), rot, isDim(c));
            }
        }

        /// <summary>Позиция карты в веере руки игрока.</summary>
        public static void HandSlot(int i, int n, bool selected, out Vector2 pos, out float rot)
        {
            float spacing = n <= 1 ? 0 : Mathf.Min(118f, 1250f / (n - 1));
            float x0 = -(n - 1) * spacing / 2f;
            float curve = i - (n - 1) / 2f;
            pos = new Vector2(x0 + i * spacing, -395 + (selected ? 40 : 0) - Mathf.Abs(curve) * 2f);
            rot = -curve * 0.8f;
        }

        public static void LogBox(Transform parent, Vector2 pos, Vector2 size, List<string> lines)
        {
            var box = UIKit.Box(parent, pos, size, new Color(0, 0, 0, 0.35f));
            var txt = UIKit.Text(box.transform, string.Join("\n", lines), 20, new Color(0.9f, 0.95f, 1f, 0.9f),
                TextAnchor.LowerLeft);
            txt.rectTransform.offsetMin = new Vector2(14, 10);
            txt.rectTransform.offsetMax = new Vector2(-14, -10);
        }

        public static void GameOver(Transform parent, string title, string subtitle, bool good, Action again, Action menu)
        {
            var veil = UIKit.Image(parent, "GameOverVeil", new Color(0, 0, 0, 0.6f), false);
            UIKit.Stretch(veil.rectTransform);
            veil.raycastTarget = true;
            var panel = UIKit.Box(veil.transform, new Vector2(0, 20), new Vector2(760, 420), new Color(0.1f, 0.13f, 0.17f, 0.97f));
            UIKit.TextAt(panel.transform, title, 56, good ? UIKit.Gold : new Color(1f, 0.5f, 0.45f),
                new Vector2(0, 110), new Vector2(720, 90), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.TextAt(panel.transform, subtitle, 28, Color.white, new Vector2(0, 20), new Vector2(700, 90));
            UIKit.Button(panel.transform, "Ещё раз", new Vector2(-150, -120), new Vector2(260, 80), UIKit.BtnGreen, again, 32);
            UIKit.Button(panel.transform, "В меню", new Vector2(150, -120), new Vector2(260, 80), UIKit.BtnGray, menu, 32);
        }
    }
}
