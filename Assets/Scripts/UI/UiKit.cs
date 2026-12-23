using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using MHCardGame.Core;

namespace MHCardGame.UI
{
    /// <summary>Tiny helpers to build uGUI from code, so the game needs no scene setup or prefabs.</summary>
    public static class UiKit
    {
        public static readonly Color Bg = new Color(0.07f, 0.08f, 0.11f);
        public static readonly Color PanelCol = new Color(0.13f, 0.15f, 0.20f);
        public static readonly Color Neutral = new Color(0.25f, 0.28f, 0.35f);
        public static readonly Color Accent = new Color(0.92f, 0.66f, 0.15f);
        public static readonly Color TextCol = new Color(0.93f, 0.94f, 0.96f);
        public static readonly Color Dim = new Color(0.62f, 0.66f, 0.74f);
        public static readonly Color HpCol = new Color(0.30f, 0.78f, 0.38f);
        public static readonly Color ShieldCol = new Color(0.45f, 0.70f, 0.95f);

        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null)
                {
#if UNITY_2022_2_OR_NEWER
                    font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                    font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
                    if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
                }
                return font;
            }
        }

        public static Color ElementColor(Element e)
        {
            switch (e)
            {
                case Element.Fire: return new Color(0.88f, 0.32f, 0.16f);
                case Element.Water: return new Color(0.22f, 0.52f, 0.92f);
                case Element.Ice: return new Color(0.55f, 0.85f, 0.95f);
                case Element.Thunder: return new Color(0.95f, 0.84f, 0.22f);
                case Element.Dragon: return new Color(0.62f, 0.25f, 0.72f);
                case Element.Blast: return new Color(0.96f, 0.55f, 0.10f);
                case Element.Poison: return new Color(0.42f, 0.76f, 0.30f);
                default: return new Color(0.66f, 0.66f, 0.72f); // Paralysis
            }
        }

        public static RectTransform NewRect(Transform parent, string name, float x0, float y0, float x1, float y1, float pad = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color c, float x0, float y0, float x1, float y1, float pad = 0f)
        {
            var rt = NewRect(parent, name, x0, y0, x1, y1, pad);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color c, TextAnchor anchor,
                                 float x0, float y0, float x1, float y1, float pad = 0f, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect(parent, "Text", x0, y0, x1, y1, pad);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        public static Button Btn(Transform parent, string label, Color bg, UnityAction onClick,
                                 float x0, float y0, float x1, float y1, float pad = 4f, int size = 28)
        {
            var rt = NewRect(parent, "Button_" + label, x0, y0, x1, y1, pad);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bg;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.88f, 0.88f, 0.88f);
            cb.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            cb.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            var t = Label(rt, label, size, bg.grayscale > 0.6f ? Color.black : TextCol, TextAnchor.MiddleCenter, 0, 0, 1, 1, 6f, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return b;
        }

        /// <summary>Creates a bar (background + fill). Returns the fill rect; change it with SetFill.</summary>
        public static RectTransform Bar(Transform parent, Color back, Color fill, float x0, float y0, float x1, float y1)
        {
            var bg = Panel(parent, "BarBg", back, x0, y0, x1, y1);
            var f = Panel(bg.transform, "BarFill", fill, 0, 0, 1, 1);
            return f.rectTransform;
        }

        public static void SetFill(RectTransform fill, float ratio)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.offsetMax = Vector2.zero;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }

        public static Image Portrait(Transform parent, MonsterPortraitDatabase db, string monsterName,
                             float x0, float y0, float x1, float y1,
                             float pad = 4f, Sprite fallback = null, bool preserveAspect = true)
        {
        var img = Panel(parent, "Portrait_" + monsterName, Color.white, x0, y0, x1, y1, pad);
        img.preserveAspect = preserveAspect;

        var matcher = img.gameObject.AddComponent<MonsterPortraitMatcher>();
        matcher.database = db;
        matcher.portraitImage = img;
        matcher.fallbackSprite = fallback;
        matcher.testOnStart = false;
        matcher.ApplyByMonsterName(monsterName);

        return img;
        }
    }
}
