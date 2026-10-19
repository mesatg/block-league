using System;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Services;
using BlockLeague.UI;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace BlockLeague.Platform.Ads
{
    /// <summary>
    /// <see cref="IAdsService"/> on Unity LevelPlay (ironSource mediation, SDK 9.x). Fail-closed: nothing is ready
    /// until the SDK has initialised and an ad has loaded. Consent is read by LevelPlay itself from UMP/TCF, so
    /// <see cref="Initialize"/> only has to run after the consent flow. Every SDK callback may arrive on a background
    /// thread, so callbacks only set flags; all SDK calls and game callbacks happen on the main thread through
    /// <see cref="MainThreadPump"/>. A show always ends in exactly one game callback: a full-screen ad that has not
    /// started within <see cref="StartTimeoutSeconds"/> counts as failed, and <see cref="StuckTimeoutSeconds"/> is
    /// the last-resort net for an ad that started but never reported closing.
    /// </summary>
    public sealed class LevelPlayAdsService : IAdsService, IMainThreadTickable
    {
        public const float StartTimeoutSeconds = 8f;
        public const float StuckTimeoutSeconds = 180f;
        private const int MaxBackoffSeconds = 64;

        private readonly string _appKey;
        private readonly string _rewardedUnit;
        private readonly string _interstitialUnit;

        private readonly Retry _initRetry;
        private readonly Retry _rewardedLoad;
        private readonly Retry _interstitialLoad;

        private bool _initializeCalled;
        private volatile bool _initSucceeded;
        private bool _adsCreated;
        private LevelPlayRewardedAd _rewarded;
        private LevelPlayInterstitialAd _interstitial;
        private volatile Attempt _rewardedShow;
        private volatile Attempt _interstitialShow;

        public LevelPlayAdsService(string appKey, string rewardedUnit, string interstitialUnit)
        {
            _appKey = appKey;
            _rewardedUnit = rewardedUnit;
            _interstitialUnit = interstitialUnit;
            _initRetry = new Retry(() => LevelPlay.Init(_appKey));
            _rewardedLoad = new Retry(() => _rewarded?.LoadAd());
            _interstitialLoad = new Retry(() => _interstitial?.LoadAd());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            ServiceFactory.RegisterAds(config =>
            {
                var p = Application.platform;
                return new LevelPlayAdsService(config.AppKey(p), config.RewardedUnit(p), config.InterstitialUnit(p));
            });
#endif
        }

        public bool Done => false; // lives for the whole session on the pump

        public bool IsRewardedReady => _adsCreated && _rewardedShow == null && _rewarded.IsAdReady();
        public bool IsInterstitialReady => _adsCreated && _interstitialShow == null && _interstitial.IsAdReady();

        public void Initialize(bool personalized)
        {
            if (_initializeCalled) return;
            _initializeCalled = true;

            if (Debug.isDebugBuild) LevelPlay.SetMetaData("is_test_suite", "enable");
            LevelPlay.OnInitSuccess += _ => _initSucceeded = true;
            LevelPlay.OnInitFailed += error =>
            {
                Debug.LogWarning($"LevelPlay init failed: {error}");
                _initRetry.Failed();
            };
            MainThreadPump.Register(this);
            LevelPlay.Init(_appKey);
        }

        /// <summary>Main thread, every frame: creates the ad objects after init and runs the retry timers.</summary>
        public void Tick(float unscaledNow)
        {
            if (_initSucceeded && !_adsCreated) CreateAds();
            _initRetry.Tick(unscaledNow);
            _rewardedLoad.Tick(unscaledNow);
            _interstitialLoad.Tick(unscaledNow);
        }

        private void CreateAds()
        {
            _adsCreated = true;

            _rewarded = new LevelPlayRewardedAd(_rewardedUnit);
            _rewarded.OnAdLoaded += _ => _rewardedLoad.Succeeded();
            _rewarded.OnAdLoadFailed += _ => _rewardedLoad.Failed();
            _rewarded.OnAdDisplayed += _ => { var a = _rewardedShow; if (a != null) a.Displayed = true; };
            _rewarded.OnAdRewarded += (_, _) => { var a = _rewardedShow; if (a != null) a.Rewarded = true; };
            _rewarded.OnAdClosed += _ => { var a = _rewardedShow; a?.Result.Post(a.Rewarded ? AdResult.Completed : AdResult.Skipped); };
            _rewarded.OnAdDisplayFailed += (_, _) => _rewardedShow?.Result.Post(AdResult.Failed);

            _interstitial = new LevelPlayInterstitialAd(_interstitialUnit);
            _interstitial.OnAdLoaded += _ => _interstitialLoad.Succeeded();
            _interstitial.OnAdLoadFailed += _ => _interstitialLoad.Failed();
            _interstitial.OnAdDisplayed += _ => { var a = _interstitialShow; if (a != null) a.Displayed = true; };
            _interstitial.OnAdClosed += _ => _interstitialShow?.Result.Post(AdResult.Completed);
            _interstitial.OnAdDisplayFailed += (_, _) => _interstitialShow?.Result.Post(AdResult.Failed);

            _rewarded.LoadAd();
            _interstitial.LoadAd();
        }

        public void ShowRewarded(string placement, Action<AdResult> done)
        {
            if (!IsRewardedReady)
            {
                done?.Invoke(AdResult.Failed);
                return;
            }
            _rewardedShow = new Attempt(result =>
            {
                _rewardedShow = null;
                _rewardedLoad.Reload();
                done?.Invoke(result);
            });
            MainThreadPump.Register(_rewardedShow.Result);
            MainThreadPump.Register(_rewardedShow.StartGuard);
            _rewarded.ShowAd(placement);
        }

        public void ShowInterstitial(string placement, Action done)
        {
            if (!IsInterstitialReady)
            {
                done?.Invoke();
                return;
            }
            _interstitialShow = new Attempt(_ =>
            {
                _interstitialShow = null;
                _interstitialLoad.Reload();
                done?.Invoke();
            });
            MainThreadPump.Register(_interstitialShow.Result);
            MainThreadPump.Register(_interstitialShow.StartGuard);
            _interstitial.ShowAd(placement);
        }

        /// <summary>One show: the exactly-once result plus the guard that fails an ad that never starts.</summary>
        private sealed class Attempt
        {
            public volatile bool Displayed;
            public volatile bool Rewarded;
            public readonly MainThreadOnce<AdResult> Result;
            public readonly MainThreadOnce<AdResult> StartGuard;

            public Attempt(Action<AdResult> finish)
            {
                Result = new MainThreadOnce<AdResult>(finish, StuckTimeoutSeconds, AdResult.Failed);
                StartGuard = new MainThreadOnce<AdResult>(r => { if (!Displayed) Result.Post(r); }, StartTimeoutSeconds, AdResult.Failed);
            }
        }

        /// <summary>Runs an action later on the main thread; each failure doubles the delay (2, 4 ... 64 s).</summary>
        private sealed class Retry
        {
            private readonly object _lock = new object();
            private readonly Action _run;
            private int _failures;
            private float? _delayRequested;
            private float? _dueAt;

            public Retry(Action run) { _run = run; }

            /// <summary>Any thread: the last attempt succeeded, so the next failure starts from 2 s again.</summary>
            public void Succeeded()
            {
                lock (_lock) _failures = 0;
            }

            /// <summary>Any thread: schedule another attempt after the backoff delay.</summary>
            public void Failed()
            {
                lock (_lock)
                {
                    _failures++;
                    _delayRequested = Math.Min(MaxBackoffSeconds, (float)Math.Pow(2, _failures));
                }
            }

            /// <summary>Any thread: run again on the next frame without counting a failure (after a show).</summary>
            public void Reload()
            {
                lock (_lock) _delayRequested = 0f;
            }

            public void Tick(float now)
            {
                bool fire = false;
                lock (_lock)
                {
                    if (_delayRequested.HasValue)
                    {
                        _dueAt = now + _delayRequested.Value;
                        _delayRequested = null;
                    }
                    if (_dueAt.HasValue && now >= _dueAt.Value)
                    {
                        _dueAt = null;
                        fire = true;
                    }
                }
                if (fire) _run();
            }
        }
    }
}
