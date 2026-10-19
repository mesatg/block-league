using System;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using GoogleMobileAds.Ump.Api;
using UnityEngine;
#if UNITY_IOS
using Unity.Advertisement.IosSupport;
#endif

namespace BlockLeague.Platform.Consent
{
    /// <summary>
    /// <see cref="IConsentService"/> on Google's User Messaging Platform plus, on iOS, Apple's App Tracking
    /// Transparency prompt. Launch flow (every launch, as Google requires): UMP consent information update, the UMP
    /// form when its status is Required, then the ATT prompt (iOS, only while the status is undetermined and only
    /// when ads could be personalized). The answer is <see cref="ConsentDecision.Decide"/> over UMP
    /// <c>CanRequestAds()</c> and the IAB TCF values UMP stored (<see cref="TcfStorage"/>): CanRequestAds alone is
    /// also true after "Do not consent". A failed update still decides from the consent cached by the last session
    /// (UMP keeps it), so an offline launch keeps a returning player's answer. While the form or the ATT prompt is on
    /// screen <see cref="IsShowingForm"/> is true, which suspends the launch timeout. UMP callbacks may arrive on any
    /// thread, so they only set flags; every SDK call that follows and the answer itself run on the main thread
    /// through <see cref="MainThreadPump"/>, and the answer is delivered exactly once (errors answer Denied).
    /// LevelPlay gets the ad answer from the app (<c>LevelPlayPrivacySettings.SetGDPRConsent</c>) and reads TCF itself.
    /// </summary>
    public sealed class UmpAttConsentService : IConsentService
    {
        // Safety net only; the launch flow in AppRoot applies its own, shorter timeout while no form is showing.
        private const float FlowTimeoutSeconds = 600f;
        // The ATT prompt did not take the app's focus within this time: it is not showing (e.g. the app was not active).
        private const float AttPromptAppearSeconds = 5f;

        private volatile bool _answered;
        private volatile bool _formShowing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            ServiceFactory.RegisterConsent(_ => new UmpAttConsentService());
#endif
        }

        /// <summary>True until the first answer this session, so the launch flow runs the UMP update every launch.</summary>
        public bool NeedsConsent => !_answered;

        public bool IsShowingForm => _formShowing;

        public bool CanShowPrivacyOptions
        {
            get
            {
                try { return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required; }
                catch (Exception e) { Debug.LogWarning($"UMP privacy options status failed: {e.Message}"); return false; }
            }
        }

        // Overlapping calls share one UMP flow: a second RequestConsent (e.g. Settings while the launch request is
        // still pending) joins it and gets the same answer. ShowPrivacyOptions while its form is already showing joins
        // that form and is answered when it closes, so a second form is never opened.
        private readonly JoinedRequest<ConsentAnswer> _consent = new JoinedRequest<ConsentAnswer>();
        private readonly JoinedRequest<bool> _privacy = new JoinedRequest<bool>();

        // The consent run and the privacy options form are serialized: whichever arrives second waits for the first
        // to finish and then runs, so two UMP forms are never open at once (a RequestConsent after a closed form
        // returns immediately with the updated status).
        private readonly SerialGate _gate = new SerialGate();

        public void RequestConsent(Action<ConsentAnswer> done)
        {
            _consent.Join(done, () => _gate.Run(finished =>
            {
                var once = new MainThreadOnce<ConsentAnswer>(answer =>
                {
                    _answered = true;
                    _formShowing = false;
                    finished();
                    _consent.Complete(answer);
                }, FlowTimeoutSeconds, ConsentAnswer.Denied);
                MainThreadPump.Register(once);
                MainThreadPump.Register(new GuardedTickable(new Flow(once, this), _ => once.Post(ConsentAnswer.Denied)));
            }));
        }

        public void ShowPrivacyOptions(Action done)
        {
            _privacy.Join(_ => done?.Invoke(), () => _gate.Run(finished =>
            {
                // No timeout: the player may keep the form open as long as they like.
                var once = new MainThreadOnce<bool>(v => { _formShowing = false; finished(); _privacy.Complete(v); }, float.PositiveInfinity, true);
                MainThreadPump.Register(once);
                try
                {
                    _formShowing = true;
                    ConsentForm.ShowPrivacyOptionsForm(error =>
                    {
                        if (error != null) Debug.LogWarning($"UMP privacy options form failed: {error.Message}");
                        once.Post(true);
                    });
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"UMP privacy options form threw: {e.Message}");
                    once.Post(true);
                }
            }));
        }

        /// <summary>One launch consent run: UMP callbacks set flags, ticks on the main thread advance the steps.</summary>
        private sealed class Flow : IMainThreadTickable
        {
            private enum Step { Update, LoadForm, ShowForm, Att, Finished }

            private readonly MainThreadOnce<ConsentAnswer> _once;
            private readonly UmpAttConsentService _owner;
            private Step _step = Step.Update;
            private volatile bool _updateDone;
            private volatile bool _updateFailed;
            private volatile bool _formLoadDone;
            private volatile bool _formClosed;
            private volatile ConsentForm _loadedForm;
            private bool _canRequestAds;
            private int _gdprApplies = ConsentDecision.GdprUnknown;
            private string _purposes;
            private float _attDeadline;
            private volatile bool _attTookFocus;

            public Flow(MainThreadOnce<ConsentAnswer> once, UmpAttConsentService owner)
            {
                _once = once;
                _owner = owner;
                try
                {
                    ConsentInformation.Update(new ConsentRequestParameters(), updateError =>
                    {
                        if (updateError != null)
                        {
                            // Offline or blocked: UMP still knows the consent cached by the last session.
                            Debug.LogWarning($"UMP update failed: {updateError.Message}");
                            _updateFailed = true;
                        }
                        _updateDone = true;
                    });
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"UMP update threw: {e.Message}");
                    _updateFailed = true;
                    _updateDone = true;
                }
            }

            public bool Done => _step == Step.Finished || _once.Done;

            public void Tick(float now)
            {
                switch (_step)
                {
                    case Step.Update:
                        if (!_updateDone) return;
                        if (!_updateFailed && FormRequired()) LoadForm();
                        else AfterUmp(now);
                        return;

                    case Step.LoadForm:
                        if (!_formLoadDone) return;
                        var form = _loadedForm;
                        if (form == null) AfterUmp(now); // load failed: decide from what UMP has
                        else ShowForm(form);
                        return;

                    case Step.ShowForm:
                        if (!_formClosed) return;
                        _owner._formShowing = false;
                        AfterUmp(now);
                        return;

                    case Step.Att:
#if UNITY_IOS
                        bool undetermined = ATTrackingStatusBinding.GetAuthorizationTrackingStatus()
                            == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED;
                        // The prompt takes the app's focus while it is on screen; then wait for the player's answer.
                        if (undetermined && (_attTookFocus || now < _attDeadline)) return;
#endif
                        Finish(Decide(true));
                        return;
                }
            }

            private static bool FormRequired()
            {
                try { return ConsentInformation.ConsentStatus == ConsentStatus.Required && ConsentInformation.IsConsentFormAvailable(); }
                catch (Exception e) { Debug.LogWarning($"UMP consent status failed: {e.Message}"); return false; }
            }

            private void LoadForm()
            {
                _step = Step.LoadForm;
                try
                {
                    ConsentForm.Load((form, loadError) =>
                    {
                        if (loadError != null) Debug.LogWarning($"UMP form load failed: {loadError.Message}");
                        _loadedForm = loadError == null ? form : null;
                        _formLoadDone = true;
                    });
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"UMP form load threw: {e.Message}");
                    _loadedForm = null;
                    _formLoadDone = true;
                }
            }

            private void ShowForm(ConsentForm form)
            {
                _step = Step.ShowForm;
                _owner._formShowing = true;
                try
                {
                    form.Show(showError =>
                    {
                        if (showError != null) Debug.LogWarning($"UMP form failed: {showError.Message}");
                        _formClosed = true;
                    });
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"UMP form show threw: {e.Message}");
                    _formClosed = true;
                }
            }

            /// <summary>UMP is finished: read its result, then ask ATT (iOS) or answer.</summary>
            private void AfterUmp(float now)
            {
                try { _canRequestAds = ConsentInformation.CanRequestAds(); }
                catch (Exception e) { Debug.LogWarning($"UMP CanRequestAds threw: {e.Message}"); Finish(ConsentAnswer.Denied); return; }
                if (!TcfStorage.TryRead(out _gdprApplies, out _purposes)) { Finish(ConsentAnswer.Denied); return; }
#if UNITY_IOS
                // ATT only matters when the ads could otherwise be personalized.
                if (Decide(false).AdsPersonalized
                    && ATTrackingStatusBinding.GetAuthorizationTrackingStatus()
                        == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED)
                {
                    _step = Step.Att;
                    _attDeadline = now + AttPromptAppearSeconds;
                    Application.focusChanged += OnFocusChanged;
                    _owner._formShowing = true;
                    ATTrackingStatusBinding.RequestAuthorizationTracking();
                    return;
                }
#endif
                Finish(Decide(true));
            }

            private void OnFocusChanged(bool focused)
            {
                if (!focused) _attTookFocus = true;
            }

            private ConsentAnswer Decide(bool withAtt)
            {
#if UNITY_IOS
                bool attApplicable = withAtt;
                bool attAuthorized = ATTrackingStatusBinding.GetAuthorizationTrackingStatus()
                    == ATTrackingStatusBinding.AuthorizationTrackingStatus.AUTHORIZED;
#else
                const bool attApplicable = false;
                const bool attAuthorized = false;
#endif
                return ConsentDecision.Decide(_canRequestAds, _gdprApplies, _purposes, attApplicable, attAuthorized);
            }

            private void Finish(ConsentAnswer answer)
            {
                _step = Step.Finished;
                Application.focusChanged -= OnFocusChanged;
                _owner._formShowing = false;
                _once.Post(answer);
            }
        }
    }
}
