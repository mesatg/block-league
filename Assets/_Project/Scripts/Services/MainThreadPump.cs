using System.Collections.Generic;
using UnityEngine;

namespace BlockLeague.Services
{
    /// <summary>
    /// Hidden, persistent MonoBehaviour that ticks registered <see cref="IMainThreadTickable"/>s each frame (on
    /// unscaled time, so a paused game still honours ad timeouts) and drops them once done.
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

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                item.Tick(now);
                if (item.Done) _items.RemoveAt(i);
            }
        }
    }
}
