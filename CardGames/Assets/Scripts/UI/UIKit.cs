using System;
using CardGames.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace CardGames.UI
{
    /// <summary>Минимальный набор для построения uGUI из кода (без префабов).</summary>
    public static class UIKit
    {
        public static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
        public static readonly Color Dark = new Color(0.08f, 0.1f, 0.12f, 0.85f);
        public static readonly Color Btn = new Color(0.2f, 0.45f, 0.75f);
        public static readonly Color BtnGreen = new Color(0.2f, 0.6f, 0.3f);
        public static readonly Color BtnRed = new Color(0.75f, 0.25f, 0.22f);
        public static readonly Color BtnGray = new Color(0.25f, 0.28f, 0.32f);

        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        static Sprite rounded;
        public static Sprite Rounded
        {
            get
            {
                if (rounded == null) rounded = MakeRounded(64, 16);
                return rounded;
            }
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        public static Sprite RadialGradient(Color center, Color edge)
        {
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - s / 2f) / (s / 2f), dy = (y - s / 2f) / (s / 2f);
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.3f);
                px[y * s + x] = Color.Lerp(center, edge, d * d);
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt, float pad = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        public static Image Image(Transform parent, string name, Color color, bool rounded = true)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded)
            {
                img.sprite = Rounded;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }
            return img;
        }

        public static Image Box(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            var img = Image(parent, "Box", color);
            Place(img.rectTransform, pos, size);
            img.raycastTarget = false;
            return img;
        }

        public static Text Text(Transform parent, string s, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect("Text", parent);
            Stretch(rt);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = s;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        public static Text TextAt(Transform parent, string s, int size, Color color, Vector2 pos, Vector2 box,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var t = Text(parent, s, size, color, align, style);
            Place(t.rectTransform, pos, box);
            return t;
        }

        public static Button Button(Transform parent, string label, Vector2 pos, Vector2 size, Color bg,
            Action onClick, int fontSize = 30)
        {
            var img = Image(parent, "Btn " + label, bg);
            Place(img.rectTransform, pos, size);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = cb;
            b.onClick.AddListener(() =>
            {
                SoundManager.Play("click");
                onClick?.Invoke();
            });
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(0, -4);
            shadow.effectColor = new Color(0, 0, 0, 0.4f);
            Text(img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            return b;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }
}
