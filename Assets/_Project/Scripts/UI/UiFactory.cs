using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>Builds uGUI elements from code so every screen is plain, reviewable C#.</summary>
    public static class UiFactory
    {
        public static RectTransform Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = color.a > 0f;
            return (RectTransform)go.transform;
        }

        /// <summary>An invisible container that does not block clicks.</summary>
        public static RectTransform Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static TMP_Text Text(Transform parent, string name, string text, int size,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.enableAutoSizing = true; // shrink rather than overflow on long labels and narrow screens
            tmp.SetSize(size);
            tmp.alignment = align;
            tmp.color = UiTheme.Text;
            tmp.fontStyle = FontStyles.Bold;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = true;
            ((RectTransform)go.transform).sizeDelta = new Vector2(UiTheme.ButtonWidth, size * 1.6f);
            return tmp;
        }

        public static Button Button(Transform parent, string name, string label, Action onClick, Color? color = null)
        {
            var rect = Panel(parent, name, color ?? UiTheme.Accent);
            rect.sizeDelta = new Vector2(UiTheme.ButtonWidth, UiTheme.ButtonHeight);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var text = Text(rect, "Label", label, UiTheme.BodySize);
            Stretch((RectTransform)text.transform);
            return button;
        }

        public static Image Image(Transform parent, string name, Sprite sprite, Color color)
        {
            var rect = Panel(parent, name, color);
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = sprite != null;
            return image;
        }

        /// <summary>Sets the size of an auto-sizing text (the largest it may grow to; it can shrink to half).</summary>
        public static void SetSize(this TMP_Text text, float size)
        {
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Max(18f, size * 0.5f);
            text.fontSize = size;
        }

        public static void Stretch(RectTransform rt) => Anchor(rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        public static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        /// <summary>Places an element by its centre relative to an anchor point of its parent.</summary>
        public static T At<T>(T component, Vector2 anchor, Vector2 position, Vector2? size = null) where T : Component
        {
            var rt = (RectTransform)component.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            if (size.HasValue) rt.sizeDelta = size.Value;
            return component;
        }
    }
}
