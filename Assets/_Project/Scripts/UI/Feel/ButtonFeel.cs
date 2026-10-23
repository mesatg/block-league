using BlockLeague.Core;
using BlockLeague.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// Tactile press on a button: squashes to 0.94 on press, bounces back on release, with a down and an up sound.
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
            Tween.KillAll(transform);
            Tween.Scale(transform, new Vector3(PressedScale, PressedScale, 1f), PressSeconds, Ease.OutCubic);
            if (Audio != null) Audio.Play(SoundId.ButtonDown);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressed) return;
            Release();
            if (Audio != null) Audio.Play(SoundId.ButtonUp);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_pressed) Release(); // dragged off: no click happens, so no up sound
        }

        private void Release()
        {
            _pressed = false;
            Tween.KillAll(transform);
            Tween.Scale(transform, Vector3.one, ReleaseSeconds, Ease.OutBack);
        }

        private void OnDisable()
        {
            if (!_pressed) return;
            _pressed = false;
            Tween.KillAll(transform);
            transform.localScale = Vector3.one;
        }
    }
}
