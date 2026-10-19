using BlockLeague.Core;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class ConsentDecisionTests
    {
        private const int NoGdpr = 0;
        private const int Gdpr = 1;
        private const int Unknown = ConsentDecision.GdprUnknown;
        private const string AllPurposes = "1111111111";

        private static ConsentAnswer Android(bool canRequestAds, int gdprApplies, string purposes) =>
            ConsentDecision.Decide(canRequestAds, gdprApplies, purposes, false, false);

        [Test]
        public void CannotRequestAds_DeniesEverything()
        {
            Assert.AreEqual(ConsentAnswer.Denied, Android(false, NoGdpr, AllPurposes));
            Assert.AreEqual(ConsentAnswer.Denied, Android(false, Gdpr, AllPurposes));
        }

        [Test]
        public void OutsideGdpr_GrantsEverything()
        {
            Assert.AreEqual(ConsentAnswer.Granted, Android(true, NoGdpr, null));
            Assert.AreEqual(ConsentAnswer.Granted, Android(true, Unknown, ""));
        }

        [Test]
        public void Gdpr_DoNotConsent_DeniesEverythingEvenThoughAdsCanBeRequested()
        {
            // UMP reports CanRequestAds() == true after "Do not consent" (status OBTAINED); only TCF tells the truth.
            Assert.AreEqual(ConsentAnswer.Denied, Android(true, Gdpr, "0000000000"));
        }

        [Test]
        public void Gdpr_NoTcfString_DeniesEverything()
        {
            Assert.AreEqual(ConsentAnswer.Denied, Android(true, Gdpr, null));
            Assert.AreEqual(ConsentAnswer.Denied, Android(true, Gdpr, ""));
        }

        [Test]
        public void Gdpr_AllPurposes_GrantsEverything() => Assert.AreEqual(ConsentAnswer.Granted, Android(true, Gdpr, AllPurposes));

        [Test]
        public void Gdpr_OnlyPurpose1_AnalyticsOnly()
        {
            var answer = Android(true, Gdpr, "1000000000");
            Assert.IsTrue(answer.Analytics);
            Assert.IsFalse(answer.AdsPersonalized);
        }

        [Test]
        public void Gdpr_Purposes134_PersonalizedAds()
        {
            var answer = Android(true, Gdpr, "1011");
            Assert.IsTrue(answer.Analytics);
            Assert.IsTrue(answer.AdsPersonalized);
        }

        [Test]
        public void Gdpr_MissingPurpose4_NotPersonalized() => Assert.IsFalse(Android(true, Gdpr, "1110000000").AdsPersonalized);

        [Test]
        public void Gdpr_MissingPurpose3_NotPersonalized() => Assert.IsFalse(Android(true, Gdpr, "1101000000").AdsPersonalized);

        [Test]
        public void Gdpr_ShortString_MissingPurposesAreNotConsented() => Assert.IsFalse(Android(true, Gdpr, "101").AdsPersonalized);

        [Test]
        public void Gdpr_Purpose1Missing_NothingGranted()
        {
            var answer = Android(true, Gdpr, "0111111111");
            Assert.IsFalse(answer.Analytics);
            Assert.IsFalse(answer.AdsPersonalized);
        }

        [Test]
        public void Ios_AttDenied_AnalyticsStaysButAdsAreNotPersonalized()
        {
            var answer = ConsentDecision.Decide(true, NoGdpr, null, true, false);
            Assert.IsTrue(answer.Analytics);
            Assert.IsFalse(answer.AdsPersonalized);
        }

        [Test]
        public void Ios_AttAuthorized_FollowsTcf()
        {
            Assert.AreEqual(ConsentAnswer.Granted, ConsentDecision.Decide(true, Gdpr, AllPurposes, true, true));
            Assert.AreEqual(ConsentAnswer.Denied, ConsentDecision.Decide(true, Gdpr, "0000", true, true));
        }

        [Test]
        public void PurposeConsented_ReadsOneBasedPositions()
        {
            Assert.IsTrue(ConsentDecision.PurposeConsented("01", 2));
            Assert.IsFalse(ConsentDecision.PurposeConsented("01", 1));
            Assert.IsFalse(ConsentDecision.PurposeConsented("01", 3));
            Assert.IsFalse(ConsentDecision.PurposeConsented("01", 0));
            Assert.IsFalse(ConsentDecision.PurposeConsented(null, 1));
        }
    }
}
