/**
 * The clock that says when to draw. Since version 145, Chrome on Android holds requestAnimationFrame, and whatever a page draws in it, to 60 a
 * second on a screen of 120 Hz, except while a finger moves. A worker's clock follows the screen, and a canvas whose pixels were handed over
 * (OffscreenCanvas) reaches the screen without waiting for the page. Decision 55.
 */

const Silent = 500; // milliseconds without a tick until the page's own clock takes over

/** Hands the pixels of the canvas over where the page is held back. The element stays the one to read, resize and touch. */
export function handOver(canvas) {
    // Only Chrome and its relatives have userAgentData. The name "Android" is missing with "desktop site" on, so any touch screen counts.
    if (!navigator.userAgentData || !matchMedia('(pointer: coarse)').matches || !canvas.transferControlToOffscreen) return false;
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

/** Calls draw(time) for each refresh of the screen, until it returns false. */
export function startClock(fast, draw) {
    let ticked = -Infinity, last = 0, paging = false, stopped = false;
    // The two clocks may cross when one takes over; time never goes back.
    const step = time => { last = Math.max(last, time); stopped ||= !draw(last); };
    const page = time => {
        paging = !stopped && performance.now() - ticked >= Silent;
        if (!paging) return;
        step(time);
        requestAnimationFrame(page);
    };
    page(performance.now());
    if (!fast) return;

    // One tick at a time: those that come while a frame is being drawn become a single one, right after it.
    const source = `let busy = false, waiting = 0;
        const send = time => { busy = true; waiting = 0; postMessage(performance.timeOrigin + time); };
        onmessage = () => { busy = false; if (waiting) send(waiting); };
        const tick = time => { if (busy) waiting = time; else send(time); requestAnimationFrame(tick); };
        requestAnimationFrame(tick);`;
    let worker;
    try { worker = new Worker(URL.createObjectURL(new Blob([source], { type: 'text/javascript' }))); } catch { return; }
    worker.onmessage = ({ data }) => {
        ticked = performance.now();
        if (!document.hidden) step(data - performance.timeOrigin);
        if (stopped) worker.terminate();
        else worker.postMessage(0);
    };
    setInterval(() => { if (!paging && !document.hidden && !stopped) requestAnimationFrame(page); }, Silent);
}
