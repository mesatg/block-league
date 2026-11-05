using BlockLeague.Core;
using BlockLeague.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// Tactile press on a button: squashes to 0.94 on press, bounces back on release, with one tick on the press (no release sound:
    /// two sounds per click read as a stutter, and the tick on the press is the one that feels instant).
    /// Purely cosmetic: it never touches onClick and does nothing while the button is not interactable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ButtonFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float PressedScale = 0.94f;
        public const float PressSeconds = 0.06f;
        public const float ReleaseSeconds = 0.12f;

        /// <summary>Set by AppRoot; tests may leave it null (the feel then stays silent).</summary>
        public static AudioController Audio;

        private static bool _pressing;
        private static int _releaseFrame = -1;

        /// <summary>
        /// True from a button press until the end of the frame its click is delivered in. Popup sounds check it so a click that opens
        /// or closes a popup is one audible event, the press tick (it is earlier than the popup sound could be).
        /// </summary>
        public static bool ClickInProgress => _pressing || _releaseFrame == Time.frameCount;

        private Selectable _button;
        private bool _pressed;

        private bool Active
        {
            get
            {
                if (_button == null) _button = GetComponent<Selectable>();
                return _button != null && _button.IsInteractable();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Active || _pressed) return;
            _pressed = true;
            _pressing = true;
            Tween.KillAll(transform);
            Tween.Scale(transform, new Vector3(PressedScale, PressedScale, 1f), PressSeconds, Ease.OutCubic);
            if (Audio != null) Audio.Play(SoundId.ButtonDown);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressed) return;
            Release();
            _releaseFrame = Time.frameCount; // the click follows in this same frame
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_pressed) Release(); // dragged off: no click happens
        }

        private void Release()
        {
            _pressed = false;
            _pressing = false;
            Tween.KillAll(transform);
            Tween.Scale(transform, Vector3.one, ReleaseSeconds, Ease.OutBack);
        }

        private void OnDisable()
        {
            if (!_pressed) return;
            _pressed = false;
            _pressing = false;
            Tween.KillAll(transform);
            transform.localScale = Vector3.one;
        }
    }
}
