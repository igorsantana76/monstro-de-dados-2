/**
 * The clocks that say when to draw. Since version 145, Chrome on Android holds requestAnimationFrame, and whatever a page draws in it, to 60 a
 * second on a screen of 120 Hz, except while a finger moves. A worker's clock follows the screen, and a canvas whose pixels were handed over
 * (OffscreenCanvas) reaches the screen without waiting for the page. Decision 63. Since decision 84 that is only for whoever chose more than 60, or 40,
 * there; everybody else has the page's clock alone.
 */

const Silent = 500; // milliseconds without a tick until the page's own clock takes over
const DesktopPlatforms = ['Windows', 'macOS', 'Chrome OS', 'Chromium OS'];

/**
 * Whether the browser is one that holds the page's clock back: Chrome and its relatives on a touch screen. userAgentData exists only on
 * secure pages, so a page opened over HTTP uses the user agent instead. With "desktop site" on, a phone says it is a computer with Linux.
 */
export const holdsClock = () => {
    if (!matchMedia('(pointer: coarse)').matches) return false;
    if (navigator.userAgentData) return !DesktopPlatforms.includes(navigator.userAgentData.platform);
    const ua = navigator.userAgent;
    return /Chrome\/|Chromium\//.test(ua) && !/Windows NT|Macintosh|CrOS/.test(ua);
};

/** Hands the pixels of the canvas over. The element stays the one to read, resize and touch. */
export function handOver(canvas) {
    if (!canvas.transferControlToOffscreen) return false;
    // It cannot be taken back, so a trial says first whether 3D works this way.
    const trial = new OffscreenCanvas(1, 1).getContext('webgl');
    if (!trial) return false;
    trial.getExtension('WEBGL_lose_context')?.loseContext();
    let pixels;
    try { pixels = canvas.transferControlToOffscreen(); } catch { return false; }
    canvas.getContext = (kind, options) => pixels.getContext(kind, options);
    for (const side of ['width', 'height']) {
        Object.defineProperty(canvas, side, { get: () => pixels[side], set: value => { pixels[side] = value; } });
    }
    return true;
}

/**
 * Draws by the clock that the chosen frame rate needs (ClockKind in Pacing.cs): the page's own, the screen's, or none at all, one frame after
 * the other. A page cannot show more pictures than the screen does; the others are drawn and replaced.
 * @param fast the canvas was handed over, so the clock of the screen can be used
 * @param held the page's clock may be slower than the screen, whose rate a worker then finds out in the first second or two
 * @param clock says which one, asked again at every step
 * @param refreshed told the time of each refresh of the screen, so the game knows its rate
 * @param draw draws one frame; true when it did, false when it was too soon, null when the game has stopped
 */
export function startClock(canvas, fast, held, { clock, refreshed, draw }) {
    const Page = 0, Free = 2;
    let ticked = -Infinity, last = 0, paging = false, spinning = false, stopped = false, awake = false, worker = null, probing = held && !fast ? 100 : 0;
    // The clocks may cross when one takes over; time never goes back.
    const step = time => {
        last = Math.max(last, time);
        const drawn = draw(last);
        stopped ||= drawn === null;
        return drawn;
    };

    const channel = new MessageChannel();
    const point = new Uint8Array(4);
    const spin = () => {
        spinning = !stopped && !document.hidden && clock() === Free;
        if (!spinning) return;
        if (step(performance.now())) {
            // Reading one pixel waits for the graphics chip. Without it frames would pile up there, and the game would answer late.
            const gl = canvas.getContext('webgl');
            gl?.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, point);
            channel.port2.postMessage(0);
        } else if (globalThis.scheduler?.postTask) scheduler.postTask(spin, { delay: 1 }); // a limit above the screen's rate: rest until it is time
        else setTimeout(spin, 1);
    };
    channel.port1.onmessage = spin;

    const tick = time => {
        if (clock() !== Free) step(time);
        else if (!spinning) spin();
    };

    const page = time => {
        const wanted = worker !== null && clock() !== Page;
        if (wanted && !awake) { awake = true; worker.postMessage(true); }
        paging = !stopped && !(wanted && performance.now() - ticked < Silent);
        if (!paging) return;
        if (!probing) refreshed(time);
        tick(time);
        requestAnimationFrame(page);
    };

    if (fast || held) {
        // One tick at a time: those that come while the page is busy become a single one, right after it. All their
        // times are sent, so that a slow game still learns the rate of the screen. False puts it to sleep.
        const source = `let on = false, busy = false, times = [];
            const send = () => { busy = true; postMessage(times); times = []; };
            const tick = time => { if (!on) return; times.push(performance.timeOrigin + time); if (!busy) send(); requestAnimationFrame(tick); };
            onmessage = ({ data }) => {
                busy = false;
                if (!data) { on = false; times = []; }
                else if (!on) { on = true; requestAnimationFrame(tick); }
                else if (times.length) send();
            };`;
        try { worker = new Worker(URL.createObjectURL(new Blob([source], { type: 'text/javascript' }))); } catch { /* the page's clock is used */ }
        if (!worker) probing = 0;
        else if (!fast) {
            const meter = worker;
            meter.onmessage = ({ data }) => {
                data.forEach(time => refreshed(time - performance.timeOrigin));
                probing = Math.max(0, probing - data.length);
                if (probing) meter.postMessage(true); else meter.terminate();
            };
            meter.postMessage(true);
            worker = null; // never the clock of the drawing
            setTimeout(() => { probing = 0; meter.terminate(); }, 5000); // a browser whose workers have no such clock
        } else worker.onmessage = ({ data }) => {
            const wanted = !stopped && clock() !== Page;
            if (wanted) {
                ticked = performance.now();
                const times = data.map(time => time - performance.timeOrigin);
                times.forEach(refreshed);
                if (!document.hidden) tick(times.at(-1));
            }
            awake = wanted && !stopped;
            worker.postMessage(awake);
            if (!awake && !paging) requestAnimationFrame(page);
        };
        // Should the worker fall silent, the page's clock takes over.
        if (fast) setInterval(() => { if (!paging && !document.hidden) requestAnimationFrame(page); }, Silent);
    }
    requestAnimationFrame(page);
}
