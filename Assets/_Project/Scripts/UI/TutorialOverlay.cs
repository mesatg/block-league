using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// Darkens the screen except one button, blocks every tap elsewhere and points at the button (spec §5:
    /// after the first daily reward only PLAY can be pressed). Unlocks when that button is clicked.
    /// </summary>
    public sealed class TutorialOverlay : MonoBehaviour
    {
        private readonly RectTransform[] _blockers = new RectTransform[4];
        private RectTransform _pointer;
        private TMP_Text _message;
        private RectTransform _target;
        private Button _targetButton;

        public bool IsLocked => _target != null;

        public static TutorialOverlay Create(RectTransform canvas)
        {
            var root = UiFactory.Group(canvas, "TutorialOverlay");
            UiFactory.Stretch(root);
            var overlay = root.gameObject.AddComponent<TutorialOverlay>();
            for (int i = 0; i < 4; i++) overlay._blockers[i] = UiFactory.Panel(root, $"Blocker{i}", UiTheme.Dim);

            overlay._pointer = UiFactory.Panel(root, "Pointer", UiTheme.Gold);
            overlay._pointer.GetComponent<Image>().raycastTarget = false;
            var tap = UiFactory.Text(overlay._pointer, "Tap", "TAP!", UiTheme.BodySize);
            tap.color = UiTheme.Background;
            UiFactory.Stretch((RectTransform)tap.transform);

            overlay._message = UiFactory.Text(root, "Message", string.Empty, UiTheme.TitleSize);
            root.gameObject.SetActive(false);
            return overlay;
        }

        public void Lock(RectTransform target, string message)
        {
            Unlock();
            _target = target;
            _targetButton = target.GetComponent<Button>();
            if (_targetButton != null) _targetButton.onClick.AddListener(Unlock);
            _message.text = message;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Layout();
        }

        public void Unlock()
        {
            if (_targetButton != null) _targetButton.onClick.RemoveListener(Unlock);
            _target = null;
            _targetButton = null;
            gameObject.SetActive(false);
        }

        /// <summary>Whether a tap at this screen point would reach something (only the target while locked).</summary>
        public bool AllowsClickAt(Vector2 screenPoint) =>
            !IsLocked || RectTransformUtility.RectangleContainsScreenPoint(_target, screenPoint, HandHint.UiCamera(_target));

        private void LateUpdate()
        {
            if (IsLocked) Layout(); // follows the target if the layout changes (rotation, safe area)
        }

        /// <summary>Four dark rectangles around the target in this overlay's local space.</summary>
        private void Layout()
        {
            Canvas.ForceUpdateCanvases();
            var self = (RectTransform)transform;
            var area = self.rect;
            var corners = new Vector3[4];
            _target.GetWorldCorners(corners);
            Vector2 min = self.InverseTransformPoint(corners[0]);
            Vector2 max = self.InverseTransformPoint(corners[2]);

            Place(_blockers[0], new Vector2(area.xMin, area.yMin), new Vector2(min.x, area.yMax)); // left
            Place(_blockers[1], new Vector2(max.x, area.yMin), new Vector2(area.xMax, area.yMax)); // right
            Place(_blockers[2], new Vector2(min.x, area.yMin), new Vector2(max.x, min.y));        // below
            Place(_blockers[3], new Vector2(min.x, max.y), new Vector2(max.x, area.yMax));        // above

            float centerX = (min.x + max.x) / 2f;
            Place(_pointer, new Vector2(centerX - 110, max.y + 40), new Vector2(centerX + 110, max.y + 140));
            Place((RectTransform)_message.transform, new Vector2(area.xMin + 40, min.y - 200), new Vector2(area.xMax - 40, min.y - 40));
        }

        private static void Place(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (min + max) / 2f;
            rt.sizeDelta = new Vector2(Mathf.Max(0, max.x - min.x), Mathf.Max(0, max.y - min.y));
        }
    }
}
