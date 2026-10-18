using System;
using BlockLeague.Core;

namespace BlockLeague.UI
{
    /// <summary>The one place the Haptics setting is honoured: every haptic call in the app goes through this wrapper.</summary>
    public sealed class HapticsGate : IHapticsService
    {
        private readonly IHapticsService _inner;
        private readonly Func<bool> _enabled;

        public HapticsGate(IHapticsService inner, Func<bool> enabled)
        {
            _inner = inner;
            _enabled = enabled;
        }

        public void Light() { if (_enabled()) _inner.Light(); }
        public void Medium() { if (_enabled()) _inner.Medium(); }
        public void Success() { if (_enabled()) _inner.Success(); }
    }
}
