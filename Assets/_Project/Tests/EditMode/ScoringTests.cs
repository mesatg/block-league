using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class ScoringTests
    {
        private readonly ScoringConfig _cfg = new ScoringConfig();

        private static LineInfo Row(int index, int dominantCount, int sport = 0) =>
            new LineInfo(new Line(true, index), sport, dominantCount, 8);

        private static ClearResult Clear(int uniqueCells, params LineInfo[] lines) => new ClearResult(lines, uniqueCells);

        [Test]
        public void Placement_OnePointPerCell()
        {
            var score = ScoreCalculator.Score(4, ClearResult.None, 1f, false, _cfg);
            Assert.AreEqual(4, score.PlacementPoints);
            Assert.AreEqual(0, score.ClearPoints);
            Assert.AreEqual(4, score.Total);
        }

        [Test]
        public void TwoRows_NoBonus_Combo1_Is320()
        {
            var score = ScoreCalculator.Score(0, Clear(16, Row(0, 3), Row(1, 4)), 1f, false, _cfg);
            Assert.AreEqual(320, score.ClearPoints);
            Assert.IsEmpty(score.Bonuses);
        }

        [Test]
        public void SixOfEight_SingleRow_Is120()
        {
            var score = ScoreCalculator.Score(0, Clear(8, Row(0, 6, sport: 2)), 1f, false, _cfg);
            Assert.AreEqual(120, score.ClearPoints);
            var bonus = score.Bonuses.Single();
            Assert.AreEqual(2, bonus.Sport);
            Assert.IsFalse(bonus.Perfect);
        }

        [Test]
        public void FiveOfEight_NoBonus()
        {
            var score = ScoreCalculator.Score(0, Clear(8, Row(0, 5)), 1f, false, _cfg);
            Assert.AreEqual(80, score.ClearPoints);
            Assert.IsEmpty(score.Bonuses);
        }

        [Test]
        public void EightOfEight_SingleRow_Is160_Perfect()
        {
            var score = ScoreCalculator.Score(0, Clear(8, Row(0, 8)), 1f, false, _cfg);
            Assert.AreEqual(160, score.ClearPoints);
            Assert.IsTrue(score.Bonuses.Single().Perfect);
        }

        [Test]
        public void TwoRows_OneBonus_UsesMean_Is400()
        {
            var score = ScoreCalculator.Score(0, Clear(16, Row(0, 6), Row(1, 3)), 1f, false, _cfg);
            Assert.AreEqual(400, score.ClearPoints);
        }

        [Test]
        public void ComboMultiplier_AppliesToClearPoints()
        {
            var score = ScoreCalculator.Score(2, Clear(8, Row(0, 3)), 1.5f, false, _cfg);
            Assert.AreEqual(120, score.ClearPoints);
            Assert.AreEqual(122, score.Total);
        }

        [Test]
        public void CleanSheet_AddsThreeHundred()
        {
            var score = ScoreCalculator.Score(1, Clear(8, Row(0, 3)), 1f, true, _cfg);
            Assert.AreEqual(300, score.CleanSheetPoints);
            Assert.AreEqual(1 + 80 + 300, score.Total);
        }

        [Test]
        public void CleanSheet_NotAwardedWithoutClear()
        {
            var score = ScoreCalculator.Score(1, ClearResult.None, 1f, true, _cfg);
            Assert.AreEqual(0, score.CleanSheetPoints);
        }

        [Test]
        public void Combo_Sequence()
        {
            var combo = new ComboTracker(_cfg);
            combo.Register(true);
            Assert.AreEqual(1f, combo.Multiplier);
            combo.Register(true);
            Assert.AreEqual(1.5f, combo.Multiplier);
            combo.Register(true);
            Assert.AreEqual(2f, combo.Multiplier);

            combo.Register(false);
            combo.Register(false);
            Assert.AreEqual(3, combo.Combo);

            combo.Register(false);
            Assert.AreEqual(0, combo.Combo);
            Assert.AreEqual(1f, combo.Multiplier);
        }

        [Test]
        public void Combo_ClearWithinWindow_Continues()
        {
            var combo = new ComboTracker(_cfg);
            combo.Register(true);
            combo.Register(false);
            combo.Register(false);
            combo.Register(true);
            Assert.AreEqual(2, combo.Combo);
            Assert.AreEqual(0, combo.MovesSinceClear);
        }

        [Test]
        public void Combo_Restore_SetsState()
        {
            var combo = new ComboTracker(_cfg);
            combo.Restore(4, 2);
            Assert.AreEqual(4, combo.Combo);
            Assert.AreEqual(2, combo.MovesSinceClear);
            combo.Register(false);
            Assert.AreEqual(0, combo.Combo);
        }
    }
}
