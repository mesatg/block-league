using System.Collections.Generic;
using UnityEngine;

namespace BlockLeague.Services
{
    /// <summary>
    /// Hidden, persistent MonoBehaviour that ticks registered <see cref="IMainThreadTickable"/>s each frame (on
    /// unscaled, pause-aware time via <see cref="PumpClock"/>) and drops them once done.
    /// </summary>
    public sealed class MainThreadPump : MonoBehaviour
    {
        private static MainThreadPump _instance;
        private readonly List<IMainThreadTickable> _items = new List<IMainThreadTickable>();

        /// <summary>Main thread only. Starts ticking the item; a no-op outside play mode.</summary>
        public static void Register(IMainThreadTickable item)
        {
            if (item == null || !Application.isPlaying) return;
            if (_instance == null)
            {
                var go = new GameObject("MainThreadPump") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<MainThreadPump>();
            }
            _instance._items.Add(item);
        }

        private readonly PumpClock _clock = new PumpClock();

        private void OnApplicationPause(bool paused) => _clock.SetPaused(paused, Time.unscaledTime);
        private void OnApplicationFocus(bool focused) => _clock.SetPaused(!focused, Time.unscaledTime);

        // LateUpdate, not Update: SDK callbacks queued while the app was paused run in the player loop's delayed-task
        // phase on the first resumed frame, before LateUpdate, so they beat any deadline guard.
        private void LateUpdate()
        {
            float now = _clock.Advance(Time.unscaledTime);
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                item.Tick(now);
                if (item.Done) _items.RemoveAt(i);
            }
        }
    }
}
