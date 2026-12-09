using System;
using CardGames.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGames.UI
{
    /// <summary>Рисует карту (лицо или рубашку) из UI-примитивов.</summary>
    public static class CardView
    {
        public static readonly Color RedInk = new Color(0.82f, 0.1f, 0.16f);
        public static readonly Color BlackInk = new Color(0.1f, 0.1f, 0.14f);
        public static readonly Color Paper = new Color(0.99f, 0.98f, 0.95f);
        public static readonly Color GlowPlayable = new Color(1f, 0.85f, 0.25f, 0.95f);
        public static readonly Color GlowTarget = new Color(0.3f, 1f, 0.45f, 0.95f);

        public static RectTransform Root(Transform parent, string name, Vector2 pos, Vector2 size, float rot, Color? glow)
        {
            var root = UIKit.NewRect(name, parent);
            UIKit.Place(root, pos, size);
            root.localRotation = Quaternion.Euler(0, 0, rot);

            var sh = UIKit.Image(root, "Shadow", new Color(0, 0, 0, 0.35f));
            UIKit.Stretch(sh.rectTransform);
            sh.rectTransform.offsetMin = new Vector2(-1, -6);
            sh.rectTransform.offsetMax = new Vector2(4, -1);
            sh.raycastTarget = false;

            if (glow.HasValue)
            {
                var gl = UIKit.Image(root, "Glow", glow.Value);
                UIKit.Stretch(gl.rectTransform, -7);
                gl.raycastTarget = false;
            }
            return root;
        }

        public static RectTransform Face(Transform parent, Card c, Vector2 pos, Vector2 size,
            Color? glow = null, Action onClick = null, float rot = 0, bool dim = false)
        {
            var root = Root(parent, "Card " + c, pos, size, rot, glow);
            var face = UIKit.Image(root, "Face", dim ? new Color(0.8f, 0.8f, 0.78f) : Paper);
            UIKit.Stretch(face.rectTransform);

            var ink = c.IsRed ? RedInk : BlackInk;
            float w = size.x;
            string rank = CardUtil.RankName(c.Rank);
            string suit = CardUtil.SuitSymbol(c.Suit);
            int cornerSize = Mathf.RoundToInt(w * 0.2f);

            var tl = UIKit.TextAt(face.transform, rank + "\n" + suit, cornerSize, ink,
                Vector2.zero, new Vector2(w * 0.32f, w * 0.5f), TextAnchor.UpperCenter, FontStyle.Bold);
            tl.lineSpacing = 0.85f;
            var trt = tl.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0, 1);
            trt.pivot = new Vector2(0, 1);
            trt.anchoredPosition = new Vector2(w * 0.02f, -w * 0.04f);

            var br = UIKit.TextAt(face.transform, rank + "\n" + suit, cornerSize, ink,
                Vector2.zero, new Vector2(w * 0.32f, w * 0.5f), TextAnchor.UpperCenter, FontStyle.Bold);
            br.lineSpacing = 0.85f;
            var brt = br.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(1, 0);
            brt.pivot = new Vector2(0, 1);
            brt.anchoredPosition = new Vector2(-w * 0.02f, w * 0.04f);
            brt.localRotation = Quaternion.Euler(0, 0, 180);

            if (c.Rank >= 11 && c.Rank <= 13)
            {
                var frame = UIKit.Image(face.transform, "Frame", new Color(ink.r, ink.g, ink.b, 0.12f));
                UIKit.Stretch(frame.rectTransform, w * 0.2f);
                frame.raycastTarget = false;
                UIKit.Text(frame.transform, rank + "\n" + suit, Mathf.RoundToInt(w * 0.3f), ink,
                    TextAnchor.MiddleCenter, FontStyle.Bold).lineSpacing = 0.9f;
            }
            else
            {
                UIKit.TextAt(face.transform, suit, Mathf.RoundToInt(w * (c.Rank == 14 ? 0.62f : 0.48f)), ink,
                    new Vector2(0, -w * 0.02f), new Vector2(w, w));
            }

            if (dim)
            {
                var veil = UIKit.Image(face.transform, "Dim", new Color(0, 0, 0, 0.18f));
                UIKit.Stretch(veil.rectTransform);
                veil.raycastTarget = false;
            }

            if (onClick != null)
            {
                var b = face.gameObject.AddComponent<Button>();
                b.targetGraphic = face;
                b.onClick.AddListener(() => onClick());
            }
            return root;
        }

        public static RectTransform Back(Transform parent, Vector2 pos, Vector2 size, float rot = 0,
            Color? glow = null, Action onClick = null)
        {
            var root = Root(parent, "Back", pos, size, rot, glow);
            var outer = UIKit.Image(root, "Outer", Paper);
            UIKit.Stretch(outer.rectTransform);
            var inner = UIKit.Image(outer.transform, "Inner", new Color(0.55f, 0.1f, 0.17f));
            UIKit.Stretch(inner.rectTransform, Mathf.Max(3f, size.x * 0.07f));
            inner.raycastTarget = false;
            var inner2 = UIKit.Image(inner.transform, "Inner2", new Color(0.68f, 0.18f, 0.24f));
            UIKit.Stretch(inner2.rectTransform, Mathf.Max(2f, size.x * 0.06f));
            inner2.raycastTarget = false;
            if (size.x >= 70)
                UIKit.Text(inner2.transform, "♠ ♥\n♣ ♦", Mathf.RoundToInt(size.x * 0.17f),
                    new Color(1, 0.9f, 0.8f, 0.45f));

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
