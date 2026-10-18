using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>A pointer that loops a drag gesture from a tray slot to a board cell (first-game guide, spec §3.5).</summary>
    public sealed class HandHint : MonoBehaviour
    {
        private const float MoveSeconds = 1.1f;
        private const float HoldSeconds = 0.5f;

        private RectTransform _space;
        private RectTransform _hand;
        private Vector2 _fromLocal;
        private Vector2 _toLocal;
        private float _t;

        public bool IsShowing => _hand.gameObject.activeSelf;
        public Vector2 FromScreen { get; private set; }
        public Vector2 ToScreen { get; private set; }

        /// <param name="space">Full-screen rect the screen points are converted into.</param>
        public static HandHint Create(RectTransform space)
        {
            var hint = space.gameObject.AddComponent<HandHint>();
            hint._space = space;
            hint._hand = UiFactory.Panel(space, "Hand", UiTheme.Gold);
            hint._hand.GetComponent<Image>().raycastTarget = false;
            hint._hand.sizeDelta = new Vector2(120, 120);
            var label = UiFactory.Text(hint._hand, "Label", "DRAG", 30);
            label.color = UiTheme.Background;
            UiFactory.Stretch((RectTransform)label.transform);
            hint._hand.gameObject.SetActive(false);
            return hint;
        }

        public void Show(Vector2 fromScreen, Vector2 toScreen)
        {
            FromScreen = fromScreen;
            ToScreen = toScreen;
            var cam = UiCamera(_space);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_space, fromScreen, cam, out _fromLocal);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_space, toScreen, cam, out _toLocal);
            _t = 0f;
            _hand.gameObject.SetActive(true);
            _hand.SetAsLastSibling();
            Place();
        }

        public void Hide() => _hand.gameObject.SetActive(false);

        /// <summary>The camera a canvas is rendered with, or null for screen-space overlay canvases.</summary>
        internal static Camera UiCamera(Component inCanvas)
        {
            var canvas = inCanvas.GetComponentInParent<Canvas>();
            return canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        private void Update()
        {
            if (!IsShowing) return;
            _t = (_t + Time.deltaTime) % (MoveSeconds + HoldSeconds);
            Place();
        }

        private void Place()
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / MoveSeconds));
            _hand.anchorMin = _hand.anchorMax = new Vector2(0.5f, 0.5f);
            _hand.anchoredPosition = Vector2.Lerp(_fromLocal, _toLocal, k);
        }
    }
}
