using System;
using CardGames.Rainbow;
using UnityEngine;
using UnityEngine.UI;

namespace CardGames.UI
{
    /// <summary>Отрисовка карт «Радуги»: цветное поле, крупный знак, у джокеров — радужные полосы.</summary>
    public static class RainbowCardView
    {
        public static Color ColorOf(RColor c)
        {
            switch (c)
            {
                case RColor.Red: return new Color(0.86f, 0.22f, 0.24f);
                case RColor.Yellow: return new Color(0.96f, 0.74f, 0.12f);
                case RColor.Green: return new Color(0.2f, 0.66f, 0.36f);
                case RColor.Blue: return new Color(0.2f, 0.45f, 0.88f);
                case RColor.Purple: return new Color(0.58f, 0.32f, 0.8f);
                default: return new Color(0.13f, 0.13f, 0.16f);
            }
        }

        public static RectTransform Face(Transform parent, RCard c, Vector2 pos, Vector2 size,
            Color? glow = null, Action onClick = null, float rot = 0, bool dim = false)
        {
            var root = CardView.Root(parent, "RCard " + c.Id, pos, size, rot, glow);
            float w = size.x;

            var outer = UIKit.Image(root, "Outer", CardView.Paper);
            UIKit.Stretch(outer.rectTransform);

            var field = UIKit.Image(outer.transform, "Field", ColorOf(c.Color));
            UIKit.Stretch(field.rectTransform, w * 0.06f);
            field.raycastTarget = false;

            if (c.IsWild)
            {
                // радужная лента по центру
                field.gameObject.AddComponent<RectMask2D>();
                var band = UIKit.NewRect("Band", field.transform);
                UIKit.Place(band, new Vector2(0, 0), new Vector2(w * 0.88f, w * 0.62f));
                band.localRotation = Quaternion.Euler(0, 0, 18);
                int k = RainbowUtil.Colors.Length;
                for (int i = 0; i < k; i++)
                {
                    var stripe = UIKit.Image(band, "Stripe", ColorOf(RainbowUtil.Colors[i]), false);
                    var rt = stripe.rectTransform;
                    rt.anchorMin = new Vector2(0, i / (float)k);
                    rt.anchorMax = new Vector2(1, (i + 1) / (float)k);
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                    stripe.raycastTarget = false;
                }
                var title = UIKit.TextAt(field.transform, c.Kind == RKind.Storm ? "БУРЯ\n<size=" + Mathf.RoundToInt(w * 0.13f) + ">+1 всем</size>" : "РАДУГА",
                    Mathf.RoundToInt(w * 0.17f), Color.white, new Vector2(0, 0), new Vector2(w, w * 0.8f),
                    TextAnchor.MiddleCenter, FontStyle.Bold);
                Outline(title);
            }
            else
            {
                // светлый ромб-медальон под знаком
                var medal = UIKit.Image(field.transform, "Medal", new Color(1, 1, 1, 0.92f));
                UIKit.Place(medal.rectTransform, Vector2.zero, new Vector2(w * 0.58f, w * 0.58f));
                medal.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                medal.raycastTarget = false;

                bool small = c.Kind == RKind.Plus2 || c.Kind == RKind.Double;
                UIKit.TextAt(field.transform, c.Symbol, Mathf.RoundToInt(w * (small ? 0.36f : 0.46f)),
                    ColorOf(c.Color) * 0.85f + new Color(0, 0, 0, 0.15f), new Vector2(0, -w * 0.01f),
                    new Vector2(w, w), TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            Corner(field.transform, c, w, true);
            Corner(field.transform, c, w, false);

            if (dim)
            {
                var veil = UIKit.Image(outer.transform, "Dim", new Color(0, 0, 0, 0.35f));
                UIKit.Stretch(veil.rectTransform);
                veil.raycastTarget = false;
            }

            if (onClick != null)
            {
                var b = outer.gameObject.AddComponent<Button>();
                b.targetGraphic = outer;
                b.onClick.AddListener(() => onClick());
            }
            return root;
        }

        static void Corner(Transform field, RCard c, float w, bool topLeft)
        {
            string s = c.IsWild ? (c.Kind == RKind.Storm ? "Б" : "Р") : c.Symbol;
            var t = UIKit.TextAt(field, s, Mathf.RoundToInt(w * 0.17f), Color.white, Vector2.zero,
                new Vector2(w * 0.34f, w * 0.24f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Outline(t);
            var rt = t.rectTransform;
            if (topLeft)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0, 1);
                rt.anchoredPosition = new Vector2(w * 0.01f, -w * 0.02f);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(1, 0);
                rt.pivot = new Vector2(0, 1);
                rt.anchoredPosition = new Vector2(-w * 0.01f, w * 0.02f);
                rt.localRotation = Quaternion.Euler(0, 0, 180);
            }
        }

        static void Outline(Text t)
        {
            var o = t.gameObject.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = new Color(0, 0, 0, 0.45f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>Рубашка «Радуги»: тёмная карта с радужной диагональю.</summary>
        public static RectTransform Back(Transform parent, Vector2 pos, Vector2 size, float rot = 0,
            Color? glow = null, Action onClick = null)
        {
            var root = CardView.Root(parent, "RBack", pos, size, rot, glow);
            var outer = UIKit.Image(root, "Outer", CardView.Paper);
            UIKit.Stretch(outer.rectTransform);
            var field = UIKit.Image(outer.transform, "Field", new Color(0.12f, 0.12f, 0.17f));
            UIKit.Stretch(field.rectTransform, Mathf.Max(3f, size.x * 0.06f));
            field.raycastTarget = false;

            var band = UIKit.NewRect("Band", field.transform);
            UIKit.Place(band, Vector2.zero, new Vector2(size.x * 0.5f, size.y * 1.1f));
            band.localRotation = Quaternion.Euler(0, 0, -25);
            int k = RainbowUtil.Colors.Length;
            for (int i = 0; i < k; i++)
            {
                var stripe = UIKit.Image(band, "Stripe", ColorOf(RainbowUtil.Colors[i]), false);
                var rt = stripe.rectTransform;
                rt.anchorMin = new Vector2(i / (float)k, 0);
                rt.anchorMax = new Vector2((i + 1) / (float)k, 1);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                stripe.raycastTarget = false;
            }
            field.gameObject.AddComponent<RectMask2D>(); // обрезаем ленту по полю

            if (onClick != null)
            {
                var b = outer.gameObject.AddComponent<Button>();
                b.targetGraphic = outer;
                b.onClick.AddListener(() => onClick());
            }
            return root;
        }
    }
}
