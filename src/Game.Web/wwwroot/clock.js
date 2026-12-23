/**
 * The clocks that say when to draw. Since version 145, Chrome on Android holds requestAnimationFrame, and whatever a page draws in it, to 60 a
 * second on a screen of 120 Hz, except while a finger moves. A worker's clock follows the screen, and a canvas whose pixels were handed over
 * (OffscreenCanvas) reaches the screen without waiting for the page. Decision 63.
 */

const Silent = 500; // milliseconds without a tick until the page's own clock takes over

/** Hands the pixels of the canvas over where the page is held back. The element stays the one to read, resize and touch. */
export function handOver(canvas) {
    // Only Chrome and its relatives have userAgentData. Computers count too: the same limit is in their Chrome, only switched off,
    // and with "desktop site" on a phone says it is one.
    if (!navigator.userAgentData || !canvas.transferControlToOffscreen) return false;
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
 * @param clock says which one, asked again at every step
 * @param refreshed told the time of each refresh of the screen, so the game knows its rate
 * @param draw draws one frame; true when it did, false when it was too soon, null when the game has stopped
 */
export function startClock(canvas, fast, { clock, refreshed, draw }) {
    const Page = 0, Free = 2;
    let ticked = -Infinity, last = 0, paging = false, spinning = false, stopped = false, awake = false, worker = null;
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
        refreshed(time);
        tick(time);
        requestAnimationFrame(page);
    };

    if (fast) {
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
        if (worker) worker.onmessage = ({ data }) => {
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
        setInterval(() => { if (!paging && !document.hidden) requestAnimationFrame(page); }, Silent);
    }
    requestAnimationFrame(page);
}
