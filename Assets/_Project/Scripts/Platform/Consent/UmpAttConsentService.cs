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
    /// Transparency prompt. Launch flow: UMP update, UMP form if required, then the ATT prompt (iOS, only while the
    /// status is undetermined); the answer is <see cref="ConsentDecision.Personalized"/>. UMP callbacks may arrive on
    /// any thread, so they only set flags; every SDK call that follows and the answer itself run on the main thread
    /// through <see cref="MainThreadPump"/>, and the answer is delivered exactly once (errors answer false).
    /// LevelPlay reads the UMP/TCF result itself, so nothing is passed on to it here.
    /// </summary>
    public sealed class UmpAttConsentService : IConsentService
    {
        // Safety net only; the launch flow in AppRoot applies its own, shorter timeout.
        private const float FlowTimeoutSeconds = 600f;
        private const float AttPollSeconds = 5f;

        private volatile bool _answered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            ServiceFactory.RegisterConsent(_ => new UmpAttConsentService());
#endif
        }

        /// <summary>True until the first answer this session; AppRoot combines it with the saved Consent.Completed flag.</summary>
        public bool NeedsConsent => !_answered;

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
        private readonly JoinedRequest<bool> _consent = new JoinedRequest<bool>();
        private readonly JoinedRequest<bool> _privacy = new JoinedRequest<bool>();

        // The consent run and the privacy options form are serialized: whichever arrives second waits for the first
        // to finish and then runs, so two UMP forms are never open at once (a RequestConsent after a closed form
        // returns immediately with the updated status).
        private readonly SerialGate _gate = new SerialGate();

        public void RequestConsent(Action<bool> done)
        {
            _consent.Join(done, () => _gate.Run(finished =>
            {
                var once = new MainThreadOnce<bool>(personalized =>
                {
                    _answered = true;
                    finished();
                    _consent.Complete(personalized);
                }, FlowTimeoutSeconds, false);
                MainThreadPump.Register(once);
                MainThreadPump.Register(new GuardedTickable(new Flow(once), _ => once.Post(false)));
            }));
        }

        public void ShowPrivacyOptions(Action done)
        {
            _privacy.Join(_ => done?.Invoke(), () => _gate.Run(finished =>
            {
                // No timeout: the player may keep the form open as long as they like.
                var once = new MainThreadOnce<bool>(v => { finished(); _privacy.Complete(v); }, float.PositiveInfinity, true);
                MainThreadPump.Register(once);
                try
                {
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
            private enum Step { Ump, Att, Finished }

            private readonly MainThreadOnce<bool> _once;
            private Step _step = Step.Ump;
            private volatile bool _umpDone;
            private volatile bool _umpFailed;
            private bool _canRequestAds;
            private float? _attDeadline;

            public Flow(MainThreadOnce<bool> once)
            {
                _once = once;
                try
                {
                    ConsentInformation.Update(new ConsentRequestParameters(), updateError =>
                    {
                        if (updateError != null)
                        {
                            Debug.LogWarning($"UMP update failed: {updateError.Message}");
                            Fail();
                            return;
                        }
                        try
                        {
                            ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                            {
                                if (formError != null)
                                {
                                    Debug.LogWarning($"UMP form failed: {formError.Message}");
                                    Fail();
                                    return;
                                }
                                _umpDone = true;
                            });
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"UMP form threw: {e.Message}");
                            Fail();
                        }
                    });
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"UMP update threw: {e.Message}");
                    Fail();
                }
            }

            public bool Done => _step == Step.Finished || _once.Done;

            private void Fail()
            {
                _umpFailed = true;
                _umpDone = true;
            }

            public void Tick(float now)
            {
                if (_step == Step.Ump)
                {
                    if (!_umpDone) return;
                    if (_umpFailed) { Finish(false); return; }
                    try { _canRequestAds = ConsentInformation.CanRequestAds(); }
                    catch (Exception e) { Debug.LogWarning($"UMP CanRequestAds threw: {e.Message}"); Finish(false); return; }
#if UNITY_IOS
                    if (_canRequestAds
                        && ATTrackingStatusBinding.GetAuthorizationTrackingStatus()
                            == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED)
                    {
                        ATTrackingStatusBinding.RequestAuthorizationTracking();
                        _attDeadline = now + AttPollSeconds;
                        _step = Step.Att;
                        return;
                    }
#endif
                    Finish(Decide());
                    return;
                }

                if (_step == Step.Att)
                {
#if UNITY_IOS
                    bool undetermined = ATTrackingStatusBinding.GetAuthorizationTrackingStatus()
                        == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED;
                    if (undetermined && now < _attDeadline.Value) return;
#endif
                    Finish(Decide());
                }
            }

            private bool Decide()
            {
#if UNITY_IOS
                const bool attApplicable = true;
                bool attAuthorized = ATTrackingStatusBinding.GetAuthorizationTrackingStatus()
                    == ATTrackingStatusBinding.AuthorizationTrackingStatus.AUTHORIZED;
#else
                const bool attApplicable = false;
                const bool attAuthorized = false;
#endif
                return ConsentDecision.Personalized(false, _canRequestAds, attApplicable, attAuthorized);
            }

            private void Finish(bool personalized)
            {
                _step = Step.Finished;
                _once.Post(personalized);
            }
        }
    }
}
