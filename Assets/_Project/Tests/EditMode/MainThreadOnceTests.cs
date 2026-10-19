using System.Collections.Generic;
using System.Threading.Tasks;
using BlockLeague.Services;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class MainThreadOnceTests
    {
        [Test]
        public void MainThreadOnce_ForwardsOnceOnMainThread()
        {
            var got = new List<int>();
            int mainId = System.Environment.CurrentManagedThreadId;
            int deliveredOn = -1;
            var once = new MainThreadOnce<int>(v => { got.Add(v); deliveredOn = System.Environment.CurrentManagedThreadId; }, 8f, -1);

            Task.Run(() => { once.Post(1); once.Post(2); }).Wait();
            Assert.AreEqual(0, got.Count, "nothing is delivered before the main thread ticks");
            Assert.IsFalse(once.Done);

            once.Tick(0f);
            once.Tick(1f);

            CollectionAssert.AreEqual(new[] { 1 }, got);
            Assert.AreEqual(mainId, deliveredOn);
            Assert.IsTrue(once.Done);
        }

        [Test]
        public void MainThreadOnce_TimesOut()
        {
            var got = new List<int>();
            var once = new MainThreadOnce<int>(v => got.Add(v), 8f, -1);

            once.Tick(10f);
            once.Tick(17.9f);
            Assert.AreEqual(0, got.Count);
            once.Tick(18f);
            once.Tick(30f);

            CollectionAssert.AreEqual(new[] { -1 }, got);
            Assert.IsTrue(once.Done);
        }

        [Test]
        public void MainThreadOnce_PostAfterTimeout_Ignored()
        {
            var got = new List<int>();
            var once = new MainThreadOnce<int>(v => got.Add(v), 8f, -1);

            once.Tick(0f);
            once.Tick(9f);
            once.Post(5);
            once.Tick(10f);

            CollectionAssert.AreEqual(new[] { -1 }, got);
        }

        [Test]
        public void MainThreadOnce_PostBeforeTimeout_WinsOverLateTimeout()
        {
            var got = new List<int>();
            var once = new MainThreadOnce<int>(v => got.Add(v), 8f, -1);

            once.Tick(0f);
            once.Post(7);
            once.Tick(9f);

            CollectionAssert.AreEqual(new[] { 7 }, got);
        }
    }
}
