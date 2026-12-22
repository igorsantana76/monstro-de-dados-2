import { dotnet } from './framework/dotnet.js';

const canvas = document.getElementById('canvas');
const loading = document.getElementById('loading');
const errorBox = document.getElementById('error');

/** Shows the failure on the page: a phone has no console to look at. */
function fail(error) {
    loading.hidden = true;
    errorBox.hidden = false;
    errorBox.textContent = `${error?.stack ?? error}\n\n${navigator.userAgent}`;
    // A bad value typed in the settings screen must not lock the game.
    const clear = document.createElement('button');
    clear.textContent = 'Apagar meus ajustes e recarregar';
    clear.onclick = () => { try { localStorage.removeItem(changesKey); } catch { /* nothing kept */ } location.reload(); };
    errorBox.append(document.createElement('br'), clear);
    console.error(error);
}

/** Canvas size in physical pixels, so one virtual pixel is a whole number of screen pixels. */
function physicalSize() {
    const ratio = window.devicePixelRatio || 1;
    return [Math.max(1, Math.round(canvas.clientWidth * ratio)), Math.max(1, Math.round(canvas.clientHeight * ratio))];
}

// Storage may be blocked (private mode, sandboxed frame); the game then runs without saving.
const saveKey = 'monstro-de-dados-2';
const changesKey = 'monstro-de-dados-2-ajustes';
globalThis.gameSave = {
    load: () => { try { return localStorage.getItem(saveKey); } catch { return null; } },
    store: text => { try { localStorage.setItem(saveKey, text); } catch { /* not saved */ } },
    loadChanges: () => { try { return localStorage.getItem(changesKey); } catch { return null; } },
    storeChanges: text => { try { localStorage.setItem(changesKey, text); } catch { /* not saved */ } },
};

// A plain page box for typing and copying: a canvas has no keyboard, and sandboxes often block prompt().
const box = document.getElementById('box');
const boxTitle = document.getElementById('boxTitle');
const boxText = document.getElementById('boxText');
const boxOk = document.getElementById('boxOk');
const boxCancel = document.getElementById('boxCancel');
let answer = null;
function openBox(title, text, ok) {
    boxTitle.textContent = title;
    boxText.value = text;
    boxOk.textContent = ok;
    box.hidden = false;
}
globalThis.gameText = {
    ask: (title, current) => {
        boxText.inputMode = /^-?[0-9.]+$/.test(current) ? 'decimal' : 'text';
        boxText.rows = 3;
        openBox(title, current, 'OK');
        boxText.dataset.mode = 'ask';
        boxText.focus();
        boxText.select();
    },
    show: (title, text) => { boxText.rows = 12; openBox(title, text, 'Copiar'); boxText.dataset.mode = 'show'; },
};

async function start() {
    const { getAssemblyExports, getConfig, runMain, Module } = await dotnet
        .withModuleConfig({
            onDownloadResourceProgress: (done, total) => {
                loading.firstElementChild.style.width = `${Math.floor(done / total * 16) / 16 * 100}%`;
            },
        })
        .create();
    Module.canvas = canvas; // raylib draws into this element
    await runMain();
    const host = (await getAssemblyExports(getConfig().mainAssemblyName)).Game.Web.Host;

    // The files next to the page win over the copies built into the game.
    await Promise.all(host.ContentFiles().split(',').map(async file => {
        try {
            const response = await fetch(`./content/${file}`, { cache: 'no-store' });
            if (response.ok) host.SetContent(file, await response.text());
        } catch { /* the built-in copy is used */ }
    }));

    boxCancel.onclick = () => { box.hidden = true; };
    boxOk.onclick = () => {
        if (boxText.dataset.mode === 'ask') {
            box.hidden = true;
            host.Answer(boxText.value);
            return;
        }
        boxText.select();
        navigator.clipboard?.writeText(boxText.value).then(() => { boxOk.textContent = 'Copiado'; }, () => { document.execCommand('copy'); });
    };

    host.Start(...physicalSize(), crypto.getRandomValues(new Uint32Array(1))[0] >>> 1, matchMedia('(pointer: coarse)').matches);
    loading.hidden = true;

    // Audio must open inside the gesture handler itself, or Safari keeps it silent.
    const unlock = () => {
        try { host.StartAudio(); } catch (error) { fail(error); }
        removeEventListener('pointerup', unlock, true);
        removeEventListener('keydown', unlock, true);
    };
    addEventListener('pointerup', unlock, true);
    addEventListener('keydown', unlock, true);

    // Our own pointer events, one stream per finger: the stick and both buttons work together.
    const fingers = new Set();
    const send = (phase, event) => {
        const bounds = canvas.getBoundingClientRect();
        const ratio = window.devicePixelRatio || 1;
        host.Pointer(phase, (event.clientX - bounds.left) * ratio, (event.clientY - bounds.top) * ratio, event.timeStamp, event.pointerId);
    };
    canvas.addEventListener('pointerdown', event => {
        if (event.button > 0) return;
        fingers.add(event.pointerId);
        canvas.setPointerCapture(event.pointerId);
        send(0, event);
    });
    canvas.addEventListener('pointermove', event => { if (fingers.has(event.pointerId)) send(1, event); });
    for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) {
        canvas.addEventListener(type, event => {
            if (fingers.delete(event.pointerId)) send(2, event);
        });
    }
    // The game must know it uses these events before the first touch.
    host.Pointer(2, 0, 0, 0, -1);

    addEventListener('contextmenu', event => event.preventDefault());
    addEventListener('blur', () => host.ClearInput());
    document.addEventListener('visibilitychange', () => host.ClearInput());
    // iOS ignores user-scalable=no, so pinch and scroll are stopped here too.
    for (const type of ['touchmove', 'gesturestart']) {
        document.addEventListener(type, event => { if (!box.contains(event.target)) event.preventDefault(); }, { passive: false });
    }

    const frame = time => {
        try {
            // Compare with the canvas itself: Emscripten's GLFW resets it to CSS pixels when the
            // window opens and whenever the device pixel ratio changes.
            const [width, height] = physicalSize();
            if (canvas.width !== width || canvas.height !== height) host.Resize(width, height);
            host.Frame(time);
            requestAnimationFrame(frame);
        } catch (error) { fail(error); }
    };
    requestAnimationFrame(frame);
}

start().catch(fail);
