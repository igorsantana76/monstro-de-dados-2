import { dotnet } from './_framework/dotnet.js';

const canvas = document.getElementById('canvas');
const loading = document.getElementById('loading');
const errorBox = document.getElementById('error');

/** Shows the failure on the page: a phone has no console to look at. */
function fail(error) {
    loading.hidden = true;
    errorBox.hidden = false;
    errorBox.textContent = `${error?.stack ?? error}\n\n${navigator.userAgent}`;
    console.error(error);
}

/** Canvas size in physical pixels, so one virtual pixel is a whole number of screen pixels. */
function physicalSize() {
    const ratio = window.devicePixelRatio || 1;
    return [Math.max(1, Math.round(canvas.clientWidth * ratio)), Math.max(1, Math.round(canvas.clientHeight * ratio))];
}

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

    host.Start(...physicalSize(), crypto.getRandomValues(new Uint32Array(1))[0] >>> 1);
    loading.hidden = true;

    // Audio must open inside the gesture handler itself, or Safari keeps it silent.
    const unlock = () => {
        try { host.StartAudio(); } catch (error) { fail(error); }
        removeEventListener('pointerup', unlock, true);
        removeEventListener('keydown', unlock, true);
    };
    addEventListener('pointerup', unlock, true);
    addEventListener('keydown', unlock, true);

    addEventListener('contextmenu', event => event.preventDefault());
    addEventListener('blur', () => host.ClearInput());
    document.addEventListener('visibilitychange', () => host.ClearInput());
    // iOS ignores user-scalable=no, so pinch and scroll are stopped here too.
    for (const type of ['touchmove', 'gesturestart']) {
        document.addEventListener(type, event => event.preventDefault(), { passive: false });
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
