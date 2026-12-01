# RayLib Web Base

A starting point for a [Raylib-cs](https://github.com/raylib-cs/raylib-cs) game that runs in a desktop window and in
the browser (WebAssembly, no Blazor) from one code base. `Engine/` runs the game on both platforms and draws what most
games need: crisp text, shapes, colours, text fields that work with phones' keyboards, and sound (see
`Engine/README.md`). Around it is a small sample game, built the way a real game on this engine is built. Sumimeki
is built the same way. Copy the folder, then grow the sample into your game.

The sample has a title screen that greets the player by the name typed into it. In a round, a ball drops in and
bounces, Throw throws it back up, and the button at the top right swaps it for another kind of ball. The throws
are counted and kept between runs.

## Run it

Requirements: the .NET 10 SDK. For the web build, also run `dotnet workload install wasm-tools` once.

```powershell
dotnet run                                   # desktop
dotnet run -- --size 390x844                 # desktop, at a phone's size
dotnet run -- --density 3                    # desktop, drawn as on a phone's dense screen
dotnet run -- --fresh                        # a first run that saves nothing (?fresh in the browser)
dotnet run -- --mute                         # no sound (?mute in the browser)
dotnet run -- --selftest                     # plays the game through and checks it; screenshots in shots/
dotnet publish -r browser-wasm -c Release    # web build -> bin/Release/net10.0/browser-wasm/AppBundle
dotnet publish -r browser-wasm -c Release -p:SmallDownload=true   # the web build to put online
python serve-web.py                          # serves the web build at http://localhost:8080
```

Open the page as `/#play` to start a round straight away.

## How it is put together

```
Program.Main         opens the window and gets the platform's services (pointer, storage, keyboard)
 └ Program.Compose   picks an implementation for each service, loads what was saved, makes the Game
    └ Game           runs the current scene once per frame: input, then Update, then Draw
       ├ TitleScene     the name field and Play
       └ PlayScene      the round: a Ball (rules only), the Stats, the sounds
```

The sample follows these rules. Keep them as the game grows:

1. **One place puts the game together.** `Program.Compose` makes every service and decides which implementation
   each one gets: real sounds or silence, the saved record or a blank one. Nothing else makes services or picks
   between them. A class gets what it needs in one of two ways. Long-lived services (storage, sounds, the saved
   stats) come into its constructor. What changes every frame (the time step, the pointer samples) comes into the
   method that uses it, as `FrameInput` comes into `Update`.
2. **Scenes keep Update apart from Draw.** `Update` reads input and changes the scene's state. `Draw` shows that
   state and changes nothing. A scene leaves through a callback it was given (`onPlay`, `onBack`), so no scene knows
   another scene, or `Game`.
3. **The rules know nothing of the screen.** `Ball`, `Stats` and `Player` are plain classes with no drawing and no
   screen sizes, so the self-test can check them without drawing anything.
4. **Only add an interface when there are two real implementations.** `ISounds` has `Sounds` and `NoSounds`.
   `IScene` has the two scenes. The engine's `IStorage` (a file, localStorage, or memory) works the same way. When
   there is only one implementation, pass the class itself.
5. **Kinds of things are data.** A kind is a record. It holds numbers for what differs by amount, and a function
   value for what differs in how it works. `BallKind` holds a `Motion`, and the kinds are static values in one class
   (`Balls`). There is no class per kind, no factory, and no `switch` over types. A `switch` is for a closed set of
   plain values, such as `Sounds.Of` turning each `Sfx` into its file.
6. **The look is in one place.** `Theme` holds the colours of the screens, the font, the text, the buttons and the
   text fields.
7. **Sizes are plain numbers.** A 52-tall button is as tall on a phone as on a 4K screen. The engine draws at each
   screen's density, and `Screen.Width` and `Screen.Height` give the screen's size in the same numbers.

## Build your game in it

### 1. Make it yours

1. Make your copy: a new repository from this one on GitHub (**Use this template**), or a copy of this folder.
2. Name it: `python rename.py "Comet Catcher"`. It sets the window title in `Program.cs`, which also names the folder
   the desktop build saves into (`%AppData%\<title>`), and the page's `<title>`. It sets `RootNamespace` and the
   namespace of every `.cs` file outside `Engine/`, and renames the `.csproj` to match. Run it again to rename again.
3. In `Web/index.html`, set `theme-color` and the two background colours. Make them the same colour as
   `Theme.Ground`, so nothing flashes while the page loads.
4. In `Theme.cs`, set your colours. For another font, put its `.ttf` in `Assets/Fonts`, where the `.csproj` picks it
   up, and name it in `Theme.Font`.
5. Run `dotnet run -- --selftest`. Every check should pass before you change anything else.

### 2. Write the rules, with no screen

Start with what the game *is*: its state and the steps that change it, as plain classes like `Ball`. Leave out any
drawing calls, `Screen` and input. Positions are plain numbers in the game's own space, and the scene decides where
that space lands on screen. If something must happen at a moment (a landing, a goal), return it from the step:
`Ball.Step` returns how hard the ball hit the floor, and the scene turns that into a sound. Check the rules in the
self-test's `BallChecks`, which needs no screen.

### 3. Add kinds of things as data

To add a ball, add one value to `Balls` and put it in `Balls.All`:

```csharp
public static readonly BallKind Bowling = new("Bowling ball", 24, new Color(60, 64, 80, 255), 900,
    (ball, dt) => Falling(ball, dt, gravity: 3000, keep: 0.1f));
```

Your game's own kinds work the same way: enemies, levels, cards, weapons. Write a record with the numbers, and a
delegate for any behaviour that differs between kinds. Then write a static class that holds the values, plus the
pure functions they share:

```csharp
public delegate Vector2 Steer(Vector2 at, Vector2 player, float dt);
public sealed record EnemyKind(string Name, float Speed, int Health, Steer Move);

public static class Enemies
{
    public static readonly EnemyKind Slime = new("Slime", 40, 1, (at, player, dt) => Chase(at, player, 40 * dt));
    public static readonly EnemyKind Bat = new("Bat", 90, 1, (at, player, dt) => Swoop(at, player, dt));
    ...
}
```

If every kind works the same way and only the numbers differ, leave out the function. It earns its place only when
the kinds really behave differently, as the beach ball's drifting does.

### 4. Add a scene

1. Make a class in `Scenes/` that implements `IScene`.
2. Its constructor takes what the scene needs, and an `Action` for each way out of it.
3. In `Update`, place each button with `Update(bounds)` and react when it returns true. Read input and change the
   scene's state.
4. In `Draw`, clear the screen, draw the state, and call each button's `Draw(label)`.

```csharp
public sealed class ResultsScene(Stats stats, ISounds sounds, Action onAgain) : IScene
{
    private readonly Button _again = new(Theme.Primary);

    public void Update(in FrameInput input)
    {
        if (_again.Update(new Rectangle(Screen.Width / 2 - 90, Screen.Height * 0.6f, 180, 52)))
        {
            sounds.Play(Sfx.Tap);
            onAgain();
        }
    }

    public void Draw()
    {
        ClearBackground(Theme.Ground);
        Theme.Text(stats.Summary, 28, Screen.Width / 2, Screen.Height * 0.35f, Theme.Ink);
        _again.Draw("Again");
    }
}
```

5. In `Game`, add a field for the scene and make it in the constructor, handing it the services and the callbacks
   (`_results = new ResultsScene(stats, sounds, onAgain: Play);`). Add a method that shows it
   (`private void ShowResults() => _scene = _results;`), and pass that method as the callback of the scene that
   leads to it.
6. If something must be reset each time the scene opens, give it a method for that and call it from the method that
   shows it, as `Play()` calls `_play.Start()`.

### 5. Keep something between runs

Copy the shape of `Stats`: a private constructor, a static `Load(IStorage)` that reads its values (with a default for
a first run), and a method for each change that saves at once. Values are short text under a key. Load it in
`Program.Compose`, pass it into `Game`'s constructor, and from there to the scenes that use it. On the desktop each
key is a file in `%AppData%\<title>`. In the browser it is localStorage. With `--fresh` it is memory, gone when the
run ends.

### 6. Add a sound

1. Put the file in `Assets/Sounds`, as WAV, OGG or MP3. The `.csproj` embeds every file there. `make.py` shows how
   the sample's sounds are made, if you'd rather make yours in code.
2. Add a value for it to `Sfx` in `Sounds.cs`.
3. Add a line for it to `Sounds.Of`: its file, its volume in the mix, and how many times it can sound over itself.
4. Play it from a scene with `_sounds.Play(Sfx.Coin)`. Volume and pitch are optional
   (`_sounds.Play(Sfx.Bounce, 0.5f, pitch: 1.2f)`).

All sounds are decoded when the game starts, so none stalls the frame it is first played in. In the browser nothing
sounds until the page's first tap. The engine handles this, and drops any sound asked for before then.

### 7. Add a service

When the game needs something from outside itself, such as a server's high scores, a clock or analytics, make it a
service:

1. Write an interface for what the game asks of it, in the game's own terms: `interface IScores { Task Submit(int
   throws); }`.
2. Write the real implementation (`HttpScores`, with an `HttpClient` that works on both platforms).
3. Write the second implementation, for runs without the real one: `NoScores` for the self-test and for offline play.
4. Make both in `Program.Compose`, and choose between them there by the run's switches. Pass the chosen one into
   `Game`'s constructor, and from there to the scenes that use it.

A platform-specific service gets a desktop and a browser implementation, chosen under `#if BROWSER`. The engine's
`ILinks` works this way: make `DesktopLinks` or `BrowserLinks` in `Main`, and pass it on like any other service.

For work that takes a while, start it from `Update`, keep the `Task`, and check `IsCompleted` on later frames. Code
after an `await` carries on on the game's thread at the start of the next frame, so it never changes state halfway
through a frame. Never call `.Result` or `.Wait()` on an unfinished task, as the game would wait forever.

### 8. Text fields, links and switches

- **A text field**: `new TextField(keyboard, Theme.Field, new TextFieldOptions { ... })`, made in the scene's
  constructor. Each frame, place it in `Update` with `field.Update(bounds)`. In `Draw`, draw it last with
  `Theme.Draw(field)`, so its menu opens over everything else. `TitleScene` shows how to move the screen up out of
  the way of a phone's keyboard (`keyboard.KeyboardInset`). Set `Wrap = true` for a field of several lines. While
  `keyboard.HasFocus`, a field has the keys, so leave the game's own key shortcuts alone.
- **Links into the game**: `Game.OpenLink` gets the part of the address after the `#`, as `/#play` opens a round.
- **Switches**: `Main` gets the command line on the desktop. In the browser it gets the page address's query as
  the same arguments (`?fresh&mute` is `--fresh --mute`), so a switch works the same on both.

### 9. Test it

`dotnet run -- --selftest` plays the game with a stand-in pointer at a fixed 1/60 s a frame. It prints each check
and saves a screenshot of each screen to `shots/` (or `--out DIR`). It exits with code 1 if any check fails. It
builds the game with `Program.Compose` but swaps in silence and a blank storage it can look into, so it is the same
on every run and leaves your saved record alone. Because the frames are fixed, a change that should not alter what
is drawn leaves the screenshots identical, byte for byte.

To check something new:

1. Give the scene an `internal` property for what the test needs, as `PlayScene.ThrowButton` gives the button's
   bounds.
2. In `SelfTest.cs`, drive the game with `Tap(bounds)`, `Frames(n)` and `WaitFor(condition)`. Then
   `Check("what should be true", condition)` and take a `Shot("08_name.png")`.
3. Rules that need no screen go in a check like `BallChecks`.

### 10. Run it in a browser

Run `dotnet publish -r browser-wasm -c Release`, then `python serve-web.py`, and open http://localhost:8080. The
page must be served over HTTP, not opened as a file. `serve-web.py` sends the types browsers need and turns caching
off, so a fresh publish shows up when you reload. The finished site is the `bin/Release/net10.0/browser-wasm/AppBundle`
folder: plain static files that any web server can serve.

For the build you put online, add `-p:SmallDownload=true`. It strips the debug info from the native module and
optimises its code, which more than halves what a first visit downloads (`Engine/Engine.props` explains it). Builds
on your own machine keep the debug info, so a crash in native code names its function. The **Web** workflow makes
this build on every push and puts it on GitHub Pages; the top of `.github/workflows/web.yml` says how to turn that on.

## Good to know

- **.NET in the browser is interpreted.** Tight C# loops run about 25 times slower there than on the desktop, so time
  start-up work in the browser too.
- **Talking to a server**: .NET's `HttpClient` and `System.Text.Json` add about a third of a megabyte to a first
  visit, the libraries and the parts of .NET's base library they use. In the browser build, call the page's own
  `fetch` and `JSON.parse` through `[JSImport]` instead, behind an interface `Program.Compose` picks with
  `#if BROWSER`, and write what you send with `Engine/JsonText`. The desktop can keep `HttpClient`, and the trimmer
  drops what the browser build doesn't reach. The engine itself uses neither library.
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
Program.cs                Main, and Compose: the one place services are made and chosen
Game.cs                   the run: the services it was given, the scenes, the frame (input, Update, Draw)
Scenes/                   IScene and FrameInput; TitleScene (greeting, throws, name field, Play); PlayScene (the round)
Ball.cs                   the ball in play: its kind and where it is; drop, throw, step
Balls.cs                  BallKind (a record with a Motion function) and the kinds of ball, with their motions
Stats.cs                  the throw count, kept between runs in the platform's storage
Player.cs                 the player's name, kept the same way
Sounds.cs                 Sfx, ISounds, NoSounds, and Sounds (the files in Assets/Sounds, played through Engine/Audio)
Theme.cs                  colours, the font, text, buttons and text fields
Button.cs                 a push button that updates and draws separately
SelfTest.cs               --selftest: the game played through and checked, with screenshots (desktop only)
Engine/                   the engine (see Engine/README.md)
Web/index.html            the browser page: the canvas, a loading line, main.js
Assets/Fonts/             Bricolage Grotesque Regular (SIL Open Font License)
Assets/Sounds/            tap, throw and bounce, and make.py, which makes them
serve-web.py              local server for the web build
global.json               picks the .NET 10 SDK, also where a newer one is installed
rename.py                 gives a copy the game's name: the titles, the namespace, the project file
.github/workflows/web.yml builds the web version on every push and puts it on GitHub Pages (and itch.io, if set up)
```
