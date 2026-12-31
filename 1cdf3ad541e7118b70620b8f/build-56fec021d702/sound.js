/**
 * Plays the sounds away from the page's own thread. raylib mixes them on it, in buffers of 2048 samples (46 ms): every frame that takes about as long
 * leaves a hole in the sound, which weak phones do all the time. Here the browser decodes the files and mixes them on its audio thread, so the
 * game only says what to play. Decision 68.
 */

const Voices = 3; // how many times one sound can overlap itself
const Late = 0.25; // seconds that a sound may still wait for its file to be decoded
const Level = 0.6875; // what raylib leaves of a sound in the middle, so that the volumes in sounds.json mean the same on every device
const Smooth = 0.03; // seconds a change of volume takes, so that it never clicks

export function startSound() {
    let context = null, output = null, failed = false;
    const clips = new Map(), waiting = new Map(), playing = new Map(), tunes = new Map();

    const wake = () => {
        if (!context) return;
        if (document.hidden) context.suspend().catch(() => {});
        else if (context.state !== 'running') context.resume().catch(() => {}); // iOS stops it for a call; a touch brings it back
    };
    document.addEventListener('visibilitychange', wake);
    addEventListener('pointerup', wake, true);

    const source = (clip, volume, rate, loop) => {
        const node = context.createBufferSource(), gain = context.createGain();
        node.buffer = clip;
        node.playbackRate.value = rate;
        node.loop = loop;
        gain.gain.value = volume;
        node.connect(gain).connect(output);
        node.start();
        return { node, gain, since: context.currentTime };
    };

    globalThis.gameSound = {
        /** Call inside a touch. False where the browser cannot do it, and raylib plays instead. */
        open: () => {
            const Context = globalThis.AudioContext ?? globalThis.webkitAudioContext;
            if (!Context || !new Audio().canPlayType('audio/ogg; codecs=vorbis')) return false;
            // "balanced" lets a slow phone fill a longer buffer than "interactive" and still answers sooner than raylib did.
            try { context = new Context({ latencyHint: 'balanced' }); } catch { return false; }
            output = context.createGain();
            output.gain.value = Level;
            output.connect(context.destination);
            wake();
            return true;
        },
        /** A file that could not be decoded: this browser lied about the format. */
        broken: () => failed,
        load: (id, bytes) => {
            waiting.set(id, null);
            // The callbacks and not the promise, which an old Safari lacks.
            context.decodeAudioData(bytes.slice().buffer, clip => {
                const asked = waiting.get(id);
                if (!waiting.delete(id)) return; // no longer wanted
                clips.set(id, clip);
                if (asked && context.currentTime - asked.at < Late) globalThis.gameSound.play(id, asked.volume, asked.rate);
            }, () => { waiting.delete(id); failed ||= clips.size === 0; });
        },
        play: (id, volume, rate) => {
            const clip = clips.get(id);
            if (!clip) { if (waiting.has(id)) waiting.set(id, { volume, rate, at: context.currentTime }); return; }
            if (context.state !== 'running') return; // they would all sound together later
            const voices = playing.get(id) ?? [];
            playing.set(id, voices);
            if (voices.length >= Voices) voices.shift().node.stop();
            const voice = source(clip, volume, rate, false);
            voices.push(voice);
            voice.node.onended = () => { const at = voices.indexOf(voice); if (at >= 0) voices.splice(at, 1); };
        },
        /** Sets the volume of a loaded tune, which starts, without end, as soon as it is decoded. */
        tune: (id, volume) => {
            let tune = tunes.get(id);
            if (!tune) {
                const clip = clips.get(id);
                if (clip) tunes.set(id, tune = source(clip, 0, 1, true));
            }
            tune?.gain.gain.setTargetAtTime(volume, context.currentTime, Smooth);
        },
        /** Seconds into a tune, as it is heard now, or -1. */
        position: id => {
            const tune = tunes.get(id);
            if (!tune || context.state !== 'running') return -1;
            const at = context.currentTime - tune.since - (context.outputLatency || context.baseLatency || 0);
            return at < 0 ? -1 : at % tune.node.buffer.duration;
        },
        /** Stops a tune and lets go of it: decoded, one takes some 40 MB. */
        drop: id => {
            tunes.get(id)?.node.stop();
            tunes.delete(id);
            waiting.delete(id);
            clips.delete(id);
        },
        /** Milliseconds of sound that were missing since the start, or -1 where the browser does not tell. */
        lost: () => {
            const s = context?.playbackStats ?? context?.playoutStats;
            const seconds = s?.underrunDuration ?? s?.fallbackFramesDuration;
            return seconds === undefined ? -1 : 'fallbackFramesDuration' in s ? seconds : seconds * 1000;
        },
        /** Seconds the sound has played, by its own clock, which falls behind when the sound stops. */
        clock: () => context?.currentTime ?? -1,
        about: () => {
            if (!context) return 'fechado';
            const ms = seconds => seconds === undefined ? '?' : Math.round(seconds * 1000);
            return `${context.state}, ${context.sampleRate} Hz, atraso ${ms(context.baseLatency)}+${ms(context.outputLatency)} ms`;
        },
    };
}
