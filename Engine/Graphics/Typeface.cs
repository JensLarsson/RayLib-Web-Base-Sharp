using System.Reflection;

namespace Engine;

/// <summary>
/// A TrueType face drawn crisp at any pixel size. A size is what CSS means by font-size, the em; raylib's
/// own size is ascent to descent, about a sixth more, which makes text come out a sixth too small. Each
/// size is rasterized once, on first use, with its mid-tones lifted so thin stems stay solid, and is
/// drawn 1:1 (see <see cref="Text"/>).
/// </summary>
public sealed class Typeface
{
    /// <summary>Printable ASCII plus what running text needs: degree, middle dot, times, dashes, quotes, ellipsis.</summary>
    public static readonly int[] Latin =
        Enumerable.Range(32, 95).Concat(new[] { 176, 183, 215, 8211, 8212, 8216, 8217, 8220, 8221, 8230 }).ToArray();

    /// <summary>
    /// <see cref="Latin"/> plus the letters and signs of Europe's languages written in Latin letters (å, é, ñ, ß,
    /// ł, ő, ș, œ...), the euro sign and the bullet: for text people type, such as names in a text field. It is
    /// the set fonts with "Latin Extended" coverage have (Google Fonts' Latin Core), so it leaves out the few
    /// letters only Esperanto, Sami and old spellings use. About three times as many glyphs per size as <see cref="Latin"/>.
    /// </summary>
    public static readonly int[] LatinExtended = Latin
        .Concat(Enumerable.Range(0xA0, 0xE0).Except(RareLatin))
        .Concat(new[] { 0x218, 0x219, 0x21A, 0x21B, 0x2022, 0x20AC })   // Romanian's Ș ș Ț ț, bullet, euro
        .Distinct().ToArray();

    // Not in LatinExtended: the currency sign, the soft hyphen, Esperanto's circumflexed consonants, breved
    // vowels, Greenlandic's kra, Catalan's old L-dot, n-apostrophe, the cedilla T, Sami's barred T, and long s.
    private static int[] RareLatin => new[]
    {
        0xA4, 0xAD, 0x108, 0x109, 0x114, 0x115, 0x11C, 0x11D, 0x124, 0x125, 0x12C, 0x12D, 0x134, 0x135, 0x138,
        0x13F, 0x140, 0x149, 0x14E, 0x14F, 0x15C, 0x15D, 0x162, 0x163, 0x166, 0x167, 0x17F,
    };

    private readonly byte[] _ttf;
    private readonly int[] _codepoints;
    private readonly float _lineEm;
    private readonly Dictionary<int, Font> _sizes = new();

    /// <param name="ttf">The font file.</param>
    /// <param name="codepoints">The characters to rasterize; others draw as raylib's fallback glyph.</param>
    public Typeface(byte[] ttf, int[] codepoints)
    {
        _ttf = ttf;
        _codepoints = codepoints;
        _lineEm = LineEm(ttf);
    }

    /// <summary>A font file embedded in <paramref name="assembly"/>, found by the end of its resource name.</summary>
    public static Typeface Embedded(Assembly assembly, string fileName, int[] codepoints)
    {
        string name = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(fileName, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"Embedded font {fileName} missing");
        using var s = assembly.GetManifestResourceStream(name)!;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return new Typeface(ms.ToArray(), codepoints);
    }

    /// <summary>The face at <paramref name="px"/> pixels to the em, rasterized on first use.</summary>
    public Font At(int px)
    {
        if (_sizes.TryGetValue(px, out var f)) return f;
        return _sizes[px] = LoadCrisp(_ttf, (int)MathF.Round(px * _lineEm), _codepoints);
    }

    /// <summary>A font's ascent-to-descent height in ems, from its hhea and head tables.</summary>
    private static float LineEm(byte[] ttf)
    {
        int U16(int at) => (ttf[at] << 8) | ttf[at + 1];
        int head = 0, hhea = 0;
        for (int i = 0, n = U16(4); i < n; i++)
        {
            int rec = 12 + 16 * i;
            int off = (ttf[rec + 8] << 24) | (ttf[rec + 9] << 16) | (ttf[rec + 10] << 8) | ttf[rec + 11];
            string tag = System.Text.Encoding.ASCII.GetString(ttf, rec, 4);
            if (tag == "head") head = off;
            else if (tag == "hhea") hhea = off;
        }
        if (head == 0 || hhea == 0) return 1f;
        return ((short)U16(hhea + 4) - (short)U16(hhea + 6)) / (float)U16(head + 18);
    }

    // Glyph coverage to alpha. stb_truetype does not hint, so at small sizes most stems straddle two
    // pixels at half coverage; lifting the mid-tones (as browsers' text contrast does) keeps strokes solid,
    // while empty and full pixels stay as they are. 0.8 firms up regular text without making it look bold.
    private const float TextGamma = 0.8f;
    private static readonly byte[] Contrast = Enumerable.Range(0, 256)
        .Select(i => (byte)MathF.Round(255f * MathF.Pow(i / 255f, TextGamma))).ToArray();

    /// <summary>LoadFontFromMemory's steps, with <see cref="Contrast"/> applied before the atlas is built.</summary>
    private static unsafe Font LoadCrisp(byte[] ttf, int size, int[] codepoints)
    {
        var font = new Font { BaseSize = size, GlyphPadding = 4 };
        int count = codepoints.Length;
        fixed (byte* data = ttf)
        fixed (int* cps = codepoints)
            font.Glyphs = LoadFontData(data, ttf.Length, size, cps, codepoints.Length, FontType.Default, &count);
        if (font.Glyphs == null) return GetFontDefault();
        font.GlyphCount = count;
        for (int i = 0; i < count; i++)
        {
            var img = font.Glyphs[i].Image;
            var p = (byte*)img.Data;
            if (p == null) continue;
            for (int k = 0, n = img.Width * img.Height; k < n; k++) p[k] = Contrast[p[k]];
        }
        Rectangle* recs;
        Image atlas = GenImageFontAtlas(font.Glyphs, &recs, count, size, font.GlyphPadding, 0);
        font.Recs = recs;
        font.Texture = LoadTextureFromImage(atlas);
        UnloadImage(atlas);
        SetTextureFilter(font.Texture, TextureFilter.Bilinear);
        return font;
    }
}
