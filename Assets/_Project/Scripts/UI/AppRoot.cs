using System;
using System.Collections;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Game;
using BlockLeague.Services;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>Platform services the app runs on. Fakes until Plan 4 wires the real SDKs.</summary>
    public sealed class AppServices
    {
        public IAdsService Ads;
        public IIapService Iap;
        public IConsentService Consent;
        public IAnalyticsService Analytics;
        public IHapticsService Haptics;
        public IClock Clock;

        public static AppServices Default() => new AppServices
        {
            Ads = new FakeAdsService(),
            Iap = new FakeIapService(),
            Consent = new FakeConsentService(),
            Analytics = new NullAnalyticsService(),
            Haptics = new FakeHapticsService(),
            Clock = new SystemClock(),
        };
    }

    /// <summary>Composition root of the app: builds services, profile, flow and every screen, and runs the launch flow.</summary>
    public sealed class AppRoot : MonoBehaviour
    {
        /// <summary>Tests inject fakes and a controllable clock here before loading the scene.</summary>
        public static AppServices ServicesOverride;

        /// <summary>Tests skip the splash animation.</summary>
        public static bool SkipSplash;

        /// <summary>How long the consent request may take before the app moves on with non-personalized ads. Tests shorten it.</summary>
        public static float ConsentTimeoutSeconds = 10f;

        public GameController game;
        [Tooltip("App keys and ad unit ids; empty keys run with ads unavailable.")]
        public PlatformConfig platform;
        [Tooltip("Dream Ninja wordmark for the splash (light version, for dark backgrounds).")]
        public Sprite wordmark;

        private RectTransform _canvas;
        private bool _launching = true;
        private bool _networksStarted;

        public PlayerProfile Profile { get; private set; }
        public AppFlow Flow { get; private set; }
        public IAdsService Ads { get; private set; }
        public IIapService Iap { get; private set; }
        public IConsentService Consent { get; private set; }
        public IAnalyticsService Analytics { get; private set; }
        public IHapticsService Haptics { get; private set; }
        public ScreenRouter Router { get; private set; }
        public GameController Game => game;

        public SplashScreen Splash { get; private set; }
        public HomeScreen Home { get; private set; }
        public SettingsScreen Settings { get; private set; }
        public DailyRewardScreen Daily { get; private set; }
        public ShopScreen Shop { get; private set; }
        public ConfirmDialog Confirm { get; private set; }
        public GameHud Hud { get; private set; }
        public PauseMenu Pause { get; private set; }
        public ReviveOffer Revive { get; private set; }
        public ResultsScreen Results { get; private set; }
        public StarterPackPopup StarterPopup { get; private set; }
        public TutorialOverlay Overlay { get; private set; }

        private void Awake()
        {
            var services = ServicesOverride ?? ServiceFactory.Create(platform, Application.platform, Application.isEditor);
            Ads = services.Ads;
            Iap = services.Iap;
            Consent = services.Consent;
            Analytics = services.Analytics ?? new NullAnalyticsService();
            Haptics = new HapticsGate(services.Haptics ?? new FakeHapticsService(), () => Profile.State.Settings.Haptics);

            Profile = new PlayerProfile(services.Clock);
            Flow = new AppFlow(Profile.State, Profile.Daily, Profile.Offers, Profile.Ads, Consent);
            game.Init(Profile);

            Router = new ScreenRouter(GoHome, InterceptBack);
            Router.Changed += () => game.SetInputAllowed(Router.TopPopup == null);
            BuildUi();

            game.ReviveOffered += () => Router.ShowPopup(Revive);
            game.GameFinished += ShowResults;
            game.GameStarted += OnGameStarted;
            game.MovePlayed += OnMovePlayed;
            game.GameFinished += LogGameEnd;

            Iap.PurchaseCompleted += GrantPurchase;
            Iap.PurchaseRestored += GrantRestore;
            Iap.Initialize(_ => { });
        }

        private void Start()
        {
            if (SkipSplash) RunLaunch();
            else Splash.Play(RunLaunch);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Router.Back(); // Android back maps to Escape
        }

        public void GoHome()
        {
            game.SetVisible(false);
            Router.Show(Home);
        }

        /// <summary>PLAY on Home: continues a saved game, otherwise starts a new one.</summary>
        public void Play()
        {
            Router.Show(Hud);
            if (Flow.HomePlayResumes) game.ResumeSaved();
            else game.StartNew();
        }

        /// <summary>A fresh game straight from Results.</summary>
        public void PlayAgain()
        {
            Router.Show(Hud);
            game.StartNew();
        }

        /// <summary>Pause → Restart (confirmed): the abandoned game is not counted.</summary>
        public void RestartGame()
        {
            Router.Show(Hud);
            game.StartNew();
        }

        public void OpenPause() => Router.ShowPopup(Pause);

        private void OnGameStarted()
        {
            if (!game.IsResumed) Analytics.Log(AnalyticsEvents.GameStart);
        }

        /// <summary>Light on every placement, Medium when it cleared a line, Success on a sport bonus.</summary>
        private void OnMovePlayed(PlaceOutcome outcome)
        {
            Haptics.Light();
            if (outcome.Clear.Lines.Count > 0) Haptics.Medium();
            if (outcome.Score.Bonuses.Count > 0) Haptics.Success();
        }

        private void LogGameEnd(GameResult result)
        {
            Analytics.Log(AnalyticsEvents.GameEnd,
                (AnalyticsEvents.Score, result.Score),
                (AnalyticsEvents.Moves, game.Session.MovesMade),
                (AnalyticsEvents.DurationSeconds, game.LastGameSeconds),
                (AnalyticsEvents.HelpLevel, game.Handle.AssistLevel));
        }

        private void ShowResults(GameResult result)
        {
            game.SetVisible(false);
            Router.Show(Results);
            Results.Show(result);
        }

        public void OpenSettings() => Router.ShowPopup(Settings);

        public void OpenDaily() => Router.ShowPopup(Daily);

        public void OpenShop(ShopTab tab)
        {
            game.SetVisible(false);
            Router.Show(Shop);
            Shop.Open(tab);
        }

        /// <summary>Called by Home every time it shows: opens the daily reward when it can be claimed.</summary>
        public void OnHomeShown()
        {
            if (Overlay.IsLocked) return;
            if (Flow.OnHomeShown() == HomeStep.DailyReward) OpenDaily();
        }

        public void OnDailyClaimed(AfterDailyClaim next)
        {
            if (next == AfterDailyClaim.LockedPlayGuide)
            {
                Analytics.Log(AnalyticsEvents.TutorialStep, (AnalyticsEvents.Step, "locked_play"));
                Overlay.Lock((RectTransform)Home.PlayButton.transform, "Let's play!");
            }
            else
                Home.PlayButton.GetComponent<Pulse>().Play(3f);
        }

        private void OnDestroy()
        {
            if (Iap != null)
            {
                Iap.PurchaseCompleted -= GrantPurchase;
                Iap.PurchaseRestored -= GrantRestore;
            }
        }

        /// <summary>
        /// Settings → Manage privacy choices. When the privacy options form is available it is shown (a plain consent
        /// request would show nothing once consent exists) and, after it closes, the consent is read again; otherwise
        /// the consent is requested directly. The answer is remembered; ads are not re-initialized.
        /// </summary>
        public void RequestConsent()
        {
            Action<bool> save = personalized =>
            {
                SaveConsent(personalized);
                Analytics.SetConsent(personalized);
            };
            if (Consent.CanShowPrivacyOptions) Consent.ShowPrivacyOptions(() => Consent.RequestConsent(save));
            else Consent.RequestConsent(save);
        }

        public void RestorePurchases()
        {
            Iap.RestorePurchases(ids =>
            {
                foreach (var id in ids) Profile.Iap.Restore(id);
                Profile.Save();
                RefreshShop();
            });
        }

        /// <summary>
        /// Starts a store purchase. A Success answer is granted here (the only place besides <see cref="GrantPurchase"/>
        /// that grants), then <paramref name="done"/> runs so the screen can refresh. Pending grants nothing; the purchase
        /// arrives later through the store's PurchaseCompleted event.
        /// </summary>
        public void Purchase(string productId, Action<PurchaseOutcome> done)
        {
            Iap.Purchase(productId, (outcome, transactionId) =>
            {
                if (outcome == PurchaseOutcome.Success) GrantPurchase(productId, transactionId);
                done?.Invoke(outcome);
            });
        }

        /// <summary>Grant → save (ApplyPurchase saves) → confirm to the store → refresh the Shop if it is showing.</summary>
        private void GrantPurchase(string productId, string transactionId)
        {
            if (Profile.ApplyPurchase(productId, transactionId) == GrantResult.Granted)
                Analytics.Log(AnalyticsEvents.IapPurchase, (AnalyticsEvents.ProductId, productId));
            Iap.ConfirmPurchase(transactionId);
            RefreshShop();
        }

        /// <summary>A restored non-consumable: entitlements only (never coins) → save → confirm → refresh the Shop.</summary>
        private void GrantRestore(string productId, string transactionId)
        {
            Profile.Iap.Restore(productId);
            Profile.Save();
            Iap.ConfirmPurchase(transactionId);
            RefreshShop();
        }

        /// <summary>ad_failed for a failed rewarded ad; ad_shown when the player saw it (completed or skipped).</summary>
        public void LogRewardedResult(string placement, AdResult result)
        {
            Analytics.Log(result == AdResult.Failed ? AnalyticsEvents.AdFailed : AnalyticsEvents.AdShown, (AnalyticsEvents.Placement, placement));
        }

        private void RefreshShop()
        {
            if (Shop != null && Shop.isActiveAndEnabled) Shop.Open(Shop.Tab);
        }

        private void SaveConsent(bool personalized)
        {
            Profile.State.Consent.Completed = true;
            Profile.State.Consent.AdsPersonalized = personalized;
            Profile.Save();
        }

        /// <summary>
        /// Launch-only consent request: the launch continues exactly once, with false if the service takes longer than
        /// <see cref="ConsentTimeoutSeconds"/>. A real answer arriving after the timeout is still saved for the next session.
        /// </summary>
        private void RequestLaunchConsent(Action<bool> continueLaunch)
        {
            bool resolved = false;
            void Resolve(bool personalized)
            {
                if (resolved)
                {
                    SaveConsent(personalized); // late answer: next session uses it
                    Analytics.SetConsent(personalized);
                    return;
                }
                resolved = true;
                continueLaunch(personalized);
            }
            Consent.RequestConsent(Resolve);
            if (!resolved) StartCoroutine(ConsentTimeout(Resolve, () => resolved));
        }

        private IEnumerator ConsentTimeout(Action<bool> resolve, Func<bool> alreadyResolved)
        {
            yield return new WaitForSecondsRealtime(ConsentTimeoutSeconds);
            if (!alreadyResolved()) resolve(false);
        }

        private void RunLaunch()
        {
            if (Flow.NextAfterSplash() == LaunchStep.Consent)
            {
                RequestLaunchConsent(personalized =>
                {
                    SaveConsent(personalized);
                    StartNetworks(personalized);
                    RunLaunch();
                });
                return;
            }
            if (!_networksStarted) StartNetworks(Profile.State.Consent.AdsPersonalized);

            switch (Flow.NextAfterSplash())
            {
                case LaunchStep.FirstGame:
                    _launching = false;
                    Router.Show(Hud);
                    game.StartNew();
                    break;
                default:
                    _launching = false;
                    GoHome();
                    break;
            }
        }

        /// <summary>Once consent is resolved (answered, timed out or not needed) the ad network and analytics may start.</summary>
        private void StartNetworks(bool personalized)
        {
            if (_networksStarted) return;
            _networksStarted = true;
            Ads.Initialize(personalized);
            Analytics.SetConsent(personalized);
            if (!Profile.State.FirstOpenLogged)
            {
                Profile.State.FirstOpenLogged = true;
                Profile.Save();
                Analytics.Log(AnalyticsEvents.FirstOpen);
            }
        }

        /// <summary>Back is swallowed while the launch flow (splash, consent) runs and while the PLAY guide is locked.</summary>
        private bool InterceptBack() => _launching || (Overlay != null && Overlay.IsLocked);

        private void BuildUi()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasGo = new GameObject("App UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            _canvas = (RectTransform)canvasGo.transform;

            Splash = Create<SplashScreen>("Splash");
            Home = Create<HomeScreen>("Home");
            Settings = Create<SettingsScreen>("Settings");
            Daily = Create<DailyRewardScreen>("Daily");
            Shop = Create<ShopScreen>("Shop");
            Hud = Create<GameHud>("Hud");
            Results = Create<ResultsScreen>("Results");
            Pause = Create<PauseMenu>("Pause");
            Revive = Create<ReviveOffer>("Revive");
            StarterPopup = Create<StarterPackPopup>("StarterPopup");
            Confirm = Create<ConfirmDialog>("Confirm");
            Overlay = TutorialOverlay.Create(_canvas);
            Router.SetHome(Home);
        }

        private T Create<T>(string name) where T : UiScreen
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_canvas, false);
            var screen = go.AddComponent<T>();
            screen.Setup(this);
            return screen;
        }
    }
}
