// The page's side of Engine.WebHost: starts .NET, gives raylib the canvas, keeps the canvas at the
// window's size in device pixels, forwards pointer events and runs one game frame per animation frame.
// Text fields have their own file, textinput.js; the page's surroundings (the Android or iOS app around it,
// the safe area, pausing) theirs, app.js.
// The page needs <canvas id="canvas"> and an element with id="status" for the loading and crash message.
// The page address's query reaches Main as arguments, as the desktop's command line does: ?demo&density=2
// is --demo --density 2.

// The page loads this file as main.js?v=<build id> (see version.txt in Engine.props). dotnet.js takes the
// same query and adds it to the boot manifest and the runtime's scripts, so all of them come from this build.
const build = new URL(import.meta.url).search;
const { dotnet } = await import('./_framework/dotnet.js' + build);
const textInput = await import('./textinput.js' + build);
const app = await import('./app.js' + build);

const canvas = document.getElementById('canvas');
const status = document.getElementById('status');
let Host = null;
let dpr = 0;
let safe = null;

// The canvas fills the window and its backbuffer follows at device resolution; the engine draws the
// game's dp at that ratio. The page's stylesheet (canvas.fill) sets the display size because raylib's
// SetWindowSize goes through Emscripten's GLFW glue, which clears the canvas's inline width/height.
// Checked every frame: the glue also resets the backbuffer on its own, e.g. when devicePixelRatio changes.
// The safe area and the app's keyboard come with it: a turn of the phone changes the first, the app the second.
function fit() {
    const ratio = Math.min(window.devicePixelRatio || 1, 3);
    const r = canvas.getBoundingClientRect();
    const w = Math.max(1, Math.round(r.width * ratio)), h = Math.max(1, Math.round(r.height * ratio));
    const resized = w !== canvas.width || h !== canvas.height || ratio !== dpr;
    if (resized) {
        dpr = ratio;
        Host.Resize(w, h, ratio);
    }
    const insets = app.safeArea(resized);
    if (insets !== safe) {
        safe = insets;
        Host.SetSafeArea(...insets);
    }
    textInput.setKeyboard(app.keyboardHeight());
}

function queryArguments() {
    const args = [];
    for (const [name, value] of new URLSearchParams(location.search)) {
        args.push('--' + name);
        if (value) args.push(value);
    }
    return args;
}

// Before raylib's keyboard, which InitWindow sets up: keys typed into a text field are not the game's.
textInput.install(canvas);

// In the Android or iOS app, what the app keeps for the game has to be here before Main, which reads it.
const [{ getAssemblyExports, getConfig, runMain, setModuleImports }] = await Promise.all([
    dotnet.withDiagnosticTracing(false).withApplicationArguments(...queryArguments()).create(),
    app.start(),
]);

setModuleImports('textinput', textInput.forDotnet);
setModuleImports('storage', app.storage);
setModuleImports('links', app.links);
setModuleImports('audio', app.audio);
setModuleImports('app', app.forDotnet);
const exports = await getAssemblyExports(getConfig().mainAssemblyName);
Host = exports.Engine.WebHost;
textInput.connect(exports.Engine.BrowserTextInput);
app.connect(Host);

// raylib's GLFW/emscripten backend renders into this canvas; bind it before InitWindow runs.
dotnet.instance.Module['canvas'] = canvas;
await runMain();
// Stretch only now. GLFW took the canvas's displayed size as its window size before raylib listened
// for resizes; stretched earlier, a first resize to that same size (any DPR-1 screen) would never
// reach raylib, which would stay at InitWindow's 960x640.
canvas.classList.add('fill');
fit();

// All pointer input goes through here (pen pressure/tilt, mouse, touch), in canvas device pixels.
function send(e, down) {
    const r = canvas.getBoundingClientRect();
    const x = (e.clientX - r.left) * canvas.width / r.width;
    const y = (e.clientY - r.top) * canvas.height / r.height;
    const pen = e.pointerType === 'pen';
    Host.OnPointer(x, y, pen ? e.pressure : 0, e.tiltX || 0, e.tiltY || 0, down, pen, e.pointerType === 'touch');
}
canvas.addEventListener('pointerdown', e => {
    if (!e.isPrimary) return;
    e.preventDefault();
    canvas.setPointerCapture(e.pointerId);
    send(e, true);
});
canvas.addEventListener('pointermove', e => {
    if (!e.isPrimary) return;
    const coalesced = e.getCoalescedEvents ? e.getCoalescedEvents() : [];
    if (coalesced.length > 0) {
        for (const c of coalesced) send(c, (c.buttons & 1) === 1);
    } else {
        send(e, (e.buttons & 1) === 1);
    }
});
const up = e => { if (e.isPrimary) send(e, false); };
canvas.addEventListener('pointerup', up);
canvas.addEventListener('pointercancel', up);
// A mouse leaving the window, or a pen lifted out of hover range: no cursor to draw.
canvas.addEventListener('pointerleave', e => { if (e.isPrimary) Host.OnPointerLeave(); });

status.hidden = true;

// A link into the game, /#something, goes to the game once it runs.
if (location.hash.length > 1) Host.OpenLink(decodeURIComponent(location.hash.slice(1)));

function loop() {
    requestAnimationFrame(loop);
    fit();
    textInput.poll();
    if (!Host.UpdateFrame()) {
        status.hidden = false;
        status.textContent = 'The app crashed - see the browser console for details.';
    }
}
requestAnimationFrame(loop);
