using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class GameFactoryTests
    {
        private static GameFactory Factory() => new GameFactory(new ScoringConfig(), new AssistConfig(), 8, 8, 5);

        /// <summary>Plays the first tray piece that fits at its first valid origin.</summary>
        private static PlaceOutcome PlayMove(GameSession s)
        {
            for (int i = 0; i < 3; i++)
            {
                if (!s.Tray[i].HasValue) continue;
                var origin = s.Board.ValidOrigins(s.Tray[i].Value.Shape).Cast<CellPos?>().FirstOrDefault();
                if (origin == null) continue;
                Assert.IsTrue(s.TryPlace(i, origin.Value, out var outcome));
                return outcome;
            }
            return null;
        }

        private static string Tray(GameSession s) => string.Join(",", s.Tray.Select(p => p?.ToString() ?? "-"));

        [Test]
        public void Start_FirstGame_IsTutorialWithFullAssist()
        {
            var handle = Factory().Start(0, 1);
            Assert.IsTrue(handle.IsTutorial);
            Assert.AreEqual(1f, handle.AssistLevel);
            CollectionAssert.AreEqual(TutorialScenario.Default().InitialBoard, handle.Session.Board.ToArray());
            Assert.AreEqual(TutorialScenario.Default().FirstTray[0].ToString(), handle.Session.Tray[0]?.ToString());
        }

        [Test]
        public void Start_SixthGame_BaseAssistNoTutorial()
        {
            var handle = Factory().Start(5, 1);
            Assert.IsFalse(handle.IsTutorial);
            Assert.AreEqual(0.1f, handle.AssistLevel, 1e-6);
            Assert.IsTrue(handle.Session.Board.IsEmpty);
        }

        [Test]
        public void Capture_StoresLevelAndTutorialFlag()
        {
            var handle = Factory().Start(0, 1);
            var saved = handle.Capture();
            Assert.AreEqual(1f, saved.AssistLevel);
            Assert.IsTrue(saved.IsTutorial);
            Assert.IsNotNull(saved.Snapshot);
        }

        [Test]
        public void Resume_AtMidAssist_ContinuesIdentically()
        {
            var factory = Factory();
            var a = factory.Start(3, 5);
            Assert.AreEqual(0.4f, a.AssistLevel, 1e-6);
            for (int i = 0; i < 4; i++) PlayMove(a.Session);

            var b = factory.Resume(a.Capture());
            Assert.IsNotNull(b);
            Assert.AreEqual(a.AssistLevel, b.AssistLevel);

            // Cover many refills: each one rolls the assist dice, so a wrong restored level diverges quickly.
            int refills = 0;
            for (int i = 0; i < 200 && a.Session.State == SessionState.Playing; i++)
            {
                var oa = PlayMove(a.Session);
                var ob = PlayMove(b.Session);
                Assert.AreEqual(oa?.Origin, ob?.Origin, $"move {i}");
                if (oa != null && oa.TrayRefilled) refills++;
                Assert.AreEqual(Tray(a.Session), Tray(b.Session), $"move {i}");
            }
            Assert.GreaterOrEqual(refills, 5, "the comparison must cover several refills");
            CollectionAssert.AreEqual(a.Session.Board.ToArray(), b.Session.Board.ToArray());
            Assert.AreEqual(a.Session.Score, b.Session.Score);
        }

        [Test]
        public void Resume_TutorialGame_DoesNotReplayTutorialTray()
        {
            var factory = Factory();
            var a = factory.Start(0, 9);
            PlayMove(a.Session);
            var b = factory.Resume(a.Capture());

            Assert.IsTrue(b.IsTutorial);
            Assert.AreEqual(Tray(a.Session), Tray(b.Session));
        }

        [Test]
        public void Resume_InvalidSnapshot_ReturnsNull()
        {
            var factory = Factory();
            ActiveGame Valid() => factory.Start(2, 3).Capture();

            var unknownShape = Valid();
            unknownShape.Snapshot.TrayShapeIds[0] = "Q9";
            Assert.IsNull(factory.Resume(unknownShape), "unknown shape id");

            var shortSports = Valid();
            shortSports.Snapshot.TraySports = new[] { 0 };
            Assert.IsNull(factory.Resume(shortSports), "short TraySports");

            var badSport = Valid();
            badSport.Snapshot.Cells[10] = 9;
            Assert.IsNull(factory.Resume(badSport), "sport out of range in cells");

            var traySport = Valid();
            traySport.Snapshot.TraySports[1] = 7;
            Assert.IsNull(factory.Resume(traySport), "sport out of range in tray");

            var ended = Valid();
            ended.Snapshot.State = SessionState.Ended;
            Assert.IsNull(factory.Resume(ended), "ended game");

            var wrongSize = Valid();
            wrongSize.Snapshot.Width = 9;
            Assert.IsNull(factory.Resume(wrongSize), "size mismatch");

            Assert.IsNull(factory.Resume(null));
            Assert.IsNull(factory.Resume(new ActiveGame()));
        }
    }
}
