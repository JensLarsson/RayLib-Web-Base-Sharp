// The page's surroundings: the Android or iOS app the page may be running in, and what a browser offers otherwise.
// Each app (Android/ and iOS/, run by Engine/Platform/Android and Engine/Platform/iOS) is a web view that shows this
// same web build, with a channel between the page and the app for what a page can't do by itself: storage the phone
// keeps, links opened in the phone's browser, the safe area around the notch and the system's bars, the phone's
// keyboard, the back button, pausing, haptics and ads. In a browser the same calls do what a browser can.
//
// The app sets the channel up as window.engineApp before the page's scripts run; in a browser there is none. Every
// message, both ways, is JSON: { kind, id, data }. A request carries an id and comes back answered as
// { kind: 'answer', id, data }; a message without an id gets no answer.
//
// main.js awaits start() before .NET starts, gives .NET the modules below (storage, links, audio, app), and calls
// connect() once WebHost's exports are there.

const channel = window.engineApp;
const waiting = new Map();      // request id -> its promise's resolve
let nextId = 1;
let host = null;                // Engine.WebHost's exports
let platform = 'web';
let kept = null;                // in the app: what it keeps for the game, by key
let insets = [0, 0, 0, 0];      // the safe area's top, right, bottom and left insets, in dp
let keyboard = null;            // in the app: how much its keyboard covers, in dp; null in a browser, where textinput.js measures it
let ads = { available: false, rewardReady: false, privacyRequired: false };
const paused = new Set();       // why the game is paused: 'page' (hidden), or what the app said ('background', 'ad')
const suspended = new Set();    // the AudioContexts this file suspended, to resume
let probe = null;

/** True inside the Android or iOS app. */
export const inApp = channel !== undefined;

/**
 * Before .NET starts. In the app, asks it what the game starts with: the platform, what it keeps for the game (read
 * as the game starts), the safe area and the ads. In a browser, reads the safe area from CSS.
 */
export async function start() {
    if (inApp) {
        channel.onmessage = e => receive(e.data);
        const hello = (await request('hello')) ?? {};
        platform = hello.platform ?? 'app';
        kept = new Map(Object.entries(hello.storage ?? {}));
        if (hello.insets) setInsets(hello.insets);
        if (hello.ads) ads = hello.ads;
    } else {
        probeSafeArea();
    }
    // A hidden page (another tab, the phone's home screen) stops its frames, but not its sounds.
    document.addEventListener('visibilitychange', () => document.hidden ? pause('page') : resume('page'));
}

export function connect(webHost) {
    host = webHost;
}

/**
 * The safe area's insets, [top, right, bottom, left] in dp: the same array until they change. In a browser they are
 * read from CSS (env(safe-area-inset-*), which needs viewport-fit=cover) when `resized`, as only a resize or a turn
 * of the phone changes them.
 */
export function safeArea(resized) {
    if (!inApp && resized) probeSafeArea();
    return insets;
}

/** In the app, how much of the screen its keyboard covers, in dp; null in a browser. */
export function keyboardHeight() {
    return keyboard;
}

// ---- the modules .NET imports -------------------------------------------------------------------------

/** Engine.BrowserStorage: localStorage in a browser; in the app, the app's own storage, kept for as long as it is installed. */
export const storage = {
    read: key => kept ? (kept.get(key) ?? null) : localStorage.getItem(key),
    write: (key, value) => {
        if (!kept) {
            localStorage.setItem(key, value);
            return;
        }
        kept.set(key, value);
        post('store', { key, value });
    },
};

/** Engine.BrowserLinks: a new tab, or this one if the browser refuses; in the app, the phone's browser. */
export const links = {
    open: url => {
        if (inApp) post('open', url);
        else if (!window.open(url, '_blank')) location.assign(url);
    },
};

/**
 * Engine.Audio: browsers allow no sound before the page's first tap. raylib's audio (miniaudio) resumes its
 * AudioContext on that tap; until the context runs, and while the game is paused, the engine drops sounds instead of
 * queueing them.
 */
export const audio = {
    unlocked: () => {
        const ma = window.miniaudio;
        if (!ma || !ma.devices) return true;   // no web audio in this build: nothing to wait for
        return ma.devices.some(d => d && d.webaudio && d.webaudio.state === 'running');
    },
};

/** Engine.NativeApp, BrowserHaptics and BrowserAds. Outside the app, haptics and ads do nothing. */
export const forDotnet = {
    platform: () => platform,
    post: (kind, json) => post(kind, json ? JSON.parse(json) : null),
    request: (kind, json) => request(kind, json ? JSON.parse(json) : null).then(answer => JSON.stringify(answer ?? null)),
    haptic: (kind, strength) => { if (inApp) post('haptic', { kind, strength }); },
    ads: () => (ads.available ? 1 : 0) | (ads.rewardReady ? 2 : 0) | (ads.privacyRequired ? 4 : 0),
    banner: show => { if (inApp) post('banner', show); },
    rewarded: () => inApp ? request('rewarded').then(earned => earned === true) : Promise.resolve(false),
    privacy: () => { if (inApp) post('privacy'); },
};

// ---- the channel ---------------------------------------------------------------------------------------

function post(kind, data, id) {
    channel?.postMessage(JSON.stringify({ kind, id, data }));
}

function request(kind, data) {
    if (!inApp) return Promise.resolve(null);
    return new Promise(resolve => {
        const id = nextId++;
        waiting.set(id, resolve);
        post(kind, data, id);
    });
}

function receive(text) {
    const m = JSON.parse(text);
    switch (m.kind) {
        case 'answer': {
            const resolve = waiting.get(m.id);
            waiting.delete(m.id);
            resolve?.(m.data);
            break;
        }
        case 'insets': setInsets(m.data); break;
        case 'ads': ads = m.data; break;
        case 'pause': pause(m.data ?? 'app'); break;
        case 'resume': resume(m.data ?? 'app'); break;
        case 'back': post('answer', back(), m.id); break;
        default: console.warn(`app.js: a message from the app of a kind it doesn't know: ${m.kind}`);
    }
}

/** The app's back button or gesture: true if the game went back a step; false leaves it to the app. */
function back() {
    if (!host) return false;
    try {
        return host.Back();
    } catch (e) {
        console.error(e);
        return false;
    }
}

/** The app's insets: what covers the screen's edges (bars, notch, a banner) and its keyboard, in dp. */
function setInsets(i) {
    const next = [i.top, i.right, i.bottom, i.left];
    if (next.some((v, k) => v !== insets[k])) insets = next;
    keyboard = i.keyboard ?? 0;
}

function probeSafeArea() {
    if (!probe) {
        probe = document.createElement('div');
        probe.style.cssText = 'position: fixed; left: 0; top: 0; visibility: hidden; pointer-events: none; ' +
            'padding: env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left);';
        document.body.append(probe);
    }
    const s = getComputedStyle(probe);
    const next = [s.paddingTop, s.paddingRight, s.paddingBottom, s.paddingLeft].map(v => parseFloat(v) || 0);
    if (next.some((v, k) => v !== insets[k])) insets = next;
}

// ---- pausing -------------------------------------------------------------------------------------------

/** Silences the game while it is out of sight: in a hidden tab, in the background, under a full-screen ad. */
function pause(why) {
    paused.add(why);
    for (const context of audioContexts()) {
        if (context.state !== 'running') continue;
        suspended.add(context);
        context.suspend().catch(() => {});
    }
}

function resume(why) {
    paused.delete(why);
    if (paused.size > 0) return;
    // A browser may want a tap first; until then the context stays suspended, and sounds are dropped (audio.unlocked).
    for (const context of suspended) context.resume().catch(() => {});
    suspended.clear();
}

function audioContexts() {
    const devices = window.miniaudio?.devices ?? [];
    return devices.filter(d => d && d.webaudio).map(d => d.webaudio);
}
