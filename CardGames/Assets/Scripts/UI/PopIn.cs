using UnityEngine;

namespace CardGames.UI
{
    /// <summary>Короткая анимация «шлепка» карты: прилетает со смещением и чуть крупнее.</summary>
    public class PopIn : MonoBehaviour
    {
        public Vector2 From;
        public float Duration = 0.22f;
        float t;
        Vector2 target;
        RectTransform rt;

        public static void Play(RectTransform rt, Vector2 fromOffset)
        {
            var p = rt.gameObject.AddComponent<PopIn>();
            p.From = fromOffset;
        }

        void Start()
        {
            rt = (RectTransform)transform;
            target = rt.anchoredPosition;
            Apply(0);
        }

        void Update()
        {
            t += Time.deltaTime / Duration;
            Apply(Mathf.Clamp01(t));
            if (t >= 1f) Destroy(this);
        }

        void Apply(float k)
        {
            float e = 1f - (1f - k) * (1f - k) * (1f - k); // ease-out cubic
            rt.anchoredPosition = Vector2.Lerp(target + From, target, e);
            float s = Mathf.Lerp(1.25f, 1f, e);
            rt.localScale = new Vector3(s, s, 1);
        }
    }
}
