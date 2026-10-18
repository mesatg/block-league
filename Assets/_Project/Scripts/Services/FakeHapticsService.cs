using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>Counts haptic calls instead of vibrating.</summary>
    public sealed class FakeHapticsService : IHapticsService
    {
        public int LightCount { get; private set; }
        public int MediumCount { get; private set; }
        public int SuccessCount { get; private set; }

        public void Light() => LightCount++;
        public void Medium() => MediumCount++;
        public void Success() => SuccessCount++;
    }
}
