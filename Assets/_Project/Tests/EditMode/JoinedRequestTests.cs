using System;
using System.Collections.Generic;
using BlockLeague.Services;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class JoinedRequestTests
    {
        private sealed class Throwing : IMainThreadTickable
        {
            public bool Done => false;
            public void Tick(float now) => throw new InvalidOperationException("boom");
        }

        [Test]
        public void OverlappingJoins_StartOnce_AllGetSameAnswerOnce()
        {
            var r = new JoinedRequest<bool>();
            int starts = 0; var a = new List<bool>(); var b = new List<bool>();
            r.Join(a.Add, () => starts++);
            r.Join(b.Add, () => starts++);
            Assert.AreEqual(1, starts);
            r.Complete(true);
            r.Complete(false); // stray second completion reaches nobody
            CollectionAssert.AreEqual(new[] { true }, a);
            CollectionAssert.AreEqual(new[] { true }, b);
        }

        [Test]
        public void JoinAfterComplete_StartsNewRun()
        {
            var r = new JoinedRequest<bool>();
            int starts = 0;
            r.Join(_ => { }, () => starts++);
            r.Complete(true);
            r.Join(_ => { }, () => starts++);
            Assert.AreEqual(2, starts);
        }

        [Test]
        public void ThrowingTick_PostsFallbackPromptly_AndLeavesPump()
        {
            var got = new List<bool>();
            var once = new MainThreadOnce<bool>(got.Add, 600f, false);
            var logged = new List<Exception>();
            var g = new GuardedTickable(new Throwing(), _ => once.Post(false), logged.Add);
            g.Tick(0f);
            once.Tick(0f);
            Assert.IsTrue(g.Done);
            CollectionAssert.AreEqual(new[] { false }, got);
            Assert.AreEqual(1, logged.Count);
        }

        [Test]
        public void SerialGate_SecondJobWaitsForFirstToFinish()
        {
            var gate = new SerialGate();
            var log = new List<string>();
            Action finishFirst = null;
            gate.Run(fin => { log.Add("a"); finishFirst = fin; });
            gate.Run(fin => { log.Add("b"); fin(); });
            CollectionAssert.AreEqual(new[] { "a" }, log);
            finishFirst();
            finishFirst(); // double finish is ignored
            CollectionAssert.AreEqual(new[] { "a", "b" }, log);
        }
    }
}
