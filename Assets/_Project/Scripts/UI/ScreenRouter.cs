using System;
using System.Collections.Generic;

namespace BlockLeague.UI
{
    /// <summary>
    /// One full screen at a time (or none while the game board is showing) plus a stack of popups.
    /// Back closes the top popup, then lets the screen react, then returns Home; on Home it does nothing.
    /// </summary>
    public sealed class ScreenRouter
    {
        private readonly List<UiScreen> _popups = new List<UiScreen>();
        private readonly Func<bool> _backInterceptor;
        private readonly Action _goHome;
        private UiScreen _home;

        public UiScreen Current { get; private set; }

        /// <summary>Raised after any screen or popup change.</summary>
        public event Action Changed;
        public UiScreen TopPopup => _popups.Count > 0 ? _popups[_popups.Count - 1] : null;

        /// <param name="backInterceptor">Returns true when something (e.g. a locked guide) swallows Back.</param>
        public ScreenRouter(Action goHome, Func<bool> backInterceptor)
        {
            _goHome = goHome;
            _backInterceptor = backInterceptor;
        }

        public void SetHome(UiScreen home) => _home = home;

        public void Show(UiScreen screen)
        {
            CloseAllPopups();
            if (Current != null && Current != screen) Current.gameObject.SetActive(false);
            Current = screen;
            if (screen != null)
            {
                screen.gameObject.SetActive(true);
                screen.transform.SetAsLastSibling();
                screen.OnShow();
            }
            Changed?.Invoke();
        }

        /// <summary>Hides every screen so the game board is visible.</summary>
        public void ShowGame() => Show(null);

        public void ShowPopup(UiScreen popup)
        {
            if (_popups.Contains(popup)) _popups.Remove(popup);
            _popups.Add(popup);
            popup.gameObject.SetActive(true);
            popup.transform.SetAsLastSibling();
            popup.OnShow();
            Changed?.Invoke();
        }

        public void ClosePopup()
        {
            var top = TopPopup;
            if (top == null) return;
            _popups.RemoveAt(_popups.Count - 1);
            top.gameObject.SetActive(false);
            Changed?.Invoke();
        }

        public void Close(UiScreen popup)
        {
            if (!_popups.Remove(popup)) return;
            popup.gameObject.SetActive(false);
            Changed?.Invoke();
        }

        public void CloseAllPopups()
        {
            while (TopPopup != null) ClosePopup();
        }

        public bool Back()
        {
            if (_backInterceptor != null && _backInterceptor()) return true;

            var top = TopPopup;
            if (top != null)
            {
                if (!top.OnBack()) ClosePopup();
                return true;
            }

            if (Current != null && Current.OnBack()) return true;
            if (Current == _home) return false;

            _goHome();
            return true;
        }
    }
}
