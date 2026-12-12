using System;
using System.Collections.Generic;

namespace OmniTab.Core;

/// <summary>A size in physical pixels.</summary>
public readonly record struct PixelSize(int Width, int Height);

/// <summary>A rectangle in physical pixels.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    /// <summary>Whether the point is inside; the right and bottom edges are outside.</summary>
    public bool Contains(int x, int y)
    {
        return x >= X && x < Right && y >= Y && y < Bottom;
    }
}

/// <summary>The fixed sizes of the switcher's panel, in physical pixels.</summary>
public sealed record TileMetrics
{
    /// <summary>A slot is at least this many times as wide as it is high (for tall windows).</summary>
    public const double NarrowestShape = 0.75;

    /// <summary>A slot is at most this many times as wide as it is high (for wide windows).</summary>
    public const double WidestShape = 2.5;

    /// <summary>Between the panel's edge and the tiles.</summary>
    public required int Padding { get; init; }

    /// <summary>Between two tiles.</summary>
    public required int Gap { get; init; }

    /// <summary>Between a tile's edge and its title and thumbnail; the selection border is drawn in it.</summary>
    public required int Inset { get; init; }

    public required int TitleHeight { get; init; }

    public required int MaxThumbnailHeight { get; init; }

    /// <summary>Thumbnails shrink no further, even if the panel then doesn't fit.</summary>
    public required int MinThumbnailHeight { get; init; }

    /// <summary>The line above the tiles showing the typed search; a gap under it.</summary>
    public required int SearchLineHeight { get; init; }

    /// <summary>
    /// While the search line shows, the panel is at least this wide, so a panel of one narrow
    /// tile has room for the line.
    /// </summary>
    public required int MinSearchPanelWidth { get; init; }

    /// <summary>The sizes for a monitor at this scale (1.0 = 100 %).</summary>
    public static TileMetrics ForScale(double scale)
    {
        int Scaled(int dips)
        {
            return (int)Math.Round(dips * scale);
        }

        return new TileMetrics
        {
            Padding = Scaled(16),
            Gap = Scaled(8),
            Inset = Scaled(8),
            TitleHeight = Scaled(24),
            MaxThumbnailHeight = Scaled(200),
            MinThumbnailHeight = Scaled(24),
            SearchLineHeight = Scaled(24),
            MinSearchPanelWidth = Scaled(360),
        };
    }
}

/// <summary>One window's tile, relative to the panel's top-left corner.</summary>
/// <param name="Row">The row the tile is in, counted from 0 at the top.</param>
/// <param name="Bounds">The whole tile, the selection border included.</param>
/// <param name="Title">The row above the thumbnail, for the icon and the title.</param>
/// <param name="Slot">The space for the thumbnail, in the window's shape within the clamps.</param>
/// <param name="Thumbnail">The window's shape fitted into the slot and centred in it.</param>
/// <param name="CloseButton">
/// The X that closes the window, at the right end of the title row: a square as high as the
/// row; 0 wide, so none, on a tile whose row is less than twice as wide as that, where it
/// would leave too little of the row for a click that switches.
/// </param>
public sealed record Tile(int Row, PixelRect Bounds, PixelRect Title, PixelRect Slot, PixelRect Thumbnail, PixelRect CloseButton);

/// <summary>
/// Lays the switcher's tiles out in rows of equal height, like Windows 11: each tile in its
/// window's shape, the rows centred, and the thumbnails shrunk until the panel fits.
/// </summary>
public sealed class TileLayout
{
    // For a window whose size couldn't be read.
    private const double DefaultShape = 1.6;

    private TileLayout(PixelSize panel, IReadOnlyList<Tile> tiles, int thumbnailHeight, PixelRect searchLine)
    {
        Panel = panel;
        Tiles = tiles;
        ThumbnailHeight = thumbnailHeight;
        SearchLine = searchLine;
    }

    /// <summary>The panel's size; 0 x 0 when there are no windows.</summary>
    public PixelSize Panel { get; }

    /// <summary>One tile per window, in the list's order: left to right, then top to bottom.</summary>
    public IReadOnlyList<Tile> Tiles { get; }

    /// <summary>The height of every row's thumbnails.</summary>
    public int ThumbnailHeight { get; }

    /// <summary>
    /// The line above the tiles for the typed search, as far in from each side as the titles
    /// of a row that starts at the padding; 0 x 0 without one.
    /// </summary>
    public PixelRect SearchLine { get; }

    /// <summary>Lays out one tile per window.</summary>
    /// <param name="windows">Each window's size, in the switcher's order.</param>
    /// <param name="maxPanel">The largest the panel may be.</param>
    /// <param name="metrics">The fixed sizes for the monitor's scale.</param>
    /// <param name="searchLine">
    /// Leave room above the tiles for the line showing the typed search, and make the panel at
    /// least <see cref="TileMetrics.MinSearchPanelWidth"/> wide. Not without windows: that
    /// panel shows only lines of text, which the panel lays out itself.
    /// </param>
    public static TileLayout Arrange(IReadOnlyList<PixelSize> windows, PixelSize maxPanel, TileMetrics metrics, bool searchLine = false)
    {
        if (windows.Count == 0)
        {
            return new TileLayout(new PixelSize(0, 0), [], 0, default);
        }

        // The largest thumbnail height at which the panel fits, one pixel at a time: at most
        // a few hundred tries of a few dozen additions each.
        int top = TilesTop(metrics, searchLine);
        int height = metrics.MaxThumbnailHeight;
        while (height > metrics.MinThumbnailHeight && !Fits(windows, height, maxPanel, metrics, top))
        {
            height--;
        }

        return Place(windows, height, maxPanel, metrics, searchLine);
    }

    /// <summary>
    /// The tile in the row above whose centre is nearest this tile's, the left one of two
    /// as near; the tile itself in the top row.
    /// </summary>
    public int TileAbove(int index)
    {
        return NearestInRow(index, -1);
    }

    /// <summary>
    /// The tile in the row below whose centre is nearest this tile's, the left one of two
    /// as near; the tile itself in the bottom row.
    /// </summary>
    public int TileBelow(int index)
    {
        return NearestInRow(index, 1);
    }

    /// <summary>The tile at this point of the panel, in pixels; -1 between tiles and outside.</summary>
    public int TileAt(int x, int y)
    {
        for (int i = 0; i < Tiles.Count; i++)
        {
            if (Tiles[i].Bounds.Contains(x, y))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Whether this point of the panel, in pixels, is on the X of the tile at this place in the list.</summary>
    public bool IsOnCloseButton(int index, int x, int y)
    {
        return index >= 0 && index < Tiles.Count && Tiles[index].CloseButton.Contains(x, y);
    }

    private int NearestInRow(int index, int rowStep)
    {
        if (index < 0 || index >= Tiles.Count)
        {
            return index;
        }

        int row = Tiles[index].Row + rowStep;
        int centre = DoubleCentre(Tiles[index].Bounds);
        int nearest = index;
        int nearestDistance = int.MaxValue;

        // Left to right, so of two as near the left one stays.
        for (int i = 0; i < Tiles.Count; i++)
        {
            int distance = Math.Abs(DoubleCentre(Tiles[i].Bounds) - centre);
            if (Tiles[i].Row == row && distance < nearestDistance)
            {
                nearest = i;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    // Twice the horizontal centre, so it stays a whole number.
    private static int DoubleCentre(PixelRect rect)
    {
        return 2 * rect.X + rect.Width;
    }

    private static bool Fits(IReadOnlyList<PixelSize> windows, int height, PixelSize maxPanel, TileMetrics metrics, int top)
    {
        int[] widths = TileWidths(windows, height, metrics);
        int available = maxPanel.Width - 2 * metrics.Padding;
        if (Array.Exists(widths, width => width > available))
        {
            return false;
        }

        int rows = BreakIntoRows(widths, available, metrics.Gap).Count;
        return PanelHeight(rows, height, metrics, top) <= maxPanel.Height;
    }

    private static TileLayout Place(IReadOnlyList<PixelSize> windows, int height, PixelSize maxPanel, TileMetrics metrics, bool searchLine)
    {
        int[] widths = TileWidths(windows, height, metrics);
        List<(int Start, int Count, int Width)> rows =
            BreakIntoRows(widths, maxPanel.Width - 2 * metrics.Padding, metrics.Gap);

        int contentWidth = 0;
        foreach ((_, _, int width) in rows)
        {
            contentWidth = Math.Max(contentWidth, width);
        }

        // Wider for the search line: the rows are centred in it as in any panel.
        if (searchLine)
        {
            int minPanel = Math.Min(metrics.MinSearchPanelWidth, maxPanel.Width);
            contentWidth = Math.Max(contentWidth, minPanel - 2 * metrics.Padding);
        }

        int top = TilesTop(metrics, searchLine);
        int tileHeight = TileHeight(height, metrics);
        List<Tile> tiles = new(windows.Count);
        for (int row = 0; row < rows.Count; row++)
        {
            (int start, int count, int rowWidth) = rows[row];
            int x = metrics.Padding + (contentWidth - rowWidth) / 2;
            int y = top + row * (tileHeight + metrics.Gap);
            for (int i = start; i < start + count; i++)
            {
                int slotWidth = widths[i] - 2 * metrics.Inset;
                PixelRect bounds = new(x, y, widths[i], tileHeight);
                PixelRect title = new(x + metrics.Inset, y + metrics.Inset, slotWidth, metrics.TitleHeight);
                PixelRect slot = new(x + metrics.Inset, title.Bottom + metrics.Inset, slotWidth, height);
                int closeWidth = slotWidth >= 2 * metrics.TitleHeight ? metrics.TitleHeight : 0;
                PixelRect close = new(title.Right - closeWidth, title.Y, closeWidth, metrics.TitleHeight);
                tiles.Add(new Tile(row, bounds, title, slot, Fit(windows[i], slot), close));
                x += widths[i] + metrics.Gap;
            }
        }

        PixelSize panel = new(contentWidth + 2 * metrics.Padding, PanelHeight(rows.Count, height, metrics, top));
        int lineX = metrics.Padding + metrics.Inset;
        PixelRect line = searchLine
            ? new PixelRect(lineX, metrics.Padding, panel.Width - 2 * lineX, metrics.SearchLineHeight)
            : default;
        return new TileLayout(panel, tiles, height, line);
    }

    // Where the first row starts: under the padding, and under the search line if there's one.
    private static int TilesTop(TileMetrics metrics, bool searchLine)
    {
        return metrics.Padding + (searchLine ? metrics.SearchLineHeight + metrics.Gap : 0);
    }

    private static int[] TileWidths(IReadOnlyList<PixelSize> windows, int height, TileMetrics metrics)
    {
        int[] widths = new int[windows.Count];
        for (int i = 0; i < windows.Count; i++)
        {
            double shape = Math.Clamp(Shape(windows[i]), TileMetrics.NarrowestShape, TileMetrics.WidestShape);
            widths[i] = Math.Max(1, (int)Math.Round(shape * height)) + 2 * metrics.Inset;
        }

        return widths;
    }

    // Each row: its first tile, how many tiles, and its width from the first tile's left
    // edge to the last one's right edge. A row takes tiles while they fit.
    private static List<(int Start, int Count, int Width)> BreakIntoRows(int[] widths, int available, int gap)
    {
        List<(int Start, int Count, int Width)> rows = [];
        int start = 0;
        int width = 0;
        for (int i = 0; i < widths.Length; i++)
        {
            if (i > start && width + gap + widths[i] > available)
            {
                rows.Add((start, i - start, width));
                start = i;
                width = 0;
            }

            width += (i > start ? gap : 0) + widths[i];
        }

        rows.Add((start, widths.Length - start, width));
        return rows;
    }

    private static int TileHeight(int thumbnailHeight, TileMetrics metrics)
    {
        return 3 * metrics.Inset + metrics.TitleHeight + thumbnailHeight;
    }

    private static int PanelHeight(int rows, int thumbnailHeight, TileMetrics metrics, int top)
    {
        return top + metrics.Padding + rows * TileHeight(thumbnailHeight, metrics) + (rows - 1) * metrics.Gap;
    }

    private static double Shape(PixelSize window)
    {
        return window.Width > 0 && window.Height > 0 ? (double)window.Width / window.Height : DefaultShape;
    }

    // The window's shape, as large as fits in the slot, centred.
    private static PixelRect Fit(PixelSize window, PixelRect slot)
    {
        double shape = Shape(window);
        int width = slot.Width;
        int height = slot.Height;
        if (shape * slot.Height > slot.Width)
        {
            height = Math.Max(1, (int)Math.Round(slot.Width / shape));
        }
        else
        {
            width = Math.Max(1, (int)Math.Round(slot.Height * shape));
        }

        return new PixelRect(slot.X + (slot.Width - width) / 2, slot.Y + (slot.Height - height) / 2, width, height);
    }
}
