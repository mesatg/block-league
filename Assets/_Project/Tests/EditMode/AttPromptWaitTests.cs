using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class AttPromptWaitTests
    {
        [Test]
        public void PromptNeverTakesFocus_GivesUpAfterAppearTime()
        {
            var w = new AttPromptWait(0f);
            Assert.IsTrue(w.KeepWaiting(AttPromptWait.AppearSeconds - 0.1f));
            Assert.IsFalse(w.KeepWaiting(AttPromptWait.AppearSeconds));
        }

        [Test]
        public void PromptOnScreen_WaitsForThePlayerBeyondTheAppearTime()
        {
            var w = new AttPromptWait(0f);
            w.FocusChanged(false, 1f);
            Assert.IsTrue(w.KeepWaiting(30f));
        }

        [Test]
        public void FocusBackWithoutAnswer_GivesUpAfterReturnGrace()
        {
            // A call, Control Center or an app switch took the focus, or iOS dismissed the prompt on background.
            var w = new AttPromptWait(0f);
            w.FocusChanged(false, 1f);
            w.FocusChanged(true, 20f);
            Assert.IsTrue(w.KeepWaiting(20f + AttPromptWait.ReturnSeconds - 0.1f));
            Assert.IsFalse(w.KeepWaiting(20f + AttPromptWait.ReturnSeconds));
        }

        [Test]
        public void FocusLostAgainDuringGrace_WaitsAgain()
        {
            var w = new AttPromptWait(0f);
            w.FocusChanged(false, 1f);
            w.FocusChanged(true, 2f);
            w.FocusChanged(false, 3f);
            Assert.IsTrue(w.KeepWaiting(10f));
        }

        [Test]
        public void FocusGainedWithoutLoss_DoesNotExtendTheAppearTime()
        {
            var w = new AttPromptWait(0f);
            w.FocusChanged(true, 4.5f);
            Assert.IsFalse(w.KeepWaiting(AttPromptWait.AppearSeconds));
        }

        [Test]
        public void OverallCap_EndsTheWaitEvenWhileAway()
        {
            var w = new AttPromptWait(10f);
            w.FocusChanged(false, 11f);
            Assert.IsTrue(w.KeepWaiting(10f + AttPromptWait.MaxSeconds - 0.1f));
            Assert.IsFalse(w.KeepWaiting(10f + AttPromptWait.MaxSeconds));
        }
    }
}
