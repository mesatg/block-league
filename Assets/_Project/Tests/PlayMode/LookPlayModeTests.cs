using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlockLeague.Art;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlockLeague.Game.Tests
{
    /// <summary>The board, tray and background draw with the equipped block skin and field (Plan 5A Task 5).</summary>
    public class LookPlayModeTests
    {
        private string _saveDir;
        private AppRoot _app;
        private GameController _game;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "bl-look-" + Guid.NewGuid().ToString("N"));
            PlayerProfile.SaveDirectoryOverride = _saveDir;
            AppRoot.ServicesOverride = new AppServices
            {
                Ads = new FakeAdsService(), Iap = new FakeIapService(), Consent = new FakeConsentService(),
                Analytics = new FakeAnalyticsService(), Haptics = new FakeHapticsService(), Clock = new TestClock(),
            };
            AppRoot.SkipSplash = true;
            ArtSprites.ResetWarning();
        }

        [TearDown]
        public void TearDown()
        {
            AppRoot.ServicesOverride = null;
            AppRoot.SkipSplash = false;
            PlayerProfile.SaveDirectoryOverride = null;
            ArtSprites.ResetWarning();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator Launch(Action<PlayerProfile> seed = null)
        {
            if (seed != null)
            {
                var profile = new PlayerProfile(new TestClock());
                profile.State.Consent.Completed = true;
                seed(profile);
                profile.Save();
            }
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = UnityEngine.Object.FindFirstObjectByType<AppRoot>();
            _game = _app.Game;
            Assert.IsNotNull(_game.Session);
        }

        private void PlaceFirstFit()
        {
            var s = _game.Session;
            int slot = Enumerable.Range(0, 3).First(i => s.Tray[i].HasValue && s.Board.CanPlaceAnywhere(s.Tray[i].Value.Shape));
            Assert.IsTrue(_game.TryPlaceFromTray(slot, s.Board.ValidOrigins(s.Tray[slot].Value.Shape).First()));
        }

        private CellPos FirstFilledCell()
        {
            var b = _game.Session.Board;
            for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
                if (b.Get(new CellPos(x, y)) != Board.Empty) return new CellPos(x, y);
            throw new AssertionException("no filled cell");
        }

        [UnityTest]
        public IEnumerator Board_UsesEquippedSkinSprites()
        {
            yield return Launch();
            PlaceFirstFit();
            var p = FirstFilledCell();
            int sport = _game.Session.Board.Get(p);
            Assert.IsNotNull(_game.art.Block("blocks_classic", sport), "the art library has the sprite");
            Assert.AreSame(_game.art.Block("blocks_classic", sport), _game.BoardView.GetCellSprite(p));
            Assert.AreSame(_game.art.Get(ArtKeys.CellEmpty), _game.BoardView.GetCellSprite(new CellPos(7, 7)));
        }

        [UnityTest]
        public IEnumerator EquipSkin_RedrawsBoardAndTray()
        {
            yield return Launch();
            PlaceFirstFit();
            _game.Profile.Inventory.Grant("blocks_neon");
            _game.Profile.Inventory.Equip("blocks_neon");

            var p = FirstFilledCell();
            int sport = _game.Session.Board.Get(p);
            Assert.AreSame(_game.art.Block("blocks_neon", sport), _game.BoardView.GetCellSprite(p));
            for (int i = 0; i < 3; i++)
            {
                if (!_game.Session.Tray[i].HasValue) continue;
                Assert.AreSame(_game.art.Block("blocks_neon", _game.Session.Tray[i].Value.Sport), _game.trayView.Get(i).GetCellSprite(0), $"tray slot {i}");
            }
        }

        [UnityTest]
        public IEnumerator EquipField_ChangesFieldSpriteAndBackground()
        {
            yield return Launch();
            Assert.AreSame(_game.art.Field("field_grass"), _game.BoardView.FieldSprite);
            _game.Profile.Inventory.Grant("field_night");
            _game.Profile.Inventory.Equip("field_night");

            Assert.AreSame(_game.art.Field("field_night"), _game.BoardView.FieldSprite);
            Assert.AreEqual(_game.art.Background("field_night"), _game.worldCamera.backgroundColor);
        }

        [UnityTest]
        public IEnumerator UnknownEquippedIds_DrawDefaults()
        {
            yield return Launch(p =>
            {
                // Owned too, or the save migrator would already reset them on load.
                p.State.OwnedItems.Add("blocks_removed");
                p.State.OwnedItems.Add("field_removed");
                p.State.EquippedBlocks = "blocks_removed";
                p.State.EquippedField = "field_removed";
            });
            PlaceFirstFit();
            var p0 = FirstFilledCell();
            Assert.AreSame(_game.art.Block("blocks_classic", _game.Session.Board.Get(p0)), _game.BoardView.GetCellSprite(p0));
            Assert.AreSame(_game.art.Field("field_grass"), _game.BoardView.FieldSprite);
            Assert.AreEqual("blocks_removed", _game.Profile.State.EquippedBlocks);
            _game.Profile.Save();
            var reloaded = new PlayerProfile(new TestClock());
            Assert.AreEqual("field_removed", reloaded.State.EquippedField, "the save is left untouched");
            Assert.AreEqual("blocks_removed", reloaded.State.EquippedBlocks);
        }

        [UnityTest]
        public IEnumerator MissingArt_FallsBackToPlaceholder()
        {
            yield return Launch();
            // The scene had its art; take it away and rebuild the way a clone without generated files would start.
            _game.art = null;
            ArtSprites.ResetWarning();
            LogAssert.Expect(LogType.Warning, new Regex("art is missing"));
            _game.Init(_game.Profile);
            _game.StartNew();

            PlaceFirstFit();
            var p = FirstFilledCell();
            Assert.AreSame(PlaceholderSprites.Square, _game.BoardView.GetCellSprite(p));
            Assert.AreSame(PlaceholderSprites.Square, _game.BoardView.FieldSprite);
        }

        [UnityTest]
        public IEnumerator WithArt_FallbackSquareIsNeverCreated()
        {
            PlaceholderSprites.ReleaseForTests();
            yield return Launch();
            PlaceFirstFit();
            Assert.IsFalse(PlaceholderSprites.IsCreated);
        }

        [UnityTest]
        public IEnumerator EquipDuringGame_RedrawsWithoutLosingState()
        {
            yield return Launch();
            var s = _game.Session;
            for (int move = 0; move < 5000 && s.State == SessionState.Playing; move++)
                PlaceFirstFit();
            Assert.AreEqual(SessionState.AwaitingRevive, s.State);
            _app.Revive.CoinButton.onClick.Invoke(); // too few coins: the Shop opens on the Coins tab
            Assert.AreSame(_app.Shop, _app.Router.Current);

            var board = _game.BoardView;
            var before = new string[8 * 8];
            for (int i = 0; i < before.Length; i++) before[i] = s.Board.Get(new CellPos(i % 8, i / 8)).ToString();
            int score = s.Score;
            string tray = string.Join("|", s.Tray.Select(t => t?.ToString() ?? "-"));

            _game.Profile.Inventory.Grant("blocks_neon");
            _game.Profile.Inventory.Equip("blocks_neon");
            _app.LeaveShop();

            Assert.AreSame(_game.Session, s, "same session");
            Assert.AreEqual(SessionState.AwaitingRevive, s.State);
            Assert.AreEqual(score, s.Score);
            Assert.AreEqual(tray, string.Join("|", s.Tray.Select(t => t?.ToString() ?? "-")));
            for (int i = 0; i < before.Length; i++)
            {
                var p = new CellPos(i % 8, i / 8);
                Assert.AreEqual(before[i], s.Board.Get(p).ToString());
                int sport = s.Board.Get(p);
                if (sport != Board.Empty) Assert.AreSame(_game.art.Block("blocks_neon", sport), board.GetCellSprite(p), $"cell {p.X},{p.Y}");
            }
            Assert.AreSame(_app.Revive, _app.Router.TopPopup, "the revive offer returns");
        }

        [UnityTest]
        public IEnumerator LinePreview_GlowRunsAlongTheLine()
        {
            yield return Launch();
            // Column 3 full except row 0; row 0 full except column 3; one cell completes both.
            var cells = new int[64];
            for (int i = 0; i < cells.Length; i++) cells[i] = Board.Empty;
            for (int y = 1; y < 8; y++) cells[y * 8 + 3] = 0;
            for (int x = 0; x < 8; x++) if (x != 3) cells[x] = 0;
            var view = _game.BoardView;
            view.Bind(Board.FromArray(8, 8, cells), _game.Look);
            var dot = PieceShape.FromRows("dot", 1, "#");

            view.ShowPreview(dot, 0, new CellPos(3, 0), true);
            Assert.AreEqual(0f, view.GetPreviewRotation(new CellPos(0, 0)), 0.01f, "row-only cell: horizontal");
            Assert.AreEqual(90f, view.GetPreviewRotation(new CellPos(3, 4)), 0.01f, "column-only cell: rotated 90");
            Assert.AreEqual(0f, view.GetPreviewRotation(new CellPos(3, 0)), 0.01f, "crossing cell keeps the row glow, drawn once");
            Assert.AreEqual(-1f, view.GetPreviewRotation(new CellPos(5, 5)), "no preview elsewhere");
        }

        [UnityTest]
        public IEnumerator LineGlow_IsSoft()
        {
            yield return Launch();
            var cells = new int[64];
            for (int i = 0; i < cells.Length; i++) cells[i] = Board.Empty;
            for (int x = 1; x < 8; x++) cells[x] = 0;
            var view = _game.BoardView;
            view.Bind(Board.FromArray(8, 8, cells), _game.Look);
            view.ShowPreview(PieceShape.FromRows("dot", 1, "#"), 0, new CellPos(0, 0), true);
            float alpha = view.GetPreviewAlpha(new CellPos(4, 0));
            Assert.AreEqual(BoardView.LineGlowAlpha, alpha, 0.001f);
            Assert.LessOrEqual(alpha, 0.5f, "glow renderer alpha");
            Assert.Greater(alpha, 0f);
        }
    }
}
