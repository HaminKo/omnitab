using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OmniTab.Core;

namespace OmniTab.Tests;

[TestClass]
public sealed class TileLayoutTests
{
    // 100 %: padding 16, gap 8, inset 8, title 24, thumbnails 24 to 200 high.
    private static readonly TileMetrics Metrics = TileMetrics.ForScale(1.0);

    // 90 % of a 1920 x 1080 monitor.
    private static readonly PixelSize MaxPanel = new(1728, 972);

    private static readonly PixelSize Ordinary = new(1600, 1000);

    [TestMethod]
    public void NoWindowsGiveAnEmptyPanel()
    {
        TileLayout layout = TileLayout.Arrange([], MaxPanel, Metrics);

        Assert.AreEqual(new PixelSize(0, 0), layout.Panel);
        Assert.AreEqual(0, layout.Tiles.Count);
    }

    [TestMethod]
    public void OneWindowGetsTheLargestTile()
    {
        TileLayout layout = TileLayout.Arrange([Ordinary], MaxPanel, Metrics);

        Assert.AreEqual(200, layout.ThumbnailHeight);
        Tile tile = layout.Tiles.Single();
        Assert.AreEqual(new PixelRect(16, 16, 336, 248), tile.Bounds);
        Assert.AreEqual(new PixelRect(24, 24, 320, 24), tile.Title);
        Assert.AreEqual(new PixelRect(24, 56, 320, 200), tile.Slot);
        Assert.AreEqual(tile.Slot, tile.Thumbnail);
        Assert.AreEqual(new PixelRect(320, 24, 24, 24), tile.CloseButton);
        Assert.AreEqual(new PixelSize(368, 280), layout.Panel);
    }

    [TestMethod]
    public void FiveWindowsMakeTwoRowsWithTheShortOneCentred()
    {
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 5), MaxPanel, Metrics);

        // 5 tiles of 336 and 4 gaps are 1712, more than the 1696 inside the padding.
        Assert.AreEqual(200, layout.ThumbnailHeight);
        CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 1 }, layout.Tiles.Select(tile => tile.Row).ToArray());
        int firstRowWidth = layout.Tiles[3].Bounds.Right - layout.Tiles[0].Bounds.X;
        Assert.AreEqual(1368, firstRowWidth);
        Assert.AreEqual(16 + (1368 - 336) / 2, layout.Tiles[4].Bounds.X);
        Assert.AreEqual(new PixelSize(1400, 32 + 248 + 8 + 248), layout.Panel);
        CheckTiles(layout, MaxPanel);
    }

    [TestMethod]
    public void ThirtyWindowsShrinkUntilTheyFit()
    {
        List<PixelSize> windows = [];
        for (int i = 0; i < 30; i++)
        {
            windows.Add(new PixelSize(800 + 70 * i, 1000 - 20 * i));
        }

        TileLayout layout = TileLayout.Arrange(windows, MaxPanel, Metrics);

        Assert.IsLessThan(200, layout.ThumbnailHeight);
        Assert.IsGreaterThan(Metrics.MinThumbnailHeight, layout.ThumbnailHeight);
        Assert.AreEqual(30, layout.Tiles.Count);
        CheckTiles(layout, MaxPanel);

        // One pixel larger would not have fitted.
        int larger = layout.ThumbnailHeight + 1;
        TileLayout tooLarge = TileLayout.Arrange(
            windows, MaxPanel, Metrics with { MaxThumbnailHeight = larger, MinThumbnailHeight = larger });
        Assert.IsTrue(tooLarge.Panel.Width > MaxPanel.Width || tooLarge.Panel.Height > MaxPanel.Height);
    }

    [TestMethod]
    public void AVeryWideWindowIsClampedAndFittedIntoItsSlot()
    {
        Tile tile = TileLayout.Arrange([new PixelSize(5000, 500)], MaxPanel, Metrics).Tiles.Single();

        // The slot is 2.5 times as wide as high; the 10:1 window fills its width, centred.
        Assert.AreEqual(500, tile.Slot.Width);
        Assert.AreEqual(new PixelRect(tile.Slot.X, tile.Slot.Y + 75, 500, 50), tile.Thumbnail);
    }

    [TestMethod]
    public void AVeryTallWindowIsClampedAndFittedIntoItsSlot()
    {
        Tile tile = TileLayout.Arrange([new PixelSize(500, 3000)], MaxPanel, Metrics).Tiles.Single();

        // The slot is 0.75 times as wide as high; the 1:6 window fills its height, centred.
        Assert.AreEqual(150, tile.Slot.Width);
        Assert.AreEqual(new PixelRect(tile.Slot.X + 58, tile.Slot.Y, 33, 200), tile.Thumbnail);
    }

    [TestMethod]
    public void AWindowWithoutASizeGetsAnOrdinaryTile()
    {
        Tile tile = TileLayout.Arrange([new PixelSize(0, 0)], MaxPanel, Metrics).Tiles.Single();

        Assert.AreEqual(new PixelRect(24, 56, 320, 200), tile.Slot);
        Assert.AreEqual(tile.Slot, tile.Thumbnail);
    }

    [TestMethod]
    public void ATileWiderThanANarrowPanelShrinks()
    {
        PixelSize narrow = new(300, 800);

        TileLayout layout = TileLayout.Arrange([Ordinary], narrow, Metrics);

        // 16 + 8 + 1.6 * height + 8 + 16 must be at most 300.
        Assert.AreEqual(157, layout.ThumbnailHeight);
        CheckTiles(layout, narrow);
    }

    [TestMethod]
    public void TheSearchLineMovesTheTilesDownAndWidensANarrowPanel()
    {
        // Clamped to 0.75: a tile 150 + 16 wide, so a panel 198 wide without the line.
        PixelSize tall = new(600, 1000);

        TileLayout plain = TileLayout.Arrange([tall], MaxPanel, Metrics);
        TileLayout layout = TileLayout.Arrange([tall], MaxPanel, Metrics, searchLine: true);

        Assert.AreEqual(default, plain.SearchLine);
        Assert.AreEqual(new PixelSize(198, 280), plain.Panel);

        // 360 wide; the tile centred in the 328 inside the padding, under the line and a gap.
        Assert.AreEqual(200, layout.ThumbnailHeight);
        Assert.AreEqual(new PixelSize(360, 16 + 24 + 8 + 248 + 16), layout.Panel);
        Assert.AreEqual(new PixelRect(24, 16, 312, 24), layout.SearchLine);
        Assert.AreEqual(new PixelRect(16 + (328 - 166) / 2, 48, 166, 248), layout.Tiles.Single().Bounds);
        CheckTiles(layout, MaxPanel);
    }

    [TestMethod]
    public void TheSearchLineLeavesAWidePanelAsWide()
    {
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 5), MaxPanel, Metrics, searchLine: true);

        Assert.AreEqual(1400, layout.Panel.Width);
        Assert.AreEqual(new PixelRect(24, 16, 1400 - 48, 24), layout.SearchLine);
        Assert.AreEqual(48, layout.Tiles[0].Bounds.Y);
        CheckTiles(layout, MaxPanel);
    }

    [TestMethod]
    public void TheSearchLineShrinksTheThumbnailsInAFullPanel()
    {
        // Just high enough for one tile at its largest without the line.
        PixelSize full = new(1728, 280);

        TileLayout layout = TileLayout.Arrange([Ordinary], full, Metrics, searchLine: true);

        // The line and its gap, 32, come off the thumbnail.
        Assert.AreEqual(168, layout.ThumbnailHeight);
        Assert.AreEqual(280, layout.Panel.Height);
        CheckTiles(layout, full);
    }

    [TestMethod]
    public void NoWindowsGetNoSearchLine()
    {
        TileLayout layout = TileLayout.Arrange([], MaxPanel, Metrics, searchLine: true);

        Assert.AreEqual(new PixelSize(0, 0), layout.Panel);
        Assert.AreEqual(default, layout.SearchLine);
    }

    [TestMethod]
    public void TooManyWindowsStopAtTheSmallestSize()
    {
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 500), new PixelSize(400, 300), Metrics);

        Assert.AreEqual(Metrics.MinThumbnailHeight, layout.ThumbnailHeight);
        Assert.AreEqual(500, layout.Tiles.Count);
    }

    [TestMethod]
    public void SizesScaleWithTheMonitor()
    {
        TileMetrics metrics = TileMetrics.ForScale(1.5);

        Assert.AreEqual(24, metrics.Padding);
        Assert.AreEqual(300, metrics.MaxThumbnailHeight);
        Assert.AreEqual(36, metrics.MinThumbnailHeight);
    }

    [TestMethod]
    public void UpAndDownGoToTheNearestTileInTheNextRow()
    {
        // Four tiles above two centred ones, which sit under the second and third.
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 6), MaxPanel, Metrics);
        CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 1, 1 }, layout.Tiles.Select(tile => tile.Row).ToArray());

        Assert.AreEqual(4, layout.TileBelow(0));
        Assert.AreEqual(4, layout.TileBelow(1));
        Assert.AreEqual(5, layout.TileBelow(2));
        Assert.AreEqual(5, layout.TileBelow(3));
        Assert.AreEqual(1, layout.TileAbove(4));
        Assert.AreEqual(2, layout.TileAbove(5));
    }

    [TestMethod]
    public void OfTwoTilesAsNearUpTakesTheLeftOne()
    {
        // The fifth tile is centred under the gap between the second and third.
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 5), MaxPanel, Metrics);

        Assert.AreEqual(1, layout.TileAbove(4));
    }

    [TestMethod]
    public void UpAndDownStayAtTheTopAndBottomRows()
    {
        TileLayout twoRows = TileLayout.Arrange(Repeat(Ordinary, 6), MaxPanel, Metrics);
        TileLayout oneRow = TileLayout.Arrange(Repeat(Ordinary, 3), MaxPanel, Metrics);

        Assert.AreEqual(2, twoRows.TileAbove(2));
        Assert.AreEqual(5, twoRows.TileBelow(5));
        Assert.AreEqual(1, oneRow.TileAbove(1));
        Assert.AreEqual(1, oneRow.TileBelow(1));
        Assert.AreEqual(-1, oneRow.TileBelow(-1));
    }

    [TestMethod]
    public void TileAtFindsTheTileUnderAPoint()
    {
        // Row 0 from x 16 in steps of 344 (336 + gap 8); row 1 from x 360 at y 272.
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 6), MaxPanel, Metrics);

        Assert.AreEqual(0, layout.TileAt(16, 16));
        Assert.AreEqual(0, layout.TileAt(351, 263));
        Assert.AreEqual(1, layout.TileAt(360, 100));
        Assert.AreEqual(4, layout.TileAt(360, 272));
        Assert.AreEqual(5, layout.TileAt(1039, 519));
    }

    [TestMethod]
    public void TileAtFindsNothingInTheGapsAndThePadding()
    {
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 6), MaxPanel, Metrics);

        Assert.AreEqual(-1, layout.TileAt(0, 0));
        Assert.AreEqual(-1, layout.TileAt(352, 100));
        Assert.AreEqual(-1, layout.TileAt(100, 266));
        Assert.AreEqual(-1, layout.TileAt(100, 300));
        Assert.AreEqual(-1, layout.TileAt(1040, 300));
    }

    [TestMethod]
    public void IsOnCloseButtonFindsTheXAtTheTitleRowsRightEnd()
    {
        // The first tile's title row is 24, 24, 320 x 24; its X the last 24 of it.
        TileLayout layout = TileLayout.Arrange(Repeat(Ordinary, 6), MaxPanel, Metrics);

        Assert.IsTrue(layout.IsOnCloseButton(0, 320, 24));
        Assert.IsTrue(layout.IsOnCloseButton(0, 343, 47));
        Assert.IsFalse(layout.IsOnCloseButton(0, 319, 30), "on the title, left of the X");
        Assert.IsFalse(layout.IsOnCloseButton(0, 330, 48), "below the X");
        Assert.IsFalse(layout.IsOnCloseButton(0, 344, 30), "right of the X, in the inset");
        Assert.IsFalse(layout.IsOnCloseButton(1, 330, 30), "another tile's X");
        Assert.IsTrue(layout.IsOnCloseButton(1, 330 + 344, 30));
        Assert.IsFalse(layout.IsOnCloseButton(-1, 330, 30));
        Assert.IsFalse(layout.IsOnCloseButton(6, 330, 30));
    }

    [TestMethod]
    public void ATileLessThanTwiceAsWideAsItsTitleRowIsHighHasNoX()
    {
        // One row 80 px plus its thumbnails high, so they're 32 high: a tall window's title row
        // is 0.75 * 32 = 24 wide, an ordinary window's 1.6 * 32 = 51, more than twice its 24.
        TileLayout layout = TileLayout.Arrange([new PixelSize(500, 3000), Ordinary], new PixelSize(400, 80 + 32), Metrics);

        Assert.AreEqual(32, layout.ThumbnailHeight);
        Tile tall = layout.Tiles[0];
        Tile ordinary = layout.Tiles[1];
        Assert.AreEqual(24, tall.Title.Width);
        Assert.AreEqual(0, tall.CloseButton.Width);
        Assert.IsFalse(layout.IsOnCloseButton(0, tall.Title.Right - 1, tall.Title.Y));
        Assert.AreEqual(51, ordinary.Title.Width);
        Assert.AreEqual(new PixelRect(ordinary.Title.Right - 24, ordinary.Title.Y, 24, 24), ordinary.CloseButton);
    }

    private static List<PixelSize> Repeat(PixelSize size, int count)
    {
        return Enumerable.Repeat(size, count).ToList();
    }

    // Every tile inside the panel and the panel within its limit; no two tiles overlap;
    // the list's order runs left to right, then top to bottom; title and thumbnail inside
    // their tile; every row the same height; a search line inside the panel, above the tiles.
    private static void CheckTiles(TileLayout layout, PixelSize maxPanel)
    {
        Assert.IsLessThanOrEqualTo(maxPanel.Width, layout.Panel.Width);
        Assert.IsLessThanOrEqualTo(maxPanel.Height, layout.Panel.Height);
        if (layout.SearchLine != default)
        {
            Assert.IsTrue(Inside(layout.SearchLine, new PixelRect(0, 0, layout.Panel.Width, layout.Panel.Height)), "search line");
            Assert.IsLessThanOrEqualTo(layout.Tiles[0].Bounds.Y, layout.SearchLine.Bottom, "search line above the tiles");
        }

        for (int i = 0; i < layout.Tiles.Count; i++)
        {
            Tile tile = layout.Tiles[i];
            Assert.IsTrue(Inside(tile.Bounds, new PixelRect(0, 0, layout.Panel.Width, layout.Panel.Height)), $"tile {i}");
            Assert.IsTrue(Inside(tile.Title, tile.Bounds), $"title {i}");
            Assert.IsTrue(Inside(tile.Slot, tile.Bounds), $"slot {i}");
            Assert.IsTrue(Inside(tile.Thumbnail, tile.Slot), $"thumbnail {i}");
            Assert.IsTrue(Inside(tile.CloseButton, tile.Title), $"X {i}");
            Assert.AreEqual(layout.Tiles[0].Bounds.Height, tile.Bounds.Height, $"height {i}");
            if (i > 0)
            {
                Tile before = layout.Tiles[i - 1];
                bool next = tile.Row == before.Row
                    ? tile.Bounds.X >= before.Bounds.Right && tile.Bounds.Y == before.Bounds.Y
                    : tile.Row == before.Row + 1 && tile.Bounds.Y >= before.Bounds.Bottom;
                Assert.IsTrue(next, $"order {i}");
            }
        }
    }

    private static bool Inside(PixelRect inner, PixelRect outer)
    {
        return inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;
    }
}
