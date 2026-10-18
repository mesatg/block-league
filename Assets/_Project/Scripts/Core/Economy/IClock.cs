using System;

namespace BlockLeague.Core
{
    /// <summary>Time source; daily rules use the player's local calendar day.</summary>
    public interface IClock
    {
        DateTime UtcNow { get; }
        DateTime LocalNow { get; }
    }
}
