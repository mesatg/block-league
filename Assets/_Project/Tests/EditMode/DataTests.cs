using System.Linq;
using BlockLeague.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BlockLeague.Core.Tests
{
    public class DataTests
    {
        private const string AllStarPath = "Assets/_Project/Data/Modes/AllStar.asset";
        private const string ConfigPath = "Assets/_Project/Data/GameConfig.asset";

        [Test]
        public void GameConfigAsset_Defaults_MatchCoreDefaults()
        {
            var asset = ScriptableObject.CreateInstance<GameConfigAsset>();
            var scoring = asset.ToScoring();
            var expected = new ScoringConfig();

            Assert.AreEqual(expected.PointsPerPlacedCell, scoring.PointsPerPlacedCell);
            Assert.AreEqual(expected.PointsPerClearedCell, scoring.PointsPerClearedCell);
            Assert.AreEqual(expected.ComboStep, scoring.ComboStep);
            Assert.AreEqual(expected.ComboResetAfterMoves, scoring.ComboResetAfterMoves);
            Assert.AreEqual(expected.SportBonusThreshold, scoring.SportBonusThreshold);
            Assert.AreEqual(expected.SportBonusMultiplier, scoring.SportBonusMultiplier);
            Assert.AreEqual(expected.PerfectMultiplier, scoring.PerfectMultiplier);
            Assert.AreEqual(expected.CleanSheetBonus, scoring.CleanSheetBonus);

            var assist = asset.ToAssist();
            var expectedAssist = new AssistConfig();
            CollectionAssert.AreEqual(expectedAssist.CurveByGame, assist.CurveByGame);
            Assert.AreEqual(expectedAssist.BaseLevel, assist.BaseLevel);
            Assert.AreEqual(expectedAssist.Candidates, assist.Candidates);
            Assert.AreEqual(expectedAssist.ReviveCandidates, assist.ReviveCandidates);
            Assert.AreEqual(expectedAssist.MercyFillThreshold, assist.MercyFillThreshold);
            Assert.AreEqual(expectedAssist.MercyLevel, assist.MercyLevel);

            Object.DestroyImmediate(asset);
        }

        [Test]
        public void ToAssist_CopiesCurve()
        {
            var asset = ScriptableObject.CreateInstance<GameConfigAsset>();
            asset.ToAssist().CurveByGame[0] = 0f;
            Assert.AreEqual(1f, asset.ToAssist().CurveByGame[0], "mutating the result must not change the asset");
            Object.DestroyImmediate(asset);
        }

        [Test]
        public void AllStar_HasFiveSportsInOrder()
        {
            var mode = AssetDatabase.LoadAssetAtPath<ModeDefinition>(AllStarPath);
            Assert.IsNotNull(mode, AllStarPath);

            Assert.AreEqual("allstar", mode.id);
            Assert.AreEqual("All-Star", mode.displayName);
            Assert.AreEqual(8, mode.width);
            Assert.AreEqual(8, mode.height);
            CollectionAssert.AreEqual(new[] { "football", "basketball", "tennis", "volleyball", "baseball" }, mode.sports.Select(s => s.id));
            CollectionAssert.AreEqual(new[] { "GOAL!", "SWISH!", "ACE!", "SPIKE!", "HOME RUN!" }, mode.sports.Select(s => s.celebration));
            Assert.AreEqual(new Color32(0x3B, 0xC4, 0x6A, 0xFF), (Color32)mode.sports[0].color);
        }

        [Test]
        public void GameConfigAsset_Exists()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameConfigAsset>(ConfigPath), ConfigPath);
        }

        [Test]
        public void FeelConfigAsset_ExistsAndMatchesCoreDefaults()
        {
            var asset = AssetDatabase.LoadAssetAtPath<FeelConfigAsset>("Assets/_Project/Data/FeelConfig.asset");
            Assert.IsNotNull(asset);
            var a = asset.ToFeel();
            var d = new FeelConfig();
            CollectionAssert.AreEqual(d.ShakeByLines, a.ShakeByLines);
            Assert.AreEqual(d.PerfectShake, a.PerfectShake);
            Assert.AreEqual(d.MaxComboSteps, a.MaxComboSteps);
            Assert.AreEqual(d.ScoreFlyMinPoints, a.ScoreFlyMinPoints);
            Assert.AreEqual(d.MaxParticles, a.MaxParticles);
            Assert.AreEqual(d.MaxVoices, a.MaxVoices);
            Assert.AreEqual(d.MusicDuck, a.MusicDuck);
            Assert.AreEqual(d.WaveDelay, a.WaveDelay);
            Assert.AreEqual(d.TextDelay, a.TextDelay);
            Assert.AreEqual(d.CelebrationDelay, a.CelebrationDelay);
        }
    }
}
