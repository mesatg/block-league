using System;
using Firebase;
using Firebase.Extensions;
using UnityEngine;

namespace BlockLeague.Platform.Analytics
{
    /// <summary>
    /// Real checker: asks Firebase whether its dependencies (Google Play services) are present and then touches the
    /// default app, which throws when google-services.json / GoogleService-Info.plist is missing. Both failures mean
    /// "not usable". The continuation is marshalled to the main thread.
    /// </summary>
    public sealed class FirebaseDependencyChecker : IAnalyticsDependencyChecker
    {
        public void Check(Action<bool> done)
        {
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                bool ok = false;
                try
                {
                    if (!task.IsFaulted && !task.IsCanceled && task.Result == DependencyStatus.Available)
                        ok = FirebaseApp.DefaultInstance != null;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Firebase init failed: {e.GetType().Name}: {e.Message}");
                }
                done(ok);
            });
        }
    }
}
