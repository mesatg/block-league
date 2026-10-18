using UnityEngine;

namespace BlockLeague.UI
{
    /// <summary>
    /// A full screen or a popup built from code. The root covers the whole screen (background or dim);
    /// <see cref="Content"/> is kept inside the device safe area.
    /// </summary>
    public abstract class UiScreen : MonoBehaviour
    {
        public AppRoot App { get; private set; }
        public RectTransform Root => (RectTransform)transform;
        public RectTransform Content { get; private set; }
        public abstract bool IsPopup { get; }

        internal void Setup(AppRoot app)
        {
            App = app;
            var background = gameObject.AddComponent<UnityEngine.UI.Image>();
            background.color = Backdrop;
            background.raycastTarget = Backdrop.a > 0f; // screens and popups block what is behind them
            UiFactory.Stretch(Root);

            Content = UiFactory.Group(transform, "Content");
            UiFactory.Stretch(Content);
            Content.gameObject.AddComponent<SafeAreaFitter>();

            Build();
            gameObject.SetActive(false);
        }

        /// <summary>Full-screen colour behind the content; transparent screens (the in-game HUD) let taps through.</summary>
        protected virtual Color Backdrop => IsPopup ? UiTheme.Dim : UiTheme.Background;

        protected abstract void Build();

        /// <summary>Called every time the screen becomes visible.</summary>
        public virtual void OnShow()
        {
        }

        /// <summary>Android back. Return true when handled here; false lets the router close or go Home.</summary>
        public virtual bool OnBack() => false;
    }
}
