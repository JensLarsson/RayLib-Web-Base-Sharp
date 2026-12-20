# RayLib Web Base

A starting point for a [Raylib-cs](https://github.com/raylib-cs/raylib-cs) game that runs in a desktop window, in
the browser (WebAssembly, no Blazor), and as an Android and an iOS app, from one code base. `Engine/` runs the game on
every platform and draws what most games need: crisp text, shapes, colours, buttons, text fields that work with
phones' keyboards, and sound (see `Engine/README.md`). The phone apps show the web build, and add what a web page
can't do: haptics, the room round a phone's camera and bars, Android's back button, and storage kept by the app.

Around it is a small sample game, all of it in `Scenes/`. The title screen has a Play button. In a round, a ball drops
in and bounces, and Throw throws it back up. The throws are counted and kept between runs. On a phone, a throw and a
landing can be felt.

## Run it

Requirements: the .NET 10 SDK. For the web build, also run `dotnet workload install wasm-tools` once.

```powershell
dotnet run                                   # desktop
dotnet run -- --size 390x844                 # desktop, at a phone's size
dotnet run -- --density 3                    # desktop, drawn as on a phone's dense screen
dotnet run -- --fresh                        # a run that saves nothing (?fresh in the browser)
dotnet run -- --mute                         # no sound (?mute in the browser)
dotnet run -- --insets 59,0,34,0             # desktop, with the edges a phone's bars cover shaded
dotnet publish -r browser-wasm -c Release    # web build -> bin/Release/net10.0/browser-wasm/AppBundle
dotnet publish -r browser-wasm -c Release -p:SmallDownload=true   # the web build to put online
python serve-web.py                          # serves the web build at http://localhost:8080
cd Android; ./gradlew installDebug           # the Android app, on the phone or emulator connected
```

The iOS app is built in Xcode on a Mac, from `iOS/Game.xcodeproj`. [The phone apps](#the-phone-apps) says what each
app needs.

## How it is put together

```
Program.cs        opens the window, gets the platform's services, and makes the Game
Game.cs           what every scene can use, and the scene showing, updated and drawn once per frame
IScene.cs         what a scene is: Update, Draw, and Back for Android's back button
Scenes/           the sample: TitleScene and PlayScene
```

A scene is one screen of the game. It is given the `Game`, and each frame the game calls its `Update(dt)`, which
reads input and changes the scene's state, then its `Draw()`, which shows that state. A scene moves on to another with
`game.Show(new PlayScene(game))`. A new scene starts afresh, so there is nothing to reset.

What a scene can use from the game:

| `game.`                        | what it is                                                                     |
| ------------------------------ | ------------------------------------------------------------------------------ |
| `Show(scene)`                  | shows another scene, from the next frame on                                    |
| `Font`                         | the font in `Assets/Fonts`, for `Text.Draw`, `Text.DrawCentred` and buttons    |
| `PlaySound(file, volume, pitch)` | plays a sound from `Assets/Sounds`                                           |
| `Storage`                      | what is kept between runs: `Read(key)` and `Write(key, value)`, short text     |
| `Haptics`                      | what is felt on a phone: `Play(Haptic.Tap)`                                    |
| `Keyboard`                     | the platform's typing, for text fields                                         |
| `PointerSamples`               | every pen, mouse and touch sample since the last frame, for drawing or dragging |

Everything else comes from `Engine` and from raylib itself (`DrawCircleV`, `IsKeyPressed` and the rest).

## Start your game

### 1. Make it yours

1. Make your copy: a new repository from this one on GitHub (**Use this template**), or a copy of this folder.
2. Name it: `python rename.py "Comet Catcher"`. It sets the window title in `Program.cs`, which also names the folder
   the desktop build saves into (`%AppData%\<title>`), and the page's `<title>`. It sets `RootNamespace` and the
   namespace of every `.cs` file outside `Engine/`, and renames the `.csproj` to match. It names the phone apps, and
   makes the last part of their ids the namespace's (`com.example.cometcatcher`). Run it again to rename again.
3. In `Web/index.html`, set `theme-color` and the two background colours. Make them your game's background colour,
   so nothing flashes while the page loads. The apps have it too: `background` in `Android/game.properties`, and
   `Background` in `iOS/Game/Assets.xcassets`.
4. For another font, put its `.ttf` in `Assets/Fonts`, where the `.csproj` picks it up, and name it in `Game.Font`.

### 2. Clear out the sample

1. Delete `Scenes/`. If you don't want the sample's sounds, delete `tap.wav`, `throw.wav`, `bounce.wav` and `make.py`
   from `Assets/Sounds` too.
2. Write your first scene. A file anywhere in the project will do; `Scenes/` is a good place:

   ```csharp
   using Engine;

   namespace RayLibWebBase;

   public sealed class MyScene(Game game) : IScene
   {
       private readonly Button _hello = new(new ButtonLook(game.Font, 18, Color.Black, Color.Gold));

       public void Update(float dt)
       {
           var safe = Screen.SafeArea;
           if (_hello.Update(new Rectangle(safe.X + 24, safe.Y + 24, 160, 52)))
               Console.WriteLine("Hello");
       }

       public void Draw()
       {
           ClearBackground(new Color(29, 32, 38, 255));
           _hello.Draw("Hello");
       }
   }
   ```

3. In `Game`'s constructor, point the line `_scene = new TitleScene(this);` at it: `_scene = new MyScene(this);`.

## How to...

- **Buttons**: `new Button(new ButtonLook(game.Font, size, labelColour, faceColour))`, made once, as a field. In
  `Update`, place it with `button.Update(bounds)`, which is true on the frame it is pressed. In `Draw`, draw it with
  `button.Draw("Label")`. A face of `Color.Blank` shows only the label until the pointer is on it; `{ Shadow = true }`
  stands it on a soft shadow. Ask the buttons in the same order every frame.
- **Text**: `Text.DrawCentred(game.Font, size, text, x, y, colour)`, or `Text.Draw` from the left. Sizes are to the
  em, as CSS's are. `Text.Width` measures, and `Text.Paragraph` wraps.
- **Keep something between runs**: `game.Storage.Write("best", best.ToString())`, and read it back with
  `game.Storage.Read("best")`, which is null on a first run. On the desktop each key is a file in
  `%AppData%\<title>`. In the browser it is localStorage, and in the phone apps the app's own storage. With `--fresh`
  it is memory, gone when the run ends.
- **Sounds**: put the file in `Assets/Sounds`, as WAV, OGG or MP3, and play it with `game.PlaySound("coin.wav")`.
  Volume and pitch are optional (`game.PlaySound("bounce.wav", 0.5f, pitch: 1.2f)`). Every sound is decoded when the
  game starts, so none stalls the frame it is first played in. In the browser nothing sounds until the page's first
  tap: the engine handles this, and drops any sound asked for before then. `Assets/Sounds/make.py` shows how the
  sample's sounds are made, if you'd rather make yours in code.
- **Haptics**: `game.Haptics.Play(Haptic.Tap)`, or `Impact` with a strength for a landing. They are the phone's own,
  and follow its settings. A web page and the desktop feel nothing.
- **Android's back button**: give the scene a `public bool Back()` that goes back a step and returns true. A scene
  without one sends the app to the background, as Android apps do on their first screen.
- **Text fields**: `new TextField(game.Keyboard, look, new TextFieldOptions { ... })`, made once, as a field. Each
  frame, place it in `Update` with `field.Update(bounds)`. In `Draw`, draw its box, then `field.Draw()`, last, so its
  menu opens over everything else. While `game.Keyboard.HasFocus`, a field has the keys, so leave the game's own key
  shortcuts alone. `Engine/README.md` has the rest.
- **Drawing with a pen or a finger**: read `game.PointerSamples` in `Update`. A pen sends many samples a frame, each
  with its pressure and tilt.
- **Something from outside the game**, such as a server's high scores: make it in `Program.Main`, pass it into
  `Game`'s constructor, and give `Game` a property for it, as it has `Storage`. A platform-specific one gets a desktop
  and a browser version, chosen under `#if BROWSER`, as `Main` chooses the haptics.
- **Work that takes a while**: start it from `Update`, keep the `Task`, and check `IsCompleted` on later frames. Code
  after an `await` carries on on the game's thread at the start of the next frame, so it never changes state halfway
  through a frame. Never call `.Result` or `.Wait()` on an unfinished task, as the game would wait forever.
- **Switches**: `Main` gets the command line on the desktop. In the browser it gets the page address's query as the
  same arguments (`?fresh&mute` is `--fresh --mute`), so a switch works the same on both.
- **Links into the game**: `Game.OpenLink` gets the part of the page's address after the `#`. The sample does nothing
  with it.

Two things to keep in mind as the game grows:

- **Sizes are plain numbers.** A 52-tall button is as tall on a phone as on a 4K screen. The engine draws at each
  screen's density, and `Screen.Width` and `Screen.Height` give the screen's size in the same numbers.
- **Keep to the safe area.** On a phone the game fills the whole screen, under the status bar, the camera and the
  gesture bar. `Screen.SafeArea` is the part nothing covers: keep controls and text inside it, as both sample scenes
  do, and let the background fill the screen. `--insets 59,0,34,0` shades the window's edges as an iPhone's are
  covered.

## Run it in a browser

Run `dotnet publish -r browser-wasm -c Release`, then `python serve-web.py`, and open http://localhost:8080. The
page must be served over HTTP, not opened as a file. `serve-web.py` sends the types browsers need and turns caching
off, so a fresh publish shows up when you reload. The finished site is the `bin/Release/net10.0/browser-wasm/AppBundle`
folder: plain static files that any web server can serve.

For the build you put online, add `-p:SmallDownload=true`. It strips the debug info from the native module and
optimises its code, which more than halves what a first visit downloads (`Engine/Engine.props` explains it). Builds
on your own machine keep the debug info, so a crash in native code names its function. The **Web** workflow makes
this build on every push and puts it on GitHub Pages; the top of `.github/workflows/web.yml` says how to turn that on.

## The phone apps

The Android and iOS apps are the web build in the phone's own web view, inside a small app of the engine's
(`Engine/Platform/Android`, `Engine/Platform/iOS`). The page runs as it does online, but from files inside the app, so
it needs no network. Around it, the app does what a page can't:

- **Storage** is the app's own, kept for as long as the app is installed. The game uses `game.Storage` as before.
- **The safe area**: the bars and the camera come off `Screen.SafeArea`.
- **Haptics** play on the phone's haptic engine.
- **Back**: Android's back button or gesture asks the scene showing (`IScene.Back`).
- **Pausing**: in the background, the game's sound stops.
- **Links** open in the phone's browser, outside the app.
- **Your own**: a native feature the engine doesn't have, such as sign-in or purchases, is a message of the game's own.
  The game sends it with `NativeApp.Post(kind, json)`, or asks and waits with `await NativeApp.Request(kind, json)`.
  The app handles it in a subclass of `GameActivity` or `GameViewController`, with `bridge.handle(kind)`; the top of
  each says where the subclass goes.

**Android.** It needs the .NET SDK with `wasm-tools`, JDK 17 or newer, and the Android SDK. Android Studio brings
both, and opens the `Android` folder as it is. Set `ANDROID_HOME`, or `sdk.dir` in `Android/local.properties`, to
where the SDK is. The game's name, id, version and colours are in `Android/game.properties`; its icon is
`Android/src/main/res/drawable/ic_launcher_foreground.xml`.

```powershell
cd Android
./gradlew installDebug       # builds the web build and the app, and puts it on the phone or emulator connected
./gradlew bundleRelease      # the app for Google Play: build/outputs/bundle/release/Game-release.aab
```

A debug build's page can be inspected in Chrome on the computer, at `chrome://inspect`. For Google Play, make an upload
key, and say where it is in `Android/keystore.properties` (`storeFile`, `storePassword`, `keyAlias`, `keyPassword`).
That file stays out of git, and the release build is signed with the key.

**iOS.** It needs a Mac with Xcode 16 or newer, and the .NET SDK with `wasm-tools`. The game's name, id and version
are in `iOS/Game.xcconfig`; its icon is `iOS/Game/Assets.xcassets/AppIcon.appiconset/AppIcon.png`, 1024 pixels square
with no transparency. Open `iOS/Game.xcodeproj`, choose your team under the target's Signing & Capabilities (or put its
id in `DEVELOPMENT_TEAM`), and run. Xcode's "Web build" step runs `iOS/web.sh`, which puts the web build into the app.
A debug build's page can be inspected in Safari on the Mac: Develop, then the phone, then the page.

The **Apps** workflow builds both apps on every push. The iOS app is built on GitHub's Macs, so it is checked even
without a Mac of your own. The Android app is kept, ready to install.

## Good to know

- **.NET in the browser is interpreted.** Tight C# loops run about 25 times slower there than on the desktop, so time
  start-up work in the browser too.
- **Talking to a server**: .NET's `HttpClient` and `System.Text.Json` add about a third of a megabyte to a first
  visit, the libraries and the parts of .NET's base library they use. In the browser build, call the page's own
  `fetch` and `JSON.parse` through `[JSImport]` instead, chosen under `#if BROWSER`, and write what you send with
  `Engine/JsonText`. The desktop can keep `HttpClient`, and the trimmer drops what the browser build doesn't reach.
  The engine itself uses neither library.
- **Shaders**: the browser has WebGL 1 (`#version 100`), the desktop OpenGL 3.3 (`#version 330`). The `BROWSER`
  symbol is defined in web builds, so you can pick the right one.
- **Pixel calls are build errors.** The few raylib calls that work in pixels whatever the screen's density
  (`GetScreenWidth`, `GetMousePosition` and so on) don't compile in game code. The error names the replacement in
  `Screen`.
- **Leave `Engine/` alone** unless the change is one every game would want. If it is, keep it free of anything about
  your game. `Engine/README.md` explains the rest: text, shapes, input, pens, text fields, audio and async.

## What is in here

```
RayLib-Web-Base.csproj    the project: imports Engine/Engine.props, embeds the font and sounds, deploys the page
Program.cs                Main: opens the window and makes the Game, with the platform's services
Game.cs                   what every scene can use, and the frame: the scene showing, updated then drawn
IScene.cs                 what a scene is
Scenes/                   the sample: TitleScene (a greeting and Play) and PlayScene (the ball, Throw and Back)
Engine/                   the engine (see Engine/README.md)
Web/index.html            the browser page: the canvas, a loading line, main.js
Assets/Fonts/             Bricolage Grotesque Regular (SIL Open Font License)
Assets/Sounds/            the sample's tap, throw and bounce, and make.py, which makes them
serve-web.py              local server for the web build
global.json               picks the .NET 10 SDK, also where a newer one is installed
rename.py                 gives a copy the game's name: the titles, the namespace, the project file, the apps' names
Android/                  the Android app: game.properties (its name, id, colours), build.gradle.kts, the icon
iOS/                      the iOS app: Game.xcconfig (the same for iOS), Game.xcodeproj, App.swift, the icon, web.sh
.github/workflows/web.yml builds the web version on every push and puts it on GitHub Pages (and itch.io, if set up)
.github/workflows/apps.yml builds the Android and iOS apps on every push
```
