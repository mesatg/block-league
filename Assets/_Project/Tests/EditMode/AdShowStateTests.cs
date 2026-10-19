using System.Collections.Generic;
using BlockLeague.Core;
using BlockLeague.Services;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class AdShowStateTests
    {
        private static AdShowState Rewarded(List<AdResult> got) => new AdShowState(r => got.Add(r), true);

        [Test]
        public void Rewarded_ThenClosed_Completed()
        {
            var got = new List<AdResult>();
            var s = Rewarded(got);
            s.Tick(0f);
            s.Displayed();
            s.Rewarded();
            s.Closed();
            s.Tick(0.1f);
            s.Tick(5f);
            CollectionAssert.AreEqual(new[] { AdResult.Completed }, got);
        }

        [Test]
        public void Closed_ThenRewardedWithinGrace_Completed()
        {
            var got = new List<AdResult>();
            var s = Rewarded(got);
            s.Tick(0f);
            s.Displayed();
            s.Closed();
            s.Tick(0.1f);
            s.Tick(1.0f);
            Assert.AreEqual(0, got.Count);
            s.Rewarded();
            s.Tick(1.1f);
            s.Tick(5f);
            CollectionAssert.AreEqual(new[] { AdResult.Completed }, got);
        }

        [Test]
        public void Closed_NoReward_SkippedAfterGrace()
        {
            var got = new List<AdResult>();
            var s = Rewarded(got);
            s.Tick(0f);
            s.Displayed();
            s.Closed();
            s.Tick(0.1f);
            s.Tick(1.5f);
            Assert.AreEqual(0, got.Count);
            s.Tick(1.7f);
            s.Rewarded(); // too late
            s.Tick(2f);
            CollectionAssert.AreEqual(new[] { AdResult.Skipped }, got);
        }

        [Test]
        public void DisplayFailed_Failed()
        {
            var got = new List<AdResult>();
            var s = Rewarded(got);
            s.Tick(0f);
            s.DisplayFailed();
            s.Tick(0.1f);
            CollectionAssert.AreEqual(new[] { AdResult.Failed }, got);
        }

        [Test]
        public void NeverStarts_FailsAfterStartTimeout()
        {
            var got = new List<AdResult>();
            var s = Rewarded(got);
            s.Tick(0f);
            s.Tick(7.9f);
            Assert.AreEqual(0, got.Count);
            s.Tick(8f);
            s.Tick(9f);
            CollectionAssert.AreEqual(new[] { AdResult.Failed }, got);
        }

        [Test]
        public void StartedButNeverCloses_FailsAtStuckNet_NotAtStartTimeout()
        {
            var got = new List<AdResult>();
            var s = Rewarded(got);
            s.Tick(0f);
            s.Displayed();
            s.Tick(60f);
            Assert.AreEqual(0, got.Count);
            s.Tick(180f);
            CollectionAssert.AreEqual(new[] { AdResult.Failed }, got);
        }

        [Test]
        public void Interstitial_ClosedCompletesImmediately()
        {
            var got = new List<AdResult>();
            var s = new AdShowState(r => got.Add(r), false);
            s.Tick(0f);
            s.Displayed();
            s.Closed();
            s.Tick(0.1f);
            CollectionAssert.AreEqual(new[] { AdResult.Completed }, got);
        }
    }

    public class PumpClockTests
    {
        [Test]
        public void ResumeFrame_DoesNotExpireDeadlines()
        {
            var clock = new PumpClock();
            var got = new List<int>();
            var once = new MainThreadOnce<int>(v => got.Add(v), 8f, -1);
            once.Tick(clock.Advance(0f));
            once.Tick(clock.Advance(5f));

            clock.SetPaused(true, 5f);      // full-screen ad takes over for 100 s
            clock.SetPaused(false, 105f);

            once.Tick(clock.Advance(105f)); // first resumed frame: the SDK's queued callback has not been seen yet
            Assert.AreEqual(0, got.Count);
            once.Post(7);                   // callback arrives
            once.Tick(clock.Advance(105.02f));
            CollectionAssert.AreEqual(new[] { 7 }, got);
        }

        [Test]
        public void PausedDuration_DoesNotCountTowardsTimeouts()
        {
            var clock = new PumpClock();
            var got = new List<int>();
            var once = new MainThreadOnce<int>(v => got.Add(v), 8f, -1);
            once.Tick(clock.Advance(0f));
            clock.SetPaused(true, 5f);
            clock.SetPaused(false, 105f);
            once.Tick(clock.Advance(105f));
            once.Tick(clock.Advance(107f)); // 5 + 2 s of running time
            Assert.AreEqual(0, got.Count);
            once.Tick(clock.Advance(109f)); // 5 + 4 s... 
            once.Tick(clock.Advance(111f)); // 11 s of running time
            CollectionAssert.AreEqual(new[] { -1 }, got);
        }
    }
}
