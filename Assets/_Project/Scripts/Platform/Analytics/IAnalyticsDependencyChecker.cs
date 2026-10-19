using System;

namespace BlockLeague.Platform.Analytics
{
    /// <summary>
    /// Seam for "is Firebase usable on this device". <see cref="Check"/> reports true/false once, on the main
    /// thread; a throw counts as failure. Tests inject a stub so no Firebase code runs.
    /// </summary>
    public interface IAnalyticsDependencyChecker
    {
        void Check(Action<bool> done);
    }
}
