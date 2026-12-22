namespace OpenBoard.Core;

/// The small count drawn over the app's taskbar button: a red disc with a white number. Drawn here,
/// pixel by pixel like the app icons, so it needs no font or image file and comes out sharp at the
/// size the taskbar asks for (16 pixels at 100 % scaling).
public static class BadgeArt
{
    /// Above this the badge reads "9+": two digits don't fit a 16 pixel disc.
    public const int MaxShown = 9;

    /// What the badge reads for a count.
    public static string Text(int count) => count > MaxShown ? $"{MaxShown}+" : Math.Max(count, 0).ToString();

    /// For screen readers: what the number on the taskbar button means.
    public static string Description(int count) =>
        count == 1 ? "1 work item is overdue or due today" : $"{count} work items are overdue or due today";

    // The seven strokes of a digit in a box one wide and one high: top, upper right, lower right,
    // bottom, lower left, upper left, middle.
    private static readonly (double X1, double Y1, double X2, double Y2)[] Strokes =
    {
        (0, 0, 1, 0), (1, 0, 1, 0.5), (1, 0.5, 1, 1), (0, 1, 1, 1), (0, 0.5, 0, 1), (0, 0, 0, 0.5), (0, 0.5, 1, 0.5),
    };

    // Which strokes each digit lights, by index into Strokes.
    private static readonly int[][] Digits =
    {
        new[] { 0, 1, 2, 3, 4, 5 }, new[] { 1, 2 }, new[] { 0, 1, 6, 4, 3 }, new[] { 0, 1, 6, 2, 3 }, new[] { 5, 6, 1, 2 },
        new[] { 0, 5, 6, 2, 3 }, new[] { 0, 5, 6, 4, 2, 3 }, new[] { 0, 1, 2 }, new[] { 0, 1, 2, 3, 4, 5, 6 }, new[] { 0, 1, 2, 3, 5, 6 },
    };

    /// The badge for `count` as `size` by `size` pixels: blue, green, red, alpha, not premultiplied.
    public static byte[] Render(int count, int size)
    {
        var pixels = new byte[size * size * 4];
        var lines = Lines(Text(count), size);
        var half = Math.Max(0.6, size * 0.055);
        var center = size / 2.0;
        var radius = size / 2.0 - 0.25;
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                var px = column + 0.5;
                var py = row + 0.5;
                var disc = Math.Clamp(0.5 - (Math.Sqrt((px - center) * (px - center) + (py - center) * (py - center)) - radius), 0, 1);
                if (disc <= 0) continue;
                var nearest = double.MaxValue;
                foreach (var line in lines) nearest = Math.Min(nearest, Distance(px, py, line));
                var ink = Math.Clamp(0.5 - (nearest - half), 0, 1);
                var index = (row * size + column) * 4;
                pixels[index] = Mix(0x3F, ink);
                pixels[index + 1] = Mix(0x3D, ink);
                pixels[index + 2] = Mix(0xE0, ink);
                pixels[index + 3] = (byte)Math.Round(disc * 255);
            }
        }
        return pixels;
    }

    private static byte Mix(int color, double white) => (byte)Math.Round(color + (255 - color) * white);

    /// The strokes of the text in pixels, centered on the disc.
    private static List<(double X1, double Y1, double X2, double Y2)> Lines(string text, int size)
    {
        var lines = new List<(double, double, double, double)>();
        var two = text.Length > 1;
        var height = size * (two ? 0.40 : 0.46);
        var digitWidth = size * (two ? 0.20 : 0.25);
        var plusWidth = size * 0.19;
        var gap = size * 0.09;
        var total = two ? digitWidth + gap + plusWidth : digitWidth;
        var left = (size - total) / 2;
        var top = (size - height) / 2;
        var digit = text[0] - '0';
        if (digit is < 0 or > 9) return lines;
        // A one is its two right strokes; drawn in the middle of its box it sits centered.
        var shift = digit == 1 && !two ? -digitWidth / 2 : 0;
        foreach (var stroke in Digits[digit])
        {
            var (x1, y1, x2, y2) = Strokes[stroke];
            lines.Add((left + shift + x1 * digitWidth, top + y1 * height, left + shift + x2 * digitWidth, top + y2 * height));
        }
        if (two)
        {
            var cx = left + digitWidth + gap + plusWidth / 2;
            var cy = size / 2.0;
            lines.Add((cx - plusWidth / 2, cy, cx + plusWidth / 2, cy));
            lines.Add((cx, cy - plusWidth / 2, cx, cy + plusWidth / 2));
        }
        return lines;
    }

    private static double Distance(double px, double py, (double X1, double Y1, double X2, double Y2) line)
    {
        var (dx, dy) = (line.X2 - line.X1, line.Y2 - line.Y1);
        var length = dx * dx + dy * dy;
        var along = length <= 0 ? 0 : Math.Clamp(((px - line.X1) * dx + (py - line.Y1) * dy) / length, 0, 1);
        var (nx, ny) = (line.X1 + along * dx - px, line.Y1 + along * dy - py);
        return Math.Sqrt(nx * nx + ny * ny);
    }
}
