// The page's side of Engine.BrowserTextInput. Each text field the game shows gets a real <input> here, invisible
// and laid over the field, so that a phone opens its keyboard for it, input methods, autocorrect and autofill work
// in it, and password managers see a form. The game draws the field and owns its text: what changes in the
// element is reported to it, and what it changes (a click that moves the caret, undo) is set here.
//
// main.js calls install() before .NET starts, connect() once its exports are there, and poll() and setKeyboard()
// every frame.

const SUBMIT = 1, NEXT = 2, PREVIOUS = 4, UNDO = 16, REDO = 32;
const mac = /Mac|iPhone|iPad|iPod/.test(navigator.platform || '');
// On a touch screen the element sits at the top of the window rather than over its field, so that the browser has
// no reason to scroll the page up to show it above the keyboard: the game moves the field instead (KeyboardInset).
const touchScreen = matchMedia('(pointer: coarse)');

const fields = new Map();   // id -> { id, el, rect, actions, sig, composing, before, after }
let canvas = null;
let form = null;
let dotnet = null;          // Engine.BrowserTextInput's exports
let quiet = 0;              // above 0 while the game changes the page itself: nothing to tell it back
let press = null;           // the press on the canvas going on: on a field, or on a button of a field's menu
let inset = 0;
let appKeyboard = null;     // in the Android or iOS app, the height of its keyboard as the app measures it (app.js)
let hovering = false, cursorBefore = '';

const style = `
form.engine-text { position: fixed; left: 0; top: 0; width: 0; height: 0; margin: 0; padding: 0; border: 0; pointer-events: none; }
form.engine-text input {
    position: fixed; box-sizing: border-box; margin: 0; padding: 0 12px; border: 0; border-radius: 0; outline: none;
    opacity: 0; pointer-events: none; background: transparent; color: transparent; caret-color: transparent;
    font: 16px system-ui, sans-serif;   /* below 16px, iOS zooms in on the field it focuses */
    appearance: none; -webkit-appearance: none;
}
form.engine-text input::selection { background: transparent; }
form.engine-text input:-webkit-autofill { animation: engine-text-autofill 1ms; }
@keyframes engine-text-autofill { from { opacity: 0; } to { opacity: 0; } }
`;

/** Before .NET starts: raylib's keyboard, which InitWindow sets up, has to come after this file's. */
export function install(theCanvas) {
    canvas = theCanvas;
    const sheet = document.createElement('style');
    sheet.textContent = style;
    document.head.append(sheet);
    form = document.createElement('form');
    form.className = 'engine-text';
    form.noValidate = true;
    form.addEventListener('submit', e => e.preventDefault());
    document.body.append(form);

    // Emscripten's GLFW listens for keys on the window, and blocks Backspace and Tab for the game. Listening there
    // first, this keeps the keys typed into a field from it, and so from the game's own shortcuts.
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('keypress', onKey, true);
    document.addEventListener('selectionchange', () => { const f = active(); if (f) report(f); });
    window.visualViewport?.addEventListener('resize', reportKeyboard);
    window.visualViewport?.addEventListener('scroll', reportKeyboard);

    // Presses come here before main.js passes them to the game: focusing an element only opens a phone's
    // keyboard during the tap, and the clipboard only answers during one.
    canvas.addEventListener('pointerdown', e => { if (e.isPrimary) pointerDown(e); });
    canvas.addEventListener('pointerup', e => { if (e.isPrimary) pointerUp(e, false); });
    canvas.addEventListener('pointercancel', e => { if (e.isPrimary) pointerUp(e, true); });
    canvas.addEventListener('pointermove', hover);
    // A click on the canvas would move the page's focus to it, away from the field.
    canvas.addEventListener('mousedown', e => { if (active()) e.preventDefault(); });
}

export function connect(exports) {
    dotnet = exports;
}

/** Every frame, before the game's: catches changes that came without an event. */
export function poll() {
    const f = active();
    if (f) report(f);
}

/**
 * Every frame: the keyboard's height in dp as the Android or iOS app measures it, or null in a browser. The apps
 * keep their web view the size of the screen when the keyboard opens, as the game moves its fields out of the
 * keyboard's way itself, so the page can't see the keyboard there: the app has to say.
 */
export function setKeyboard(height) {
    if (height === appKeyboard) return;
    appKeyboard = height;
    reportKeyboard();
}

// ---- called by .NET ---------------------------------------------------------------------------

function add(id) {
    const el = document.createElement('input');
    el.id = 'engine-text-' + id;
    const f = { id, el, rect: null, actions: [], sig: '', composing: false, before: 0, after: 0 };
    fields.set(id, f);
    el.addEventListener('input', () => report(f));
    el.addEventListener('select', () => report(f));
    el.addEventListener('selectionchange', () => report(f));
    el.addEventListener('compositionstart', () => {
        // What an input method composes replaces the selection; the text around it stays as it is.
        f.composing = true;
        f.before = el.selectionStart ?? 0;
        f.after = el.value.length - (el.selectionEnd ?? f.before);
        report(f);
    });
    el.addEventListener('compositionend', () => { f.composing = false; report(f); });
    el.addEventListener('beforeinput', e => {
        // Undo from the browser's menu or a shake of the phone: the game keeps the history.
        if (e.inputType !== 'historyUndo' && e.inputType !== 'historyRedo') return;
        e.preventDefault();
        dotnet?.OnCommand(id, e.inputType === 'historyUndo' ? UNDO : REDO);
    });
    el.addEventListener('animationstart', e => { if (e.animationName === 'engine-text-autofill') report(f); });
    el.addEventListener('focus', () => {
        reportKeyboard();
        if (!quiet) dotnet?.OnFocus(id);
    });
    el.addEventListener('blur', () => {
        reportKeyboard();
        if (quiet || !document.hasFocus()) return;   // the window went to the back: the field gets the focus back with it
        if (press && press.field === id) return;      // the press on the field itself took it: pointerUp gives it back
        dotnet?.OnBlur(id);
    });
    form.append(el);
}

function configure(id, json) {
    const f = fields.get(id);
    if (!f) return;
    const a = JSON.parse(json), el = f.el;
    const start = el.selectionStart, end = el.selectionEnd, direction = el.selectionDirection;
    quiet++;
    try {
        if (el.type !== a.type) el.type = a.type;
        el.setAttribute('inputmode', a.inputMode);
        el.setAttribute('enterkeyhint', a.enterKeyHint);
        el.setAttribute('autocapitalize', a.autocapitalize);
        el.setAttribute('autocorrect', a.autocorrect);
        el.autocomplete = a.autocomplete;
        el.name = a.name;
        el.spellcheck = a.spellcheck;
        if (a.label) el.setAttribute('aria-label', a.label);
        else el.removeAttribute('aria-label');
        el.readOnly = a.readOnly;
        el.disabled = a.disabled;
        // Changing the type loses the selection.
        if (el.selectionStart !== start || el.selectionEnd !== end) el.setSelectionRange(start, end, direction);
    } finally {
        quiet--;
    }
}

function remove(id) {
    const f = fields.get(id);
    if (!f) return;
    fields.delete(id);
    if (press && press.field === id) press = null;
    quiet++;
    try {
        f.el.remove();
    } finally {
        quiet--;
    }
}

function place(id, x, y, width, height) {
    const f = fields.get(id);
    if (!f) return;
    f.rect = { x, y, w: width, h: height };
    const r = canvas.getBoundingClientRect(), s = f.el.style;
    s.left = (r.left + x) + 'px';
    s.top = (touchScreen.matches ? 0 : r.top + y) + 'px';
    s.width = Math.max(1, width) + 'px';
    s.height = Math.max(1, height) + 'px';
}

function setState(id, value, start, end, backward) {
    const f = fields.get(id);
    if (!f) return;
    const el = f.el, direction = backward ? 'backward' : 'forward';
    quiet++;
    try {
        if (el.value !== value) el.value = value;
        if (el.selectionStart !== start || el.selectionEnd !== end || (start !== end && el.selectionDirection !== direction)) {
            el.setSelectionRange(start, end, direction);
        }
    } finally {
        quiet--;
    }
    f.sig = signature(state(f));   // the game knows this already
}

function focus(id) {
    const f = fields.get(id);
    if (!f) return;
    quiet++;
    try {
        f.el.focus({ preventScroll: true });
    } finally {
        quiet--;
    }
    reportKeyboard();
}

function blur(id) {
    if (press && press.field === id) press.field = null;   // the game took the focus away: the press is not to give it back
    const f = fields.get(id);
    if (!f || document.activeElement !== f.el) return;
    quiet++;
    try {
        f.el.blur();
    } finally {
        quiet--;
    }
    reportKeyboard();
}

/** The open menu's buttons: "Copy x y width height", joined by |. */
function setActions(id, spec) {
    const f = fields.get(id);
    if (!f) return;
    f.actions = spec ? spec.split('|').map(s => {
        const [action, x, y, w, h] = s.split(' ');
        return { action, x: +x, y: +y, w: +w, h: +h };
    }) : [];
}

export const forDotnet = { add, configure, remove, place, setState, focus, blur, setActions };

// ---- keys --------------------------------------------------------------------------------------

function onKey(e) {
    const f = active();
    if (!f) return;
    e.stopImmediatePropagation();   // not for raylib; the element still gets the key
    if (e.type !== 'keydown' || e.isComposing || e.keyCode === 229) return;   // 229: an input method has it
    const shortcut = (mac ? e.metaKey : e.ctrlKey) && !e.altKey;
    let command = 0;
    if (e.key === 'Enter') command = SUBMIT;
    else if (e.key === 'Tab' && !e.ctrlKey && !e.metaKey && !e.altKey) command = e.shiftKey ? PREVIOUS : NEXT;
    else if (shortcut && (e.key === 'z' || e.key === 'Z')) command = e.shiftKey ? REDO : UNDO;
    else if (shortcut && !mac && (e.key === 'y' || e.key === 'Y')) command = REDO;
    else if (e.key === 'Escape') {
        e.preventDefault();
        f.el.blur();
        return;
    }
    if (!command) return;
    e.preventDefault();
    report(f);   // what was typed before the key comes first
    dotnet?.OnCommand(f.id, command);
}

// ---- the pointer -------------------------------------------------------------------------------

function pointerDown(e) {
    if (!dotnet) return;
    dotnet.OnShift(e.shiftKey);
    // Autofill shows a password to scripts only once the page has been used: now, maybe.
    for (const f of fields.values()) report(f);
    const p = local(e), current = active();
    const action = current?.actions.find(a => within(a, p));
    if (action) {
        press = { field: null, action: action.action, owner: current.id };
        return;
    }
    const f = fieldAt(p);
    press = { field: f ? f.id : null, action: null, owner: 0 };
    if (!f) return;
    if (document.activeElement !== f.el) {
        f.el.focus({ preventScroll: true });
    } else if (e.pointerType !== 'mouse' && inset < 40) {
        // Focused, but its keyboard was put away (Android's back key): only focusing it afresh brings it back.
        quiet++;
        try {
            f.el.blur();
            f.el.focus({ preventScroll: true });
        } finally {
            quiet--;
        }
    }
}

function pointerUp(e, cancelled) {
    const p = press;
    press = null;
    if (!p || !dotnet) return;
    if (p.action) {
        const f = fields.get(p.owner), q = local(e);
        if (!cancelled && f && f.actions.some(a => a.action === p.action && within(a, q))) clipboard(f, p.action);
        return;
    }
    // Some browsers move the focus on the way down; it goes back to the field pressed.
    const f = p.field != null ? fields.get(p.field) : null;
    if (f && !f.el.disabled && document.activeElement !== f.el) f.el.focus({ preventScroll: true });
}

/** The menu's Cut, Copy and Paste, on the element, whose selection is the field's. */
function clipboard(f, action) {
    const el = f.el;
    if (document.activeElement !== el) {
        quiet++;
        try {
            el.focus({ preventScroll: true });
        } finally {
            quiet--;
        }
    }
    if (action === 'Copy' || action === 'Cut') {
        let done = false;
        try {
            done = document.execCommand(action.toLowerCase());
        } catch {
        }
        if (!done && navigator.clipboard) {
            navigator.clipboard.writeText(el.value.slice(el.selectionStart, el.selectionEnd)).catch(() => {});
            if (action === 'Cut' && !el.readOnly) {
                el.setRangeText('', el.selectionStart, el.selectionEnd, 'end');
                report(f);
            }
        }
    } else if (action === 'Paste') {
        // The browser may ask first; the text comes when it has.
        navigator.clipboard?.readText?.().then(text => {
            if (!fields.has(f.id) || el.readOnly || el.disabled) return;
            el.setRangeText(text, el.selectionStart, el.selectionEnd, 'end');
            report(f);
        }, () => {});
    }
}

/** Over a field, a mouse pointer becomes a text cursor, unless the game hides it to draw its own. */
function hover(e) {
    if (e.pointerType !== 'mouse' || (fields.size === 0 && !hovering)) return;
    const over = fieldAt(local(e)) != null, s = canvas.style;
    if (over && !hovering && s.cursor !== 'none') {
        cursorBefore = s.cursor;
        s.cursor = 'text';
        hovering = true;
    } else if (!over && hovering) {
        s.cursor = cursorBefore;
        hovering = false;
    }
}

// ---- helpers -----------------------------------------------------------------------------------

/** The field whose element has the page's focus. */
function active() {
    const el = document.activeElement;
    for (const f of fields.values()) if (f.el === el) return f;
    return null;
}

function fieldAt(p) {
    for (const f of fields.values()) if (f.rect && !f.el.disabled && within(f.rect, p)) return f;
    return null;
}

/** A pointer event's position on the canvas, in CSS pixels: the game's dp. */
function local(e) {
    const r = canvas.getBoundingClientRect();
    return { x: e.clientX - r.left, y: e.clientY - r.top };
}

function within(r, p) {
    return p.x >= r.x && p.x < r.x + r.w && p.y >= r.y && p.y < r.y + r.h;
}

/** The element's text, selection and composition, as the game takes them. */
function state(f) {
    const el = f.el, value = el.value;
    const start = el.selectionStart ?? value.length, end = el.selectionEnd ?? start;
    let compositionStart = -1, compositionEnd = -1;
    if (f.composing) {
        compositionStart = Math.min(f.before, value.length);
        compositionEnd = Math.max(compositionStart, value.length - f.after);
    }
    return [value, start, end, el.selectionDirection === 'backward', compositionStart, compositionEnd];
}

function signature(s) {
    return s.join('\u0000');
}

/** Tells the game the element's state, if it changed since it last knew it. */
function report(f) {
    if (!dotnet || !fields.has(f.id)) return;
    const s = state(f), sig = signature(s);
    if (sig === f.sig) return;
    f.sig = sig;
    dotnet.OnState(f.id, ...s);
}

/** How much of the window the on-screen keyboard covers while a field has the focus. */
function reportKeyboard() {
    const vv = window.visualViewport;
    let covered = 0;
    if (active() && appKeyboard !== null) covered = Math.round(appKeyboard);
    else if (active() && vv) covered = Math.max(0, Math.round(window.innerHeight - vv.height - vv.offsetTop));
    if (covered === inset) return;
    inset = covered;
    dotnet?.OnKeyboard(inset);
}
