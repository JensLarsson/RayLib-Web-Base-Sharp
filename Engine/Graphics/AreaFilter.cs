namespace Engine;

/// <summary>
/// Draws a texture smaller than its pixel size without blurring it, as image editors do when zoomed out:
/// each screen pixel averages a 3 x 3 grid of samples spread over the part of the texture it covers. The
/// GPU measures that footprint itself (dFdx/dFdy), and the -log2(3) bias reads each sample from the mip
/// level that fits a third of a pixel, so it works at any size without being told one. Plain trilinear
/// filtering visibly blurs ink shown at a third of its pixel size. Textures shown at less than a third of
/// their size need mipmaps (<see cref="BuildMipmaps"/>). If a browser cannot compile the shader, raylib
/// falls back to its default one.
/// </summary>
public static class AreaFilter
{
    private static Shader _shader;
    private static bool _loaded;

    /// <summary>Textures drawn until <see cref="End"/> go through the filter.</summary>
    public static void Begin()
    {
        if (!_loaded)
        {
            _shader = LoadShaderFromMemory(null, FragmentShader);
            _loaded = true;
        }
        BeginShaderMode(_shader);
    }

    public static void End() => EndShaderMode();

    /// <summary>
    /// Rebuilds a texture's mipmaps after drawing into it, so it shrinks smoothly. A power-of-two size is
    /// needed in the browser: WebGL 1 can only mipmap those. raylib logs every rebuild at Info level, and a
    /// texture drawn into every frame needs one per frame, so the log is quieted for the call and set back
    /// to Info, raylib's default level, afterwards.
    /// </summary>
    public static void BuildMipmaps(ref Texture2D texture)
    {
        Rlgl.DrawRenderBatchActive();
        SetTraceLogLevel(TraceLogLevel.Warning);
        GenTextureMipmaps(ref texture);
        SetTraceLogLevel(TraceLogLevel.Info);
    }

#if BROWSER
    // GLSL preprocessor lines are kept on one C# line: inside a disabled #if block the C# lexer would
    // otherwise read a line-leading "#ifdef" as a C# directive.
    private const string FragmentShader = "#version 100\n#extension GL_OES_standard_derivatives : enable\n#ifdef GL_FRAGMENT_PRECISION_HIGH\nprecision highp float;\n#else\nprecision mediump float;\n#endif\n" + @"varying vec2 fragTexCoord;
varying vec4 fragColor;
uniform sampler2D texture0;
uniform vec4 colDiffuse;
void main() {
    vec2 dx = dFdx(fragTexCoord) / 3.0, dy = dFdy(fragTexCoord) / 3.0;
    vec4 sum = vec4(0.0);
    for (int i = -1; i <= 1; i++)
        for (int j = -1; j <= 1; j++)
            sum += texture2D(texture0, fragTexCoord + float(i) * dx + float(j) * dy, -1.585);
    gl_FragColor = sum / 9.0 * colDiffuse * fragColor;
}";
#else
    private const string FragmentShader = @"#version 330
in vec2 fragTexCoord;
in vec4 fragColor;
uniform sampler2D texture0;
uniform vec4 colDiffuse;
out vec4 finalColor;
void main() {
    vec2 dx = dFdx(fragTexCoord) / 3.0, dy = dFdy(fragTexCoord) / 3.0;
    vec4 sum = vec4(0.0);
    for (int i = -1; i <= 1; i++)
        for (int j = -1; j <= 1; j++)
            sum += texture(texture0, fragTexCoord + float(i) * dx + float(j) * dy, -1.585);
    finalColor = sum / 9.0 * colDiffuse * fragColor;
}";
#endif
}
