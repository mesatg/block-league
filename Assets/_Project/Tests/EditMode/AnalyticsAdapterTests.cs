using System;
using BlockLeague.Platform.Analytics;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class AnalyticsAdapterTests
    {
        private sealed class FailingChecker : IAnalyticsDependencyChecker
        {
            public void Check(Action<bool> done) => done(false);
        }

        private sealed class ThrowingChecker : IAnalyticsDependencyChecker
        {
            public void Check(Action<bool> done) => throw new InvalidOperationException("no config");
        }

        private sealed class PendingChecker : IAnalyticsDependencyChecker
        {
            public Action<bool> Done;
            public void Check(Action<bool> done) => Done = done;
        }

        [Test]
        public void ParamMapper_IntsLongsDoublesStrings()
        {
            var r = AnalyticsParamMapper.Map(new (string, object)[]
            {
                ("a", 3), ("b", 4L), ("c", 1.5f), ("d", 2.5), ("e", "x"),
            });
            Assert.AreEqual(5, r.Length);
            Assert.AreEqual(("a", (object)3L), r[0]);
            Assert.IsInstanceOf<long>(r[1].value);
            Assert.AreEqual(1.5, (double)r[2].value, 1e-6);
            Assert.AreEqual(2.5, (double)r[3].value, 1e-9);
            Assert.AreEqual("x", r[4].value);
        }

        [Test]
        public void ParamMapper_OtherTypesBecomeStrings()
        {
            var r = AnalyticsParamMapper.Map(new (string, object)[] { ("b", true), ("n", null), ("e", DayOfWeek.Friday) });
            Assert.AreEqual("True", r[0].value);
            Assert.AreEqual("", r[1].value);
            Assert.AreEqual("Friday", r[2].value);
            Assert.AreEqual(0, AnalyticsParamMapper.Map(null).Length);
        }

        [Test]
        public void Analytics_NoConfig_FallsBackToNull()
        {
            var svc = new FirebaseAnalyticsService(new FailingChecker());
            Assert.DoesNotThrow(() => svc.Log("level_start", ("level", 1)));
            Assert.DoesNotThrow(() => svc.SetConsent(ConsentAnswer.Granted));
            Assert.AreEqual(0, svc.QueuedCount);
            Assert.IsTrue(svc.IsDisabled);

            var thrown = new FirebaseAnalyticsService(new ThrowingChecker());
            Assert.DoesNotThrow(() => thrown.Log("x"));
            Assert.AreEqual(0, thrown.QueuedCount);
        }

        [Test]
        public void Analytics_QueuesUntilReady_CappedAt50()
        {
            var checker = new PendingChecker();
            var svc = new FirebaseAnalyticsService(checker);
            for (int i = 0; i < 60; i++) svc.Log("e", ("i", i));
            Assert.AreEqual(50, svc.QueuedCount);
            checker.Done(false);
            Assert.AreEqual(0, svc.QueuedCount);
        }
    }
}
