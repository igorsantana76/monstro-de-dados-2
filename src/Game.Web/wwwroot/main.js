import { dotnet } from './framework/dotnet.js';
import { startNet } from './net.js';
import { handOver, holdsClock, startClock } from './clock.js';
import { startSound } from './sound.js';

const root = document.documentElement;
const canvas = document.getElementById('canvas');
const loading = document.getElementById('loading');
const waiting = document.getElementById('waiting');
const errorBox = document.getElementById('error');

// For the speed test and the screen of an error: what went wrong on this page.
const trouble = { video: 0, errors: 0, last: '' };
canvas.addEventListener('webglcontextlost', () => { trouble.video++; });
addEventListener('error', event => { trouble.errors++; trouble.last = event.message ?? ''; });
addEventListener('unhandledrejection', event => { trouble.errors++; trouble.last = String(event.reason?.message ?? event.reason); });

/** Shows the failure on the page: a phone has no console to look at. */
function fail(error) {
    loading.hidden = waiting.hidden = true;
    errorBox.hidden = false;
    const missing = /^download '|Failed to fetch/.test(error?.message ?? '')
        ? 'Um arquivo do jogo não chegou. Confira a internet e recarregue. Redes e computadores de empresa podem bloquear alguns arquivos.\n\n' : '';
    errorBox.textContent = `${missing}${error?.stack ?? error}\n\n${navigator.userAgent}`;
    // A bad value typed in the settings screen must not lock the game.
    const clear = document.createElement('button');
    clear.textContent = 'Apagar meus ajustes e recarregar';
    clear.onclick = () => { try { localStorage.removeItem(changesKey); } catch { /* nothing kept */ } location.reload(); };
    // Everything about the device in one text, for when the game does not even open.
    const copy = document.createElement('button');
    copy.textContent = 'Copiar dados do erro';
    copy.onclick = () => {
        const about = ['build', 'about', 'machine', 'state'].map(part => { try { return globalThis.gameScreen[part](); } catch (problem) { return `${part}: ${problem.message}`; } });
        const text = [error?.stack ?? String(error), navigator.userAgent, ...about].join('\n');
        const done = () => { copy.textContent = 'Copiado'; };
        const byHand = () => {
            const area = document.createElement('textarea');
            area.value = text;
            errorBox.append(area);
            area.select();
            if (document.execCommand('copy')) done();
        };
        if (navigator.clipboard) navigator.clipboard.writeText(text).then(done, byHand); else byHand();
    };
    errorBox.append(document.createElement('br'), copy, ' ', clear);
    console.error(error);
}

const reloadsKey = 'monstro-de-dados-2-reloads';
let exact = null;
try {
    new ResizeObserver(([entry]) => {
        const box = entry.devicePixelContentBoxSize[0];
        exact = [box.inlineSize, box.blockSize];
    }).observe(canvas, { box: 'device-pixel-content-box' });
} catch { /* not offered here: the product is used */ }

// The page around the game may give it a frame that goes past the bottom of the phone. Only this observer can tell.
const edge = document.getElementById('edge');
let watcher = null;
function watchEdge() {
    watcher?.disconnect();
    watcher = new IntersectionObserver(entries => {
        const { boundingClientRect: whole, intersectionRect: seen } = entries.at(-1);
        if (seen.height < whole.height / 2) return; // scrolled away or still being laid out
        root.style.setProperty('--hidden', `${Math.max(0, whole.bottom - seen.bottom)}px`);
    }, { threshold: Array.from({ length: 101 }, (_, i) => i / 100) });
    watcher.observe(edge);
}
watchEdge();
addEventListener('resize', watchEdge);

/**
 * How much of a CSS pixel's size reaches the screen. With "desktop site" on, a phone lays the page out 980 wide and shrinks it to fit,
 * while devicePixelRatio stays as it was: drawing at that ratio would make over 6 times the pixels of the screen in portrait.
 */
function shrink() {
    if (!matchMedia('(pointer: coarse)').matches) return 1; // a PC's window is never shrunk
    const wide = root.clientWidth > root.clientHeight;
    // Some phones do not turn the screen's own sides.
    const across = wide ? Math.max(screen.width, screen.height) : Math.min(screen.width, screen.height);
    return across > 0 && root.clientWidth > 0 ? Math.min(1, across / root.clientWidth) : 1;
}

/** The most pixels for the short side of the canvas, asked of the game once it runs; 0 is no limit. */
let mostPixels = () => 0;

/** Pixels of the canvas for each CSS pixel, for its size and the place of a touch: those of the screen, or fewer where it has more than the game wants. */
function pixelRatio() {
    const ratio = (window.devicePixelRatio || 1) * shrink();
    const short = Math.min(canvas.clientWidth, canvas.clientHeight) * ratio, most = mostPixels();
    // A little over the limit is not worth the loss of sharpness.
    const fewer = most > 0 && short > most * 1.15;
    canvas.style.setProperty('image-rendering', fewer ? 'auto' : 'pixelated');
    return fewer ? ratio * most / short : ratio;
}

/** Canvas size in physical pixels, so one virtual pixel is a whole number of screen pixels. */
function physicalSize() {
    const ratio = pixelRatio();
    const size = [Math.max(1, Math.round(canvas.clientWidth * ratio)), Math.max(1, Math.round(canvas.clientHeight * ratio))];
    // The browser's own count settles the last pixel: with a ratio such as 2.625 the product can be one off.
    return exact && exact.every((side, i) => Math.abs(side - size[i]) <= 1) ? exact : size;
}

// Storage may be blocked (private mode, sandboxed frame); the game then runs without saving.
// All addresses of the site share one storage, so the qa page (tools/publish-pages.sh) keeps its own save and never touches the real one.
const isQa = document.body.dataset.channel === 'qa';
const mainKey = 'monstro-de-dados-2', saveKey = isQa ? `${mainKey}-qa` : mainKey;
const changesKey = `${saveKey}-ajustes`;
globalThis.gameChannel = { isQa: () => isQa, version: () => document.body.dataset.version ?? '' }; // qa opens every map and offers Debug and Ajustes
globalThis.gameSave = {
    // qa starts from a copy of the real progress.
    load: () => { try { return localStorage.getItem(saveKey) ?? localStorage.getItem(mainKey); } catch { return null; } },
    store: text => { try { localStorage.setItem(saveKey, text); } catch { /* not saved */ } },
    // The save from before 0.2.0, whose progress starts over: kept in case it has to come back.
    keep: text => { try { const key = `${saveKey}-antes-020`; if (localStorage.getItem(key) === null) localStorage.setItem(key, text); } catch { /* not saved */ } },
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
    root.style.setProperty('--grow', 1 / shrink()); // as large to read on a page that was shrunk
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

/**
 * The mouse that turns the camera in third person, hidden and held by the page. The first time a browser asks for a click;
 * after the game itself lets it go, for cards or a menu, it may take it back alone. Touch screens never get here.
 */
let mouseWanted = false, mouseUsed = false;
const mouseHeld = () => document.pointerLockElement === canvas;
async function takeMouse() {
    try { await canvas.requestPointerLock(); } catch { /* refused: dragging and the arrow keys turn the camera */ }
    if (mouseHeld() && !mouseWanted) document.exitPointerLock();
}
globalThis.gameMouse = {
    isHeld: mouseHeld,
    hold: on => {
        mouseWanted = on;
        if (!on && mouseHeld()) document.exitPointerLock();
        else if (on && mouseUsed) takeMouse();
    },
    // With a controller in use the arrow is out of the way.
    show: on => { canvas.style.cursor = on ? '' : 'none'; },
};

/** The controllers, in the order of the standard gamepad. Browsers show one only after a button of it is pressed. */
const padNames = [];
const padsNow = () => {
    try { return [...navigator.getGamepads?.() ?? []]; } catch { return []; } // a page inside another one may be refused
};
globalThis.gamePads = {
    read: into => {
        const numbers = [];
        for (const [index, pad] of padsNow().entries()) {
            if (!pad?.connected || index > 7) { padNames[index] = undefined; continue; }
            let buttons = 0;
            pad.buttons.slice(0, 17).forEach((button, i) => { if (button.pressed || button.value > 0.5) buttons |= 1 << i; });
            numbers.push(index, buttons, ...[0, 1, 2, 3].map(axis => pad.axes[axis] ?? 0), padNames[index] === pad.id ? 0 : 1);
            padNames[index] = pad.id;
        }
        if (numbers.length) into.set(new Float64Array(numbers));
        return numbers.length / 7;
    },
    name: index => padNames[index] ?? '',
    rumble: (index, heavy, light, milliseconds) => {
        const motor = padsNow()[index]?.vibrationActuator;
        if (!milliseconds) motor?.reset?.();
        else motor?.playEffect?.('dual-rumble', { duration: milliseconds, strongMagnitude: heavy, weakMagnitude: light })?.catch?.(() => {});
    },
    canVibrate: () => typeof navigator.vibrate === 'function',
    vibrate: pattern => { try { navigator.vibrate?.(pattern); } catch { /* not without a touch first */ } },
};

let picked = () => {}; // set once the game runs
// Kept on the page: a loose one can be thrown away before the person has picked a file. No filter, since some phones grey out .json files.
const fileInput = document.createElement('input');
fileInput.type = 'file';
fileInput.hidden = true;
document.body.append(fileInput);
fileInput.onchange = async () => {
    const file = fileInput.files[0];
    // An empty text is an invalid one, and the game says so.
    if (file) picked(file.size < 4e6 ? await file.text().catch(() => '') : '');
};
globalThis.gameFile = {
    save: (name, text) => {
        const link = document.createElement('a');
        link.href = URL.createObjectURL(new Blob([text], { type: 'application/json' }));
        link.download = name;
        document.body.append(link); // Firefox ignores a link outside the page
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(link.href), 60000);
    },
    open: () => {
        fileInput.value = ''; // the same file may be picked twice
        fileInput.click();
    },
};

/**
 * Full screen, and a screen that does not turn itself off. Only the game's own button turns the first on.
 * The second has its own API, but a page inside another page may be refused it; a playing video stream does the same.
 */
let lock = null, asking = false, video = null;
let handed = false, held = false, battery = null;
navigator.getBattery?.().then(found => { battery = found; }, () => {});
const isFull = () => Boolean(document.fullscreenElement ?? document.webkitFullscreenElement);
async function fill(on) {
    try {
        if (on && !isFull()) await (root.requestFullscreen ?? root.webkitRequestFullscreen).call(root, { navigationUI: 'hide' });
        else if (!on && isFull()) await (document.exitFullscreen ?? document.webkitExitFullscreen).call(document);
    } catch { /* refused here: play in the page */ }
}
/**
 * The button of the pause that lays the game down or stands it up. Android turns the screen itself, which it only allows in full screen.
 * Where a page may not (iPhone), the picture is turned inside the page, until the person turns the phone to the same side.
 */
let wanted = null;
const lying = () => root.clientWidth > root.clientHeight;
const spun = () => wanted !== null && wanted !== lying();
function spin() {
    if (wanted === lying()) wanted = null; // the phone is that way already: it is free again
    canvas.classList.toggle('spun', spun());
    root.style.setProperty('--wide', `${document.body.clientWidth}px`);
    root.style.setProperty('--high', `${document.body.clientHeight}px`);
}
async function turn(wide) {
    if (screen.orientation?.lock && Boolean(document.fullscreenEnabled ?? document.webkitFullscreenEnabled)) {
        await fill(true);
        try {
            await screen.orientation.lock(wide ? 'landscape' : 'portrait');
            wanted = null;
            return spin();
        } catch { /* refused here: the picture turns */ }
    }
    wanted = wide;
    spin();
}
addEventListener('resize', spin);
/** Where an event falls on the canvas, in CSS pixels of the picture as it is drawn. */
function placeOf(event) {
    const bounds = canvas.getBoundingClientRect();
    return spun() ? [event.clientY - bounds.top, bounds.right - event.clientX] : [event.clientX - bounds.left, event.clientY - bounds.top];
}
async function stayAwake() {
    if (document.hidden || asking || (lock && !lock.released)) return;
    asking = true;
    try {
        lock = await navigator.wakeLock.request('screen');
        video?.pause();
    } catch {
        lock = null;
        try { await playStill(); } catch { /* tried again at the next touch */ }
    }
    asking = false;
}
async function playStill() {
    if (!video) {
        const still = document.createElement('canvas');
        still.width = still.height = 16;
        const pen = still.getContext('2d');
        // A stream needs new pictures to count as playing.
        const paint = () => { pen.fillStyle = Date.now() % 2 ? '#0c0e22' : '#0c0e23'; pen.fillRect(0, 0, 16, 16); };
        paint();
        video = document.createElement('video');
        video.muted = video.playsInline = true;
        video.id = 'awake';
        video.srcObject = still.captureStream(2);
        document.body.prepend(video);
        setInterval(paint, 1000);
    }
    if (video.paused) await video.play();
}
globalThis.gameScreen = {
    can: () => Boolean(document.fullscreenEnabled ?? document.webkitFullscreenEnabled),
    isFull,
    holdsClock: () => held,
    screenClock: () => handed,
    fill: on => { fill(on); },
    turn: wide => { turn(wide); },
    // For the speed test, whose text the person sees and decides whether to send.
    build: () => /build-[0-9a-f]+/.exec(import.meta.url)?.[0] ?? 'local',
    machine: () => {
        const gl = canvas.getContext('webgl2') ?? canvas.getContext('webgl'), memory = performance.memory;
        return [`${navigator.hardwareConcurrency ?? '?'} nucleos`, `${navigator.deviceMemory ?? '?'} GB`, gl?.getParameter(gl.VERSION),
            `textura ate ${gl?.getParameter(gl.MAX_TEXTURE_SIZE)}`, `imagem ${handed ? 'fora da pagina' : 'na pagina'}`,
            battery && `bateria ${Math.round(battery.level * 100)}%${battery.charging ? ' carregando' : ''}`,
            memory && `memoria da pagina ${Math.round(memory.usedJSHeapSize / 1e6)} MB`].filter(Boolean).join(', ');
    },
    about: () => {
        const gl = canvas.getContext('webgl2') ?? canvas.getContext('webgl');
        const info = gl?.getExtension('WEBGL_debug_renderer_info');
        return `${gl?.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER) ?? '?'} | ${navigator.userAgent}`;
    },
    state: () => {
        const at = canvas.getBoundingClientRect();
        return `canvas ${canvas.width}x${canvas.height}, css ${at.width.toFixed(2)}x${at.height.toFixed(2)} em ${at.left.toFixed(2)},${at.top.toFixed(2)}, dpr ${devicePixelRatio}, reducao ${shrink().toFixed(3)}, ${(pixelRatio() / devicePixelRatio / shrink()).toFixed(2)} dos pontos da tela por lado`
            + `, monitor ${screen.width}x${screen.height} ${screen.orientation?.type ?? ''}, ${isFull() ? 'tela cheia' : 'janela'}, manter ligada: ${lock && !lock.released ? 'trava' : video ? 'video' : 'nao'}`
            + `, falhas de video ${trouble.video}, erros ${trouble.errors}${trouble.last && ` (${trouble.last})`}`;
    },
};
document.addEventListener('visibilitychange', stayAwake);
document.addEventListener('fullscreenchange', stayAwake);
addEventListener('pointerup', stayAwake, true);

/**
 * Waits until the browser gives 3D to a page. Chrome refuses it for a while after its graphics process fails or runs out of memory, which on a
 * phone happens now and then; the game used to stop there, naming the first picture it could not load. Decision 64.
 */
async function graphicsReady() {
    let reason = '';
    for (let tries = 0; ; tries++) {
        const trial = document.createElement('canvas');
        trial.addEventListener('webglcontextcreationerror', event => { reason = event.statusMessage; });
        const gl = trial.getContext('webgl');
        if (gl && !gl.isContextLost()) {
            gl.getExtension('WEBGL_lose_context')?.loseContext(); // a browser keeps only a few
            waiting.hidden = true;
            return;
        }
        if (tries === 2) {
            waiting.hidden = false;
            waiting.textContent = 'O navegador está sem acesso à placa de vídeo. Tentando de novo...';
        }
        // Some failures only end with a new page.
        if (tries === 16) reloadForGraphics();
        if (tries === 30) waiting.textContent = `O navegador continua sem acesso à placa de vídeo. Feche o navegador por completo e abra o jogo de novo.\n\n${reason}`;
        await new Promise(done => setTimeout(done, 500));
    }
}

/** Loads the page again, a few times at most until the game opens. True when it will. */
function reloadForGraphics() {
    try {
        const reloads = Number(sessionStorage.getItem(reloadsKey));
        if (reloads >= 3) return false;
        sessionStorage.setItem(reloadsKey, reloads + 1);
    } catch { return false; } // without storage there is no way to count
    location.reload();
    return true;
}

/** Fetches one file of the game, trying again after a failure. Without a sound the game is quiet, so an empty file does; the others it needs. Decision 65. */
async function fetchFile(url, integrity) {
    const sound = url.endsWith('.ogg');
    for (const wait of [500, 1500, 0]) {
        try {
            const response = await fetch(url, { integrity, cache: 'no-cache' });
            if (response.ok || !sound && !wait) return response;
        } catch (error) { if (!wait && !sound) throw error; }
        await new Promise(done => setTimeout(done, wait));
    }
    console.warn(`${url} did not arrive`);
    return new Response(new Uint8Array(0));
}

async function start() {
    const { getAssemblyExports, getConfig, runMain, Module } = await dotnet
        .withModuleConfig({
            onDownloadResourceProgress: (done, total) => {
                loading.firstElementChild.style.width = `${Math.floor(done / total * 16) / 16 * 100}%`;
            },
        })
        // The scripts and the list of files are left to the runtime, which wants an address for them.
        .withResourceLoader((type, name, url, integrity) => type === 'dotnetjs' || type === 'manifest' ? null : fetchFile(url, integrity))
        .create();
    Module.canvas = canvas; // raylib draws into this element
    await runMain();
    const host = (await getAssemblyExports(getConfig().mainAssemblyName)).Game.Web.Host;

    // The files next to this script win over the copies built into the game.
    await Promise.all(host.ContentFiles().split(',').map(async file => {
        try {
            const response = await fetch(new URL(`./content/${file}`, import.meta.url), { cache: 'no-store' });
            if (response.ok) host.SetContent(file, await response.text());
        } catch { /* the built-in copy is used */ }
    }));

    picked = text => host.Answer(text);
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

    startSound();
    startNet((kind, peer, data, text) => host.Deliver(kind, peer, data ?? new Uint8Array(0), text));
    await graphicsReady();
    // Before anything asks the canvas for its context.
    held = holdsClock();
    // It cannot be undone, so only for whoever chose a frame rate that needs it. A change counts from the next opening on.
    const fast = handed = held && host.WantsScreenClock() && handOver(canvas);
    // A PC with two graphics chips should use the strong one.
    const openContext = canvas.getContext.bind(canvas);
    canvas.getContext = (kind, options) => openContext(kind, { ...options, powerPreference: 'high-performance' });
    const preset = new URLSearchParams(location.search).get('teste') ?? '';
    host.Start(...physicalSize(), crypto.getRandomValues(new Uint32Array(1))[0] >>> 1, matchMedia('(pointer: coarse)').matches, Math.min(screen.width, screen.height), preset);
    mostPixels = host.MostPixels;
    loading.hidden = true;
    if (isQa) document.title = `QA - ${document.title}`; // opening the window has just set it
    try { sessionStorage.removeItem(reloadsKey); } catch { /* nothing was counted */ }

    // Asks the browser not to throw the save away when the device is short of space. Only where that opens no question.
    if (navigator.userAgentData) navigator.storage?.persist?.().catch(() => {});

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
        const [x, y] = placeOf(event), ratio = pixelRatio();
        host.Pointer(phase, x * ratio, y * ratio, event.timeStamp, event.pointerId, event.pointerType === 'mouse');
    };
    canvas.addEventListener('pointerdown', event => {
        if (mouseHeld()) return;
        if (event.button > 0) return; // the other buttons of the mouse come below
        fingers.add(event.pointerId);
        canvas.setPointerCapture(event.pointerId);
        send(0, event);
        // Last, because holding the mouse ends the capture. Until it is held, the same click drags the camera.
        if (event.pointerType === 'mouse' && canvas.requestPointerLock) {
            const bounds = canvas.getBoundingClientRect(), ratio = pixelRatio();
            if (host.TakesMouse((event.clientX - bounds.left) * ratio, (event.clientY - bounds.top) * ratio)) takeMouse();
        }
    });
    canvas.addEventListener('pointermove', event => {
        if (fingers.has(event.pointerId)) send(1, event);
        else if (event.pointerType === 'mouse' && !mouseHeld()) send(3, event); // only passing over
        if (event.pointerType === 'mouse' && !mouseHeld()) host.MouseMoved(event.movementX, event.movementY);
    });
    for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) {
        canvas.addEventListener(type, event => {
            if (fingers.delete(event.pointerId)) send(2, event);
        });
    }
    // While held, a mouse has no place: only movement and buttons.
    document.addEventListener('mousemove', event => { if (mouseHeld()) host.MouseTurn(event.movementX, event.movementY); });
    // Every button of the mouse, held or not. The browser counts left, middle, right; the game left, right, middle. A touch also sends these.
    let touched = -Infinity;
    for (const type of ['pointerdown', 'pointerup']) addEventListener(type, event => { if (event.pointerType !== 'mouse') touched = event.timeStamp; }, true);
    const button = (event, down) => {
        if (event.timeStamp - touched < 1000 || down && !mouseHeld() && event.target !== canvas) return;
        const bounds = canvas.getBoundingClientRect(), ratio = pixelRatio();
        host.MouseButton([0, 2, 1][event.button] ?? event.button, down, (event.clientX - bounds.left) * ratio, (event.clientY - bounds.top) * ratio);
    };
    document.addEventListener('mousedown', event => button(event, true));
    document.addEventListener('mouseup', event => button(event, false));
    document.addEventListener('pointerlockchange', () => {
        for (const id of fingers) host.Pointer(2, 0, 0, performance.now(), id, true); // the click that started it is over
        fingers.clear();
        if (mouseHeld()) mouseUsed = true;
        else if (mouseWanted) { mouseUsed = false; host.MouseLost(); } // Esc
    });
    // The game must know it uses these events before the first touch.
    host.Pointer(2, 0, 0, 0, -1, true);

    addEventListener('contextmenu', event => event.preventDefault());
    addEventListener('blur', () => host.ClearInput());
    document.addEventListener('visibilitychange', () => host.ClearInput());
    // iOS ignores user-scalable=no, so pinch and scroll are stopped here too.
    for (const type of ['touchmove', 'gesturestart']) {
        document.addEventListener(type, event => { if (!box.contains(event.target)) event.preventDefault(); }, { passive: false });
    }

    startClock(canvas, fast, held, { clock: host.Clock, refreshed: host.Refreshed, draw: time => {
        try {
            // Compare with the canvas itself: Emscripten's GLFW resets it to CSS pixels when the
            // window opens and whenever the device pixel ratio changes.
            const [width, height] = physicalSize();
            if (canvas.width !== width || canvas.height !== height) host.Resize(width, height);
            return host.Frame(time);
        } catch (error) { fail(error); return null; }
    } });

    // A page out of sight draws no frames, but the friends in the room still wait for its answers. A worker's clock keeps its pace there.
    const clock = new Worker(URL.createObjectURL(new Blob(['setInterval(() => postMessage(0), 33)'], { type: 'text/javascript' })));
    clock.onmessage = () => {
        if (!document.hidden) return;
        try { host.KeepRoom(performance.now()); } catch (error) { fail(error); }
    };
}

start().catch(error => {
    // The graphics may also be lost between the trial and the first picture.
    const gl = canvas.getContext('webgl');
    if (loading.hidden || gl && !gl.isContextLost() || !reloadForGraphics()) fail(error);
});
