namespace Engine;

/// <summary>
/// Text in a <see cref="Typeface"/>, sized and placed the way CSS does it: a size is the em, a line box
/// is the size tall (line-height: 1) with the glyphs centred in it, and letter spacing is added between
/// letters. Sizes, positions and spacing are in dp, like everything else; underneath, each size is
/// rasterized at the device's pixel size, rounded to a whole pixel, and glyphs land on whole device
/// pixels, so text stays crisp at any density.
/// </summary>
public static class Text
{
    /// <summary>The width of <paramref name="s"/> as drawn.</summary>
    public static float Width(Typeface face, float size, string s, float spacing = 0f)
    {
        float d = Screen.Density;
        var f = face.At(Px(size));
        return MeasureTextEx(f, s, f.BaseSize, spacing * d).X / d;
    }

    /// <summary>The height of a line box at <paramref name="size"/>: the size, rounded to whole device pixels.</summary>
    public static float Height(float size) => Px(size) / Screen.Density;

    /// <summary>Draws <paramref name="s"/> with its line box's top-left corner at x, y.</summary>
    public static void Draw(Typeface face, float size, string s, float x, float y, Color c, float spacing = 0f)
    {
        float d = Screen.Density;
        int px = Px(size);
        var f = face.At(px);
        // In device pixels, then drawn at 1/density, which the projection scales back up: glyph for pixel.
        var at = new Vector2(MathF.Round(x * d), MathF.Round(y * d - (f.BaseSize - px) / 2f));
        if (spacing == 0) DrawTextEx(f, s, at / d, f.BaseSize / d, 0, c);   // whole-pixel advances already
        else DrawTracked(f, s, at, spacing * d, c, d);
    }

    /// <summary>Draws <paramref name="s"/> centred on <paramref name="cx"/>, with its line box's top at <paramref name="y"/>.</summary>
    public static void DrawCentred(Typeface face, float size, string s, float cx, float y, Color c) =>
        Draw(face, size, s, cx - Width(face, size, s) / 2, y, c);

    /// <summary>
    /// A word-wrapped paragraph, at most <paramref name="maxLines"/> lines, the last one cut short with an
    /// ellipsis if the text goes on. Returns the height used. <paramref name="balance"/> evens out the line
    /// lengths without adding a line (CSS text-wrap: balance); <paramref name="center"/> centres each line.
    /// </summary>
    public static float Paragraph(Typeface face, float size, string text, float x, float y, float maxW, Color c,
        int maxLines = 99, float lineHeight = 1.5f, float spacing = 0f, bool balance = false, bool center = false)
    {
        var lines = Wrap(face, size, text, maxW, spacing);
        if (balance && lines.Count > 1 && lines.Count <= maxLines) lines = Balance(face, size, text, maxW, spacing, lines.Count);
        float em = Height(size);
        float lineH = Px(size) * lineHeight / Screen.Density;
        float lead = (lineH - em) / 2;
        int n = Math.Min(lines.Count, maxLines);
        for (int i = 0; i < n; i++)
        {
            string line = i == n - 1 && lines.Count > n ? Ellipsize(face, size, string.Join(" ", lines.Skip(i)), maxW) : lines[i];
            float lx = center ? x + (maxW - Width(face, size, line, spacing)) / 2 : x;
            Draw(face, size, line, lx, y + lead + i * lineH, c, spacing);
        }
        return n * lineH;
    }

    /// <summary>The height <see cref="Paragraph"/> would use, without drawing (balancing never adds a line).</summary>
    public static float ParagraphHeight(Typeface face, float size, string text, float maxW, float lineHeight = 1.5f, float spacing = 0f) =>
        Wrap(face, size, text, maxW, spacing).Count * Px(size) * lineHeight / Screen.Density;

    /// <summary>Greedy word wrap: as many words per line as fit in <paramref name="maxW"/>.</summary>
    public static List<string> Wrap(Typeface face, float size, string text, float maxW, float spacing = 0f)
    {
        var lines = new List<string>();
        string line = "";
        foreach (var word in text.Split(' '))
        {
            string cand = line.Length == 0 ? word : line + " " + word;
            if (Width(face, size, cand, spacing) > maxW && line.Length > 0)
            {
                lines.Add(line);
                line = word;
            }
            else line = cand;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    /// <summary>The narrowest wrap that still takes only <paramref name="count"/> lines.</summary>
    public static List<string> Balance(Typeface face, float size, string text, float maxW, float spacing, int count)
    {
        var best = Wrap(face, size, text, maxW, spacing);
        float lo = maxW / count, hi = maxW;
        for (int i = 0; i < 8; i++)
        {
            float mid = (lo + hi) / 2;
            var lines = Wrap(face, size, text, mid, spacing);
            if (lines.Count <= count) { best = lines; hi = mid; }
            else lo = mid;
        }
        return best;
    }

    /// <summary><paramref name="s"/>, cut short with "..." if it is wider than <paramref name="maxW"/>.</summary>
    public static string Ellipsize(Typeface face, float size, string s, float maxW)
    {
        if (Width(face, size, s) <= maxW) return s;
        while (s.Length > 1 && Width(face, size, s + "...") > maxW) s = s[..^1];
        return s.TrimEnd() + "...";
    }

    /// <summary>
    /// Draws <paramref name="s"/> centred on <paramref name="centre"/> and turned <paramref name="deg"/>
    /// degrees about it, for a stamp or a label at an angle. The box it is centred in is the text's width by
    /// the face's full height, ascent to descent; <paramref name="shiftY"/> moves the text down within it.
    /// </summary>
    public static void DrawRotated(Typeface face, float size, string s, Vector2 centre, float deg, Color c, float shiftY = 0f)
    {
        float d = Screen.Density;
        var f = face.At(Px(size));
        var m = MeasureTextEx(f, s, f.BaseSize, 0);
        DrawTextPro(f, s, centre, new Vector2(m.X / 2, m.Y / 2) / d + new Vector2(0, shiftY), deg, f.BaseSize / d, 0, c);
    }

    /// <summary>A size in dp as the whole device pixels it is rasterized at.</summary>
    private static int Px(float size) => Math.Max(1, (int)MathF.Round(size * Screen.Density));

    /// <summary>
    /// Letter-spaced text, glyph by glyph: the fractional spacing still adds up, but each glyph lands on a
    /// whole pixel instead of being resampled half a pixel off, which blurs it. <paramref name="at"/> and
    /// <paramref name="spacing"/> are in device pixels; <paramref name="d"/> is the density.
    /// </summary>
    private static unsafe void DrawTracked(Font f, string s, Vector2 at, float spacing, Color c, float d)
    {
        float x = at.X;
        foreach (var rune in s.EnumerateRunes())
        {
            int cp = rune.Value, i = GetGlyphIndex(f, cp);
            if (cp != ' ' && cp != '\t') DrawTextCodepoint(f, cp, new Vector2(MathF.Round(x), at.Y) / d, f.BaseSize / d, c);
            int adv = f.Glyphs[i].AdvanceX;
            x += (adv != 0 ? adv : f.Recs[i].Width) + spacing;
        }
    }
}
