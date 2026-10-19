using BlockLeague.Core;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class ConsentDecisionTests
    {
        [Test] public void UmpError_IsNeverPersonalized() => Assert.IsFalse(ConsentDecision.Personalized(true, true, false, true));
        [Test] public void CannotRequestAds_IsNotPersonalized() => Assert.IsFalse(ConsentDecision.Personalized(false, false, false, true));
        [Test] public void Android_UmpOk_IsPersonalized() => Assert.IsTrue(ConsentDecision.Personalized(false, true, false, false));
        [Test] public void Ios_AttDenied_IsNotPersonalized() => Assert.IsFalse(ConsentDecision.Personalized(false, true, true, false));
        [Test] public void Ios_AttAuthorized_IsPersonalized() => Assert.IsTrue(ConsentDecision.Personalized(false, true, true, true));
    }
}
