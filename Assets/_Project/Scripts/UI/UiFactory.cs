using System;
using BlockLeague.Art;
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
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool title = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.enableAutoSizing = true; // shrink rather than overflow on long labels and narrow screens
            tmp.SetSize(size);
            tmp.alignment = align;
            tmp.color = UiTheme.Text;
            var font = title ? UiTheme.TitleFont : UiTheme.BodyFont;
            if (font != null) tmp.font = font;
            tmp.fontStyle = font != null ? FontStyles.Normal : FontStyles.Bold; // the custom fonts are already heavy
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = true;
            ((RectTransform)go.transform).sizeDelta = new Vector2(UiTheme.ButtonWidth, size * 1.6f);
            return tmp;
        }

        /// <summary>The sprite for a key from <see cref="UiTheme.Art"/>, or null (no art, or the sprite is missing).</summary>
        private static Sprite ArtSprite(string key) => UiTheme.Art != null ? UiTheme.Art.Get(key) : null;

        /// <summary>Gives an Image a sliced sprite and white tint, or the plain colour when the sprite is missing.</summary>
        private static void Skin(Image image, Sprite sprite, Color plain)
        {
            image.sprite = sprite;
            image.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = sprite != null ? Color.white : plain;
        }

        /// <summary>Height of the darker band at the bottom of a button sprite, in sprite pixels.</summary>
        private const float ShadeBand = 12f;

        /// <summary>Keeps button text off the rounded ends.</summary>
        private const float LabelInset = 24f;

        public static Button Button(Transform parent, string name, string label, Action onClick, ButtonColor color = ButtonColor.Green)
        {
            var rect = Panel(parent, name, Color.white);
            rect.sizeDelta = new Vector2(UiTheme.ButtonWidth, UiTheme.ButtonHeight);
            var image = rect.GetComponent<Image>();
            var sprite = ArtSprite(ArtKeys.Button(color.ToString().ToLowerInvariant()));
            Skin(image, sprite, UiTheme.Of(color));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var text = Text(rect, "Label", label, UiTheme.BodySize, title: true);
            text.enableWordWrapping = false; // one line that shrinks, never two cramped ones
            var band = sprite != null ? ShadeBand * 100f / sprite.pixelsPerUnit : 0f; // the label sits on the face, above the shade
            Anchor((RectTransform)text.transform, Vector2.zero, Vector2.one, new Vector2(LabelInset, band), new Vector2(-LabelInset, 0f));
            return button;
        }

        /// <summary>Switches an existing button to another colour (sprite, or plain tint without art).</summary>
        public static void Recolor(Button button, ButtonColor color)
        {
            var sprite = ArtSprite(ArtKeys.Button(color.ToString().ToLowerInvariant()));
            Skin(button.GetComponent<Image>(), sprite, UiTheme.Of(color));
        }

        /// <summary>A round button: a tinted circle with a white icon.</summary>
        public static Button IconButton(Transform parent, string name, string icon, Action onClick, ButtonColor color = ButtonColor.Blue)
        {
            var rect = Panel(parent, name, Color.white);
            rect.sizeDelta = new Vector2(UiTheme.ButtonHeight * 0.7f, UiTheme.ButtonHeight * 0.7f);
            var image = rect.GetComponent<Image>();
            image.sprite = ArtSprite(ArtKeys.Circle);
            image.color = UiTheme.Of(color);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var glyph = Icon(rect, "Icon", icon, rect.sizeDelta.x * 0.55f);
            At(glyph, new Vector2(0.5f, 0.5f), Vector2.zero);
            return button;
        }

        /// <summary>A square icon from the art library (invisible when the art is missing).</summary>
        public static Image Icon(Transform parent, string name, string icon, float size)
        {
            var image = Image(parent, name, ArtSprite(ArtKeys.Icon(icon)), Color.white);
            image.raycastTarget = false;
            ((RectTransform)image.transform).sizeDelta = new Vector2(size, size);
            if (image.sprite == null) image.color = Color.clear;
            return image;
        }

        /// <summary>A 9-sliced card (inner boxes on a window).</summary>
        public static Image Card(Transform parent, string name) => Sliced(parent, name, ArtKeys.Card, UiTheme.PanelLight);

        /// <summary>A 9-sliced window panel (popups and sheets).</summary>
        public static Image Window(Transform parent, string name) => Sliced(parent, name, ArtKeys.Panel, UiTheme.Panel);

        /// <summary>A capsule for counters and labels, tinted. Its ends stay round at the sprite's 128 px height.</summary>
        public static Image Pill(Transform parent, string name, Color tint)
        {
            var image = Sliced(parent, name, ArtKeys.Pill, tint);
            if (image.sprite != null) image.color = tint;
            return image;
        }

        private static Image Sliced(Transform parent, string name, string key, Color plain)
        {
            var rect = Panel(parent, name, Color.white);
            var image = rect.GetComponent<Image>();
            Skin(image, ArtSprite(key), plain);
            return image;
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
