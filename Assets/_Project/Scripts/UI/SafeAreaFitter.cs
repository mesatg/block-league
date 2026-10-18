using UnityEngine;

namespace BlockLeague.UI
{
    /// <summary>Keeps its RectTransform inside the device safe area (notches, rounded corners, home bar).</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect _applied;
        private Vector2 _screen;

        private void OnEnable() => Refresh();

        private void Update()
        {
            if (Screen.safeArea != _applied || new Vector2(Screen.width, Screen.height) != _screen) Refresh();
        }

        private void Refresh() => Apply(Screen.safeArea, new Vector2(Screen.width, Screen.height));

        public void Apply(Rect safe, Vector2 screen)
        {
            if (screen.x <= 0 || screen.y <= 0) return;
            _applied = safe;
            _screen = screen;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
            rt.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
