using System;
using System.Collections;
using System.Collections.Generic;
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

        /// <summary>
        /// How long the consent SDK may take to answer before the launch moves on (with the last saved answer, or
        /// denied). Time while a consent form or the ATT prompt is on screen does not count. Tests shorten it.
        /// </summary>
        public static float ConsentTimeoutSeconds = 10f;

        // Longest frame counted towards the consent timeout, so a pause (app in background) does not use it up at once.
        private const float MaxTimeoutStep = 1f;

        public GameController game;
        [Tooltip("App keys and ad unit ids; empty keys run with ads unavailable.")]
        public PlatformConfig platform;
        [Tooltip("Dream Ninja wordmark for the splash (light version, for dark backgrounds).")]
        public Sprite wordmark;
        [Tooltip("The same wordmark without the red crescent, so the splash can pop it in at 1.2 s; falls back to the wordmark.")]
        public Sprite splashWordmark;
        [Tooltip("Lilita One: titles, buttons and the score.")]
        public TMPro.TMP_FontAsset titleFont;
        [Tooltip("Nunito: body text.")]
        public TMPro.TMP_FontAsset bodyFont;
        [Tooltip("The generated sprites, the same asset as GameController.art.")]
        public ArtLibrary art;
        [Tooltip("The sound effects and the music clip.")]
        public SoundLibrary sounds;
        [Tooltip("Feedback numbers (voice count, music duck); empty uses the defaults.")]
        public FeelConfigAsset feelConfig;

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
        public AudioController Audio { get; private set; }
        public EffectsController Effects { get; private set; }
        public FeelPlayer Feel { get; private set; }
        public BoardAnimator BoardAnimator { get; private set; }
        public CelebrationPlayer Celebrations { get; private set; }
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
        private bool _shopReturnsToRevive;
        public ResultsScreen Results { get; private set; }
        public StarterPackPopup StarterPopup { get; private set; }
        public TutorialOverlay Overlay { get; private set; }

        private void Awake()
        {
            UiTheme.TitleFont = titleFont;
            UiTheme.BodyFont = bodyFont;
            UiTheme.Art = art;
            var services = ServicesOverride ?? ServiceFactory.Create(platform, Application.platform, Application.isEditor);
            Ads = services.Ads;
            Iap = services.Iap;
            Consent = services.Consent;
            Analytics = services.Analytics ?? new NullAnalyticsService();
            Haptics = new HapticsGate(services.Haptics ?? new FakeHapticsService(), () => Profile.State.Settings.Haptics);

            Profile = new PlayerProfile(services.Clock);
            Flow = new AppFlow(Profile.State, Profile.Daily, Profile.Offers, Profile.Ads, Consent);
            game.Init(Profile);

            Audio = gameObject.AddComponent<AudioController>();
            var feel = feelConfig != null ? feelConfig.ToFeel() : new FeelConfig();
            Audio.Init(sounds, () => Profile.State.Settings.Sound, () => Profile.State.Settings.Music, feel);

            Ads = new AdAudioGate(Ads, Audio); // full-screen ads silence the game's audio, then give it back

            Router = new ScreenRouter(GoHome, InterceptBack);
            Router.Changed += () => game.SetInputAllowed(Router.TopPopup == null);
            Router.Changed += () => Audio.SetDucked(Router.TopPopup != null);
            // The game track plays on the board, its popups (pause, revive) and the game-over screen; every other screen plays the menu track.
            Router.Changed += () => Audio.SetGameplayMusic(Router.Current == Hud || Router.Current == Results);
            ButtonFeel.Audio = Audio;
            // A popup a button press opened or closed already got that button's tick: one sound per click.
            Router.PopupOpened += () => { if (!ButtonFeel.ClickInProgress) Audio.Play(SoundId.PopupOpen); };
            Router.PopupClosed += () => { if (!ButtonFeel.ClickInProgress) Audio.Play(SoundId.PopupClose); };
            BuildUi();

            Effects = new GameObject("Effects").AddComponent<EffectsController>();
            Effects.transform.SetParent(transform, false);
            Effects.Init(art, feel, game.worldCamera, game.BoardView);
            Effects.SportColors = game.SportColors;
            Feel = gameObject.AddComponent<FeelPlayer>();
            Feel.Init(this, feel, Audio, Effects, Haptics);
            BoardAnimator = new GameObject("BoardAnimator").AddComponent<BoardAnimator>();
            BoardAnimator.transform.SetParent(transform, false);
            BoardAnimator.Init(game.BoardView, game.trayView, game.Look, feel, game);
            BoardAnimator.Effects = Effects;
            Feel.Animator = BoardAnimator;
            Celebrations = new GameObject("Celebrations").AddComponent<CelebrationPlayer>();
            Celebrations.transform.SetParent(transform, false);
            Celebrations.Init(this, feel);
            Feel.Celebrations = Celebrations;

            game.ReviveOffered += () => Router.ShowPopup(Revive);
            game.GameFinished += ShowResults;
            game.GameStarted += OnGameStarted;
            game.GameFinished += LogGameEnd;

            Iap.PurchaseCompleted += GrantPurchase;
            Iap.PurchaseRestored += GrantRestore;
            Iap.StoreOwnedFetched += ApplyStoreOwned;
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
            Feel?.CancelAll();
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
            Feel?.CancelAll();
            Router.Show(Hud);
            game.StartNew();
        }

        public void OpenPause() => Router.ShowPopup(Pause);

        private void OnGameStarted()
        {
            if (!game.IsResumed) Analytics.Log(AnalyticsEvents.GameStart);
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
            _shopReturnsToRevive = false;
            game.SetVisible(false);
            Router.Show(Shop);
            Shop.Open(tab);
        }

        /// <summary>
        /// Revive offer with too few coins: the game waits in AwaitingRevive while the Coins tab shows the shortfall.
        /// Leaving the Shop brings the board and the offer back.
        /// </summary>
        public void OpenShopForRevive(int shortfall)
        {
            game.SetVisible(false);
            Router.Show(Shop);
            Shop.OpenWithShortfall(shortfall);
            _shopReturnsToRevive = true;
        }

        /// <summary>Shop's Back: returns to a waiting revive offer, otherwise Home.</summary>
        public void LeaveShop()
        {
            bool toRevive = _shopReturnsToRevive && game.Session != null && game.Session.State == SessionState.AwaitingRevive;
            _shopReturnsToRevive = false;
            if (!toRevive)
            {
                GoHome();
                return;
            }
            Router.Show(Hud);
            game.SetVisible(true);
            Router.ShowPopup(Revive);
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
            if (ButtonFeel.Audio == Audio) ButtonFeel.Audio = null;
            if (Iap != null)
            {
                Iap.PurchaseCompleted -= GrantPurchase;
                Iap.PurchaseRestored -= GrantRestore;
                Iap.StoreOwnedFetched -= ApplyStoreOwned;
            }
        }

        /// <summary>
        /// Settings → Manage privacy choices. When the privacy options form is available it is shown (a plain consent
        /// request would show nothing once consent exists) and, after it closes, the consent is read again; otherwise
        /// the consent is requested directly. The answer is remembered; ads are not re-initialized.
        /// </summary>
        public void RequestConsent()
        {
            Action<ConsentAnswer> save = answer =>
            {
                SaveConsent(answer);
                Analytics.SetConsent(answer);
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

        /// <summary>
        /// Grant → save (ApplyPurchase saves) → confirm to the store → refresh the Shop if it is showing. The store is
        /// confirmed only when the save succeeded; otherwise it re-delivers the order (next launch at the latest), the
        /// grant is deduplicated by its transaction id, saved again and then confirmed.
        /// </summary>
        private void GrantPurchase(string productId, string transactionId)
        {
            if (Profile.ApplyPurchase(productId, transactionId, out bool saved) == GrantResult.Granted)
                Analytics.Log(AnalyticsEvents.IapPurchase, (AnalyticsEvents.ProductId, productId));
            if (saved) Iap.ConfirmPurchase(transactionId);
            RefreshShop();
        }

        /// <summary>A restored non-consumable: entitlements only (never coins) → save → confirm (only if saved) → refresh the Shop.</summary>
        private void GrantRestore(string productId, string transactionId)
        {
            Profile.Iap.Restore(productId);
            if (Profile.Save()) Iap.ConfirmPurchase(transactionId);
            RefreshShop();
        }

        /// <summary>Non-consumables the store says are owned (e.g. after a reinstall): entitlements only, never coins.</summary>
        private void ApplyStoreOwned(IReadOnlyList<string> productIds)
        {
            foreach (var id in productIds) Profile.Iap.Restore(id);
            Profile.Save();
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

        private void SaveConsent(ConsentAnswer answer)
        {
            Profile.State.Consent.Remember(answer);
            Profile.Save();
        }

        /// <summary>
        /// Launch-only consent request (every launch): the launch continues exactly once. A real answer is saved. If
        /// the service has not answered after <see cref="ConsentTimeoutSeconds"/> (not counting time while a form or
        /// prompt is on screen) the launch continues with the last saved answer, or denied; a real answer arriving
        /// after that is still saved and applied to analytics (ads keep their start-up answer until the next launch).
        /// </summary>
        private void RequestLaunchConsent(Action<ConsentAnswer> continueLaunch)
        {
            bool resolved = false;
            void Answered(ConsentAnswer answer)
            {
                SaveConsent(answer);
                if (resolved)
                {
                    Analytics.SetConsent(answer); // late answer: the next launch starts with it
                    return;
                }
                resolved = true;
                continueLaunch(answer);
            }
            void TimedOut()
            {
                if (resolved) return;
                resolved = true;
                continueLaunch(Profile.State.Consent.Saved);
            }
            Consent.RequestConsent(Answered);
            if (!resolved) StartCoroutine(ConsentTimeout(TimedOut, () => resolved));
        }

        /// <summary>Counts only time in which no consent form or prompt is showing.</summary>
        private IEnumerator ConsentTimeout(Action timedOut, Func<bool> alreadyResolved)
        {
            float waited = 0f;
            while (waited < ConsentTimeoutSeconds)
            {
                yield return null;
                if (alreadyResolved()) yield break;
                if (!Consent.IsShowingForm) waited += Mathf.Min(Time.unscaledDeltaTime, MaxTimeoutStep);
            }
            timedOut();
        }

        private void RunLaunch()
        {
            if (Flow.NextAfterSplash() == LaunchStep.Consent)
            {
                RequestLaunchConsent(answer =>
                {
                    Flow.ConsentResolved();
                    StartNetworks(answer);
                    RunLaunch();
                });
                return;
            }
            if (!_networksStarted) StartNetworks(Profile.State.Consent.Saved);

            switch (Flow.NextAfterSplash())
            {
                case LaunchStep.FirstGame:
                    _launching = false;
                    Router.Show(Hud); // before the music starts, so the first game opens on the game track
                    Audio.SetMusic(true);
                    game.StartNew();
                    break;
                default:
                    _launching = false;
                    Audio.SetMusic(true);
                    GoHome();
                    break;
            }
        }

        /// <summary>Once consent is resolved (answered, timed out or not needed) the ad network and analytics may start.</summary>
        private void StartNetworks(ConsentAnswer consent)
        {
            if (_networksStarted) return;
            _networksStarted = true;
            Ads.Initialize(consent.AdsPersonalized);
            Analytics.SetConsent(consent);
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
