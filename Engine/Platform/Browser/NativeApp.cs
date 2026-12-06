using System.Runtime.InteropServices.JavaScript;

namespace Engine;

/// <summary>
/// The Android or iOS app the page runs in, if it runs in one: Android/ and iOS/ each wrap this same web build in a web
/// view, with a channel between the page and the app (app.js). The engine's own services already go through it:
/// storage, links, haptics, ads, the back button and the safe area. A game reaches it for a native feature of its
/// own: a message kind that the app's Bridge handles (in Kotlin and in Swift, see Engine/README.md), sent from here.
/// The browser build only; put the game's side of the feature behind an interface, as the engine's services are.
/// </summary>
public static partial class NativeApp
{
    private static string? _platform;

    /// <summary>"android" or "ios" in the apps; "web" in a browser.</summary>
    public static string Platform => _platform ??= PlatformName();

    /// <summary>The page runs in the Android or iOS app.</summary>
    public static bool Present => Platform != "web";

    /// <summary>Sends the app a message of <paramref name="kind"/>, with <paramref name="json"/> as its data; nothing comes back. Outside the app, nothing happens.</summary>
    public static void Post(string kind, string? json = null) => PostMessage(kind, json);

    /// <summary>
    /// Asks the app, and gives its answer as JSON: "null" when it had none, or outside the app. The code after an
    /// await carries on at the start of a frame, as all async code in the game does.
    /// </summary>
    public static Task<string> Request(string kind, string? json = null) => RequestAnswer(kind, json);

    [JSImport("platform", "app")]
    private static partial string PlatformName();

    [JSImport("post", "app")]
    private static partial void PostMessage(string kind, string? json);

    [JSImport("request", "app")]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    private static partial Task<string> RequestAnswer(string kind, string? json);
}
