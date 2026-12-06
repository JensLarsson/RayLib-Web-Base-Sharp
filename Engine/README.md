# Engine

Runs a [Raylib-cs](https://github.com/raylib-cs/raylib-cs) game in a desktop window, in the browser
(WebAssembly, no Blazor), and in Android and iOS apps that show the browser build, from one code base. It
draws what most games need on top of raylib: crisp text, shapes, colours, easing curves, textures shown
smaller without blurring, dashed lines, and text fields that work with phones' keyboards. It knows nothing
about the game it runs: copy this folder into a new project to get the same setup.

Everything is in one namespace, `Engine`; the folders are only for finding things.

## Use it in a game

1. Copy `Engine/` into the game's project folder and import it from the `.csproj`. The import brings in
   Raylib-cs 8.1.0, the global usings (`Raylib_cs`, `static Raylib_cs.Raylib`, `System.Numerics`) and
   the web build settings:

   ```xml
   <Import Project="Engine/Engine.props" />

   <ItemGroup Condition="'$(RuntimeIdentifier)' == 'browser-wasm'">
     <WasmExtraFilesToDeploy Include="Web/index.html" TargetPath="index.html" />
   </ItemGroup>
   ```

2. Implement `IGame`: `Frame(dt)` updates and draws one frame (the engine begins drawing before it
   and ends it after), `OpenLink(link)` gets the `#link` the page was opened at, and `Back()`, which a
   game may leave out, gets Android's back button: true if the game went back a step. The window is
   already open when the game is created, so load textures, fonts and shaders in the constructor.

3. Start it from `Main`:

   ```csharp
   var window = new HostOptions("My Game", 1280, 800);
   #if BROWSER
       WebHost.Start(window, (pointer, storage, keyboard) => new MyGame(pointer, storage, keyboard));
   #else
       var (pointer, storage, keyboard) = DesktopHost.Open(window, args);
       var game = new MyGame(pointer, storage, keyboard);
       DesktopHost.Run(game);
       game.Dispose();
       DesktopHost.Close();
   #endif
   ```

   The host hands the game its pointer input, its storage, and the keyboard for text fields
   (`ITextInput`); a game without text fields can leave the keyboard alone. A game that opens web pages
   (`ILinks`) makes `DesktopLinks` or `BrowserLinks` itself, under the same `#if BROWSER`. So does one
   with haptics (`BrowserHaptics` or `NoHaptics`) or ads (`BrowserAds` or `NoAds`): the browser's ask the
   phone apps, and do nothing on a plain web page.

4. Give the web build a page, `Web/index.html`, with a `<canvas id="canvas">` and an element with
   `id="status"` (shown while loading and if a frame throws), that loads `./main.js` as a module under
   the build's id: `main.js?v=` plus the text of `version.txt`, fetched with `cache: 'no-cache'`. The
   build writes that file; without the id, a visitor returning soon after a deploy can get the old
   build's cached scripts with the new build's `.wasm` files, and .NET refuses to start. The
   canvas needs `touch-action: none` so touch draws instead of scrolling, and a `canvas.fill` rule that
   stretches it over the window (`main.js` adds the class once raylib is running). RayLib-Web-Base's
   `Web/index.html` is a working example.

5. For the phone apps, copy RayLib-Web-Base's `Android/` and `iOS/` folders next to `Engine/`, and set
   what is the game's own (its name, id, colours and ads) in `Android/game.properties` and
   `iOS/Game.xcconfig`. Each app makes the web build itself and carries it inside; the app around it is
   the engine's (`Platform/Android`, `Platform/iOS`). RayLib-Web-Base's README says how to build them.

## Build

```powershell
dotnet run                                   # desktop
dotnet run -- --size 390x844                 # desktop, at a phone's size
dotnet run -- --density 2                    # desktop, drawn as on a screen with 2 pixels per unit
dotnet run -- --insets 59,0,34,0             # desktop, with a phone's bars over its edges (top,right,bottom,left)
dotnet publish -r browser-wasm -c Release    # web, needs: dotnet workload install wasm-tools
dotnet publish -r browser-wasm -c Release -p:SmallDownload=true   # web, the build that goes online
cd Android; ./gradlew installDebug           # the Android app, on the phone or emulator connected
```

The iOS app is built in Xcode on a Mac, from `iOS/Game.xcodeproj`.

The web build lands in `bin/Release/net10.0/browser-wasm/AppBundle` and has to be served over HTTP, not
opened from `file://`, with JavaScript and WebAssembly MIME types; RayLib-Web-Base's `serve-web.py`
does that.

The build that goes online adds `-p:SmallDownload=true`: it strips the native module's debug info and
optimises its code, which more than halves a first visit (`Engine.props` explains it). Builds on your own
machine keep the debug info, so a crash in native code names its function.

## What is in here

```
Engine.props            Raylib-cs, the web build settings; each build compiles only its own host
BannedSymbols.txt       the raylib calls that work in pixels, which the build rejects in game code
Platform/               running the game:
  IGame.cs                what a game provides: Frame, OpenLink, Back
  HostOptions.cs          window title (also the desktop data folder's name), size, frame rate, cursor
  IPointerSource.cs       pointer samples for drawing, the cursor for controls and for drawing one
  IStorage.cs             short text values by key; MemoryStorage.cs keeps them for one run (tests)
  ITextInput.cs           typing for text fields: keys, input methods, the clipboard, a phone's keyboard
  ILinks.cs               opening a web address outside the game
  IHaptics.cs             the phone's haptics: a tap, a tick, an impact with a strength, success, a warning,
                          a failure; NoHaptics where there are none
  IAds.cs                 a banner, rewarded ads, the player's choices about ads; NoAds where there are none
  FrameSynchronizationContext.cs   where async code resumes: on the game's thread, at the next frame
  Desktop/                DesktopHost (window, loop, --size, --insets), DesktopPointer (mouse + pen samples),
                          WindowsInk (pen pressure and tilt from WM_POINTER), FileStorage (a file per key),
                          DesktopTextInput (raylib's keys and the system clipboard), DesktopLinks (the
                          default browser), DesktopAudioGate (sound from the start)
  Browser/                WebHost ([JSExport] frame, resize, safe area, pointer, link and back calls),
                          BrowserPointer, main.js (the page side), BrowserTextInput and textinput.js (an
                          invisible input element on the page for each text field), app.js (the phone apps'
                          channel, and what a browser does without them), BrowserStorage (localStorage, or
                          the app's), BrowserLinks (a new tab, or the phone's browser), BrowserAudioGate
                          (sound once the page has been tapped), BrowserHaptics and BrowserAds (the apps'),
                          NativeApp (a game's own messages to the apps)
  Android/                the Android app around the web build: GameActivity (the web view, edge to edge;
                          storage, insets, keyboard, back, pausing), Bridge (the channel to app.js), WebFiles
                          (the build, served from the app), Haptics; ads/ and noads/ (Ads, with Google's
                          AdMob or without)
  iOS/                    the same for iOS: GameViewController, Bridge, WebFiles, Haptics, Ads (AdMob when
                          Google's packages are added, none without)
TextFields/             text fields, of one line or of a paragraph wrapped over several:
  TextEditor.cs           the text and the selection, edits by character and by word, undo; no drawing
  TextField.cs            the field: caret and selection by pointer, its menu, scrolling, drawing
  TextFieldOptions.cs     what a field holds (plain text, email, password, number...) and how it looks
  TextFieldGroup.cs       Tab, Shift+Tab and Enter between the fields of a form
Graphics/               drawing:
  Screen.cs               the screen's size, its density, and the dp versions of raylib's pixel calls
  Typeface.cs, Text.cs    TrueType text sized as CSS sizes it, crisp at small sizes, wrapped and balanced
  Shapes.cs               rounded rectangles, soft shadows, rotated rectangles, triangles, smooth circles and arcs
  Colors.cs               alpha, lighter, darker, and the opaque colour of a translucent one over a ground
  AreaFilter.cs           shows a texture smaller than its pixels without blurring it; builds mipmaps
  Dashes.cs               dashed lines, arcs, ellipses and curves
Controls.cs             immediate-mode controls: fire on release, only if the press began on them;
                          Covered keeps them still under an open menu; Drag for sliders; no hover after a
                          finger lifts
Easing.cs               easing curves, and CSS cubic-bezier
Cue.cs                  a moment in an animation, fired once as its clock passes a mark
Geometry.cs             projection onto a line, distance to a segment, where two lines cross
JsonText.cs             JSON written by hand: a string quoted, objects and arrays put together; keeps .NET's JSON
                          library out of the browser's download (the text fields' attributes use it)
Audio.cs                the audio device and its clips: sounds decoded from a file's bytes when loaded (one, or a
                          strip of equal parts cut into many), played with a volume and a pitch, on several voices
                          where one may sound over itself, now or put off until a moment later; and loops, streamed
                          sounds that go round at a volume set frame by frame
```

## Good to know

- **Coordinates** are plain numbers that keep their physical size on every screen, like CSS pixels:
  a 44-tall button is as tall on a phone as on a desktop. The screen is `Screen.Width` by
  `Screen.Height` of them (about 390 wide on a phone, 1280 on a laptop). Underneath, the engine renders
  at the display's full resolution (the desktop's DPI scale, the browser's `devicePixelRatio` capped at
  3) and scales once per frame in the projection, so raylib's own draw calls take the same numbers and
  it costs nothing per pixel. Inside `BeginTextureMode` the texture's own pixels are the units, as in raylib.
- **Pixel calls**: a few raylib calls work in pixels whatever the projection says (screen size, mouse,
  scissor, `EndTextureMode`, `BeginDrawing`). Using one in game code is a build error that names the
  replacement in `Screen`. `Screen.Density` (pixels per unit) is there for work that is really about
  pixels, such as a shader that antialiases in pixel widths.
- **Text** sizes are to the em, as CSS font-size. Each size is rasterized at the display's pixel size
  once, on first use, and glyphs land on whole pixels, so text is crisp at any density.
  `Typeface.Embedded` reads a font file embedded in the game's assembly.
- **Pointer input**: drawing reads every sample with `Collect`. A pen sends many per frame, with
  pressure (0 to 1) and tilt. Mouse and touch get a stand-in pressure while pressed. Controls read
  `Cursor` once per frame: hand it to `Controls.BeginFrame`, with `HasCursor`, so a control a finger
  has lifted from doesn't stay hovered. A tap shorter than a frame stays down for one frame, so the
  controls see it. A game that draws its own cursor sets `HostOptions.HideCursor` and draws it at
  `Cursor` while `HasCursor`: while a pen or mouse is over the window, hovering or pressed. Touch has
  no cursor.
- **The safe area**: on a phone the game fills the screen, and the status bar, the camera, the gesture
  bar and a banner cover its edges. `Screen.Insets` says how far, and `Screen.SafeArea` is the rest:
  lay controls and text out in it, and let the background fill the screen. A plain web page gets the
  browser's `env(safe-area-inset-*)`; the desktop has none, unless `--insets` (or `DesktopHost.SetInsets`
  in a test) makes some, and shades them.
- **The phone apps** run the browser build in the phone's web view. `app.js` is their channel on the
  page's side: storage, links, haptics and ads go to the app through it, and the insets, the
  keyboard's height, pausing and Android's back button come from it. A game's own native feature is a
  message kind: `NativeApp.Post(kind, json)`, or `await NativeApp.Request(kind, json)` for an answer,
  handled in the app with `bridge.handle(kind)`. Each message is JSON, `{ kind, id, data }`.
- **Pens**: Windows Ink on the desktop, Pointer Events in the browser. macOS and Linux desktops get
  the mouse only.
- **Arguments**: `Main` gets the command line on the desktop and, in the browser, the page address's
  query as the same arguments (`?demo&density=2` is `--demo --density 2`), so a game's switches work
  alike on both.
- **Frames** in the browser come from `requestAnimationFrame`, because a blocking loop would freeze
  the page. The desktop keeps in step with the display (vsync) and caps the frame rate at
  `HostOptions.TargetFps`; `DesktopHost.SetFrameCap` turns vsync off and sets another cap, or none, for tests.
- **Async**: after an `await` (a web request, say), game code carries on on the game's thread, at the
  start of the next frame, before the game's own: both hosts install a `FrameSynchronizationContext` and
  run it every frame. So nothing changes the game's state halfway through a frame, on either platform.
  Start the work from the game, keep the task, and check `IsCompleted` each frame; never block on
  `.Result` or `.Wait()` before it has finished, which on the game's thread would wait for ever.
- **Shaders**: the browser has WebGL 1 (GLSL ES 1.00, `#version 100`), the desktop OpenGL 3.3
  (`#version 330`). The `BROWSER` symbol is defined in web builds to pick one. WebGL 1 mipmaps only
  power-of-two textures.
- **Sound**: `new Audio()` opens the device (quietly staying silent without one); `Load(".ogg", bytes, voices)`
  decodes a file's bytes (WAV, OGG or MP3, embedded in the game like its fonts) into a `Clip`, which plays with
  `Play(volume, pitch)` at once, or in a moment with `Later(seconds, clip, ...)`; `LoadLoop` opens a streamed
  loop whose `Set(volume, pitch)` is called frame by frame. Call `Update(dt)` once per frame for both. Load every
  clip as the game starts, so none is decoded when first wanted. In the browser nothing can sound before the
  page's first tap: raylib's audio resumes on it by itself, and a play asked before it is dropped, not queued, so
  what happened earlier does not all sound at once on the tap (`Audio.Unlocked`).
- **Speed**: .NET in the browser is interpreted, so tight C# loops run about 25 times slower than on
  the desktop. Time start-up work in the browser too.
- **Text fields**: `new TextField(keyboard, look, options)`, given the keyboard the host handed the
  game. Each frame `Update(bounds)` places the field and reads input; the game then draws the field's
  box and calls `Draw()` for what is inside: the text or placeholder, the selection, the caret, and the
  Cut, Copy, Paste menu a long press opens. Ask fields in the same order every frame, as other controls
  are asked. The editing is the engine's on every platform: click, drag, double click for a word,
  triple click for all, Shift+click, the usual keys and shortcuts, undo, and dots for a password. On the
  desktop, typing comes from raylib. In the browser each field has a real input element on the page,
  invisible and laid over it: a phone opens its keyboard only for one, and input methods (accents,
  Japanese, a phone's autocorrect), autofill, password managers and the clipboard only work in one. The
  page keeps the keys typed into it away from raylib.
- **Typing and shortcuts**: while `keyboard.HasFocus`, a field has the keys, so the game leaves its own
  key shortcuts alone. `keyboard.KeyboardInset` is how much of the screen a phone's keyboard covers:
  move the field being typed into above it. A field's font needs every character people type;
  `Typeface.LatinExtended` covers Europe's languages. Fields run left to right: raylib draws glyph by
  glyph, so scripts that need shaping (Arabic, the Indian scripts) don't show right. A field is one line,
  scrolling sideways; one with `Wrap` set wraps its text as a paragraph over as many lines as its box is tall (`HeightFor(lines)`
  says how tall) and scrolls down through more; Up and Down go a line at a time on the desktop. It holds
  no line breaks: Enter still submits.
