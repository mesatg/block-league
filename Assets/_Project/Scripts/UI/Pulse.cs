using System.Collections;
using UnityEngine;

namespace BlockLeague.UI
{
    /// <summary>Gently pulses a button's scale (1 → 1.08 → 1) for a few seconds to draw the eye.</summary>
    public sealed class Pulse : MonoBehaviour
    {
        private const float Period = 0.8f;
        private const float Amount = 0.08f;
        private Coroutine _running;

        public bool IsPlaying => _running != null;

        public void Play(float seconds)
        {
            Stop();
            _running = StartCoroutine(Run(seconds));
        }

        public void Stop()
        {
            if (_running != null) StopCoroutine(_running);
            _running = null;
            transform.localScale = Vector3.one;
        }

        private void OnDisable() => Stop();

        private IEnumerator Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float s = 1f + Amount * (0.5f - 0.5f * Mathf.Cos(t / Period * 2f * Mathf.PI));
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            transform.localScale = Vector3.one;
            _running = null;
        }
    }
}
