namespace BlockLeague.Core
{
    /// <summary>Device vibration feedback at three strengths.</summary>
    public interface IHapticsService
    {
        void Light();
        void Medium();
        void Success();
    }
}
