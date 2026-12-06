#pragma warning disable RS0030   // this is where the banned pixel-space raylib calls are wrapped

namespace Engine;

/// <summary>
/// The screen, in the units games draw in: density-independent pixels (dp), lengths written for a
/// standard-density screen, like CSS pixels. A 44-tall button is the same physical size on a desktop, a
/// 4K monitor and a phone. The engine renders at the display's full resolution and turns dp into pixels
/// in the projection, once per frame, so everything a game sees is in dp: the screen size, the pointer,
/// and every draw call, raylib's own included. Text is still rasterized at the device's pixel size (see
/// <see cref="Text"/>), so it stays crisp.
/// <para>
/// A few raylib calls work in pixels whatever the projection says. The build rejects them in game code
/// (Engine/BannedSymbols.txt) and points to the replacements here.
/// </para>
/// </summary>
public static class Screen
{
    /// <summary>The screen's width in dp: about 390 on a phone, 1280 on a laptop.</summary>
    public static float Width => GetScreenWidth() / Density;

    /// <summary>The screen's height in dp.</summary>
    public static float Height => GetScreenHeight() / Density;

    /// <summary>
    /// Device pixels per dp: the desktop's DPI scale, or the browser's devicePixelRatio. Games rarely need
    /// it; it is for work that really is about pixels, such as a shader that antialiases in pixel widths.
    /// </summary>
    public static float Density { get; internal set; } = 1f;

    /// <summary>
    /// How far in from each edge of the screen something covers it, in dp. On a phone that is the status bar, the
    /// notch or camera hole, the home indicator or navigation buttons, and in the apps a banner ad while one shows.
    /// Draw the background right out to the edges, under them, but keep what the player reads or presses inside
    /// <see cref="SafeArea"/>. Nothing covers a desktop window, unless --insets makes it look like a phone's screen.
    /// </summary>
    public static Insets Insets { get; internal set; }

    /// <summary>The screen less its <see cref="Insets"/>: where controls and text go.</summary>
    public static Rectangle SafeArea => new(Insets.Left, Insets.Top,
        MathF.Max(0, Width - Insets.Left - Insets.Right), MathF.Max(0, Height - Insets.Top - Insets.Bottom));

    /// <summary>
    /// Ends drawing into a render texture. raylib's EndTextureMode goes back to drawing in pixels; this
    /// one goes back to dp. Inside BeginTextureMode the texture's own pixels are the units, as in raylib.
    /// </summary>
    public static void EndTextureMode()
    {
        Raylib.EndTextureMode();
        Project();
    }

    /// <summary>
    /// Draws only inside <paramref name="r"/> (in dp) until EndScissorMode, rounded out to whole pixels.
    /// raylib's BeginScissorMode takes pixels. For the screen only, not inside a render texture.
    /// </summary>
    public static void BeginScissorMode(Rectangle r)
    {
        float d = Density;
        int x0 = (int)MathF.Floor(r.X * d), y0 = (int)MathF.Floor(r.Y * d);
        int x1 = (int)MathF.Ceiling((r.X + r.Width) * d), y1 = (int)MathF.Ceiling((r.Y + r.Height) * d);
        Raylib.BeginScissorMode(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>
    /// One frame of <paramref name="game"/>, drawn in dp, then the host's <paramref name="overlay"/>, if it has one,
    /// over it. The hosts call this; so can tests.
    /// </summary>
    internal static void Frame(IGame game, float dt, Action? overlay = null)
    {
        BeginDrawing();
        Project();
        game.Frame(dt);
        overlay?.Invoke();
#if BROWSER
        KeepCanvasOpaque();
#endif
        EndDrawing();
    }

    // OpenGL blend factors and equation.
    private const int GlZero = 0, GlOne = 1, GlFuncAdd = 0x8006;

    /// <summary>
    /// raylib's alpha blending scales the framebuffer's alpha too, so every translucent draw (a shadow, a
    /// tint) leaves its pixels a little see-through. A desktop window ignores that; a browser canvas is
    /// composited over the page, which then shows through, lightening shadows. One last quad over the
    /// screen that keeps the colour and sets the alpha to 1 makes the canvas opaque, as the desktop window is.
    /// </summary>
    private static void KeepCanvasOpaque()
    {
        Rlgl.SetBlendFactorsSeparate(GlZero, GlOne, GlOne, GlZero, GlFuncAdd, GlFuncAdd);
        BeginBlendMode(BlendMode.CustomSeparate);
        DrawRectangleRec(new Rectangle(-1, -1, Width + 2, Height + 2), Color.Black);
        EndBlendMode();
    }

    /// <summary>Makes the projection map dp to the screen's pixels. raylib's own is in pixels.</summary>
    private static void Project()
    {
        Rlgl.DrawRenderBatchActive();   // what is already queued was meant for the projection it was drawn in
        Rlgl.MatrixMode(MatrixMode.Projection);
        Rlgl.LoadIdentity();
        Rlgl.Ortho(0, Width, Height, 0, 0, 1);
        Rlgl.MatrixMode(MatrixMode.ModelView);
    }
}

/// <summary>How far in from each edge of the screen something covers it, in dp (<see cref="Screen.Insets"/>).</summary>
public readonly record struct Insets(float Top, float Right, float Bottom, float Left);
