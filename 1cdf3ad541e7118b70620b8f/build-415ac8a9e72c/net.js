// Connects the phones of a co-op room. The meeting service (PeerServer protocol) only passes the first messages along;
// after that everything goes straight from one phone to the other over WebRTC.

const prefix = 'monstro-de-dados-2-';
const Kind = { open: 0, joined: 1, left: 2, data: 3, failed: 4, step: 5, path: 6 };
let emit = () => {};
let current = null; // the room being hosted or joined
let nextPeer = 1;

const random = () => Array.from(crypto.getRandomValues(new Uint8Array(12)), b => b.toString(36)).join('').slice(0, 16);

/** The browser tries every way at once and prefers the shortest: the local network, then the internet, then a relay. */
async function iceServers(config) {
    const list = [];
    for (const { urls: text, username, credential, secret } of config.iceServers) {
        if (!text) continue;
        const urls = text.split(',').map(u => u.trim());
        if (secret) list.push({ urls, ...await passFor(secret) });
        else list.push(username ? { urls, username, credential } : { urls });
    }
    return list;
}

/** A relay with a shared secret takes a user name that is an expiry date, signed with that secret. */
async function passFor(secret) {
    const username = String(Math.floor(Date.now() / 1000) + 12 * 3600), text = new TextEncoder();
    const key = await crypto.subtle.importKey('raw', text.encode(secret), { name: 'HMAC', hash: 'SHA-1' }, false, ['sign']);
    const signed = new Uint8Array(await crypto.subtle.sign('HMAC', key, text.encode(username)));
    return { username, credential: btoa(String.fromCharCode(...signed)) };
}

/** Which way the data takes: 'pathLocal', 'pathInternet' or 'pathRelay'. */
async function pathOf(pc) {
    const stats = await pc.getStats(), all = [...stats.values()];
    const chosen = stats.get(all.find(s => s.type === 'transport')?.selectedCandidatePairId)
        ?? all.find(s => s.type === 'candidate-pair' && s.nominated && s.state === 'succeeded');
    const ends = [stats.get(chosen?.localCandidateId), stats.get(chosen?.remoteCandidateId)];
    if (!ends[0] || !ends[1]) return '';
    if (ends.some(e => e.candidateType === 'relay')) return 'pathRelay';
    // A browser hides local addresses, so an address it does not tell is a local one.
    const local = a => !a || a.endsWith('.local') || /^(10\.|127\.|192\.168\.|169\.254\.|172\.(1[6-9]|2\d|3[01])\.|f[cd]|fe80)/i.test(a);
    return local(ends[1].address) ? 'pathLocal' : 'pathInternet';
}

/** The line to the meeting service, opened again whenever it falls. */
class Signal {
    constructor(id, config, handlers) {
        Object.assign(this, { id, config, handlers, token: random(), closed: false, ready: false, waiting: [] });
        this.open();
    }
    open() {
        if (this.closed) return;
        const base = this.config.signalUrl.replace(/\/*$/, '/');
        let socket;
        try {
            socket = new WebSocket(`${base}peerjs?key=${encodeURIComponent(this.config.signalKey)}&id=${this.id}&token=${this.token}&version=1.5.5`);
        } catch { this.handlers.fail('net_signal'); return; }
        this.socket = socket;
        socket.onmessage = event => {
            let message;
            try { message = JSON.parse(event.data); } catch { return; }
            if (message.type === 'OPEN') {
                this.ready = true;
                this.opened = true;
                this.openedAt = Date.now();
                for (const text of this.waiting.splice(0)) socket.send(text);
                this.handlers.open?.();
            }
            else if (message.type === 'ID-TAKEN') { this.close(); this.handlers.fail('net_taken'); }
            else if (message.type === 'ERROR') { this.close(); this.handlers.fail('net_signal'); }
            else this.handlers.message(message);
        };
        socket.onclose = () => {
            this.ready = false;
            clearInterval(this.beat);
            if (this.closed) return;
            // Never let in, or thrown out right after coming in, again and again.
            if (Date.now() - (this.openedAt ?? 0) > 10000) { if (this.opened) this.failures = 0; }
            if ((!this.opened || Date.now() - this.openedAt < 10000) && ++this.failures >= 3) { this.close(); this.handlers.fail('net_signal'); return; }
            setTimeout(() => this.open(), 2000);
        };
        clearInterval(this.beat);
        this.beat = setInterval(() => { if (socket.readyState === 1) socket.send('{"type":"HEARTBEAT"}'); }, 5000);
    }
    failures = 0;
    send(type, dst, payload) {
        const text = JSON.stringify({ type, dst, payload });
        if (this.ready) this.socket.send(text);
        else this.waiting.push(text);
    }
    close() {
        this.closed = true;
        clearInterval(this.beat);
        this.socket?.close();
    }
}

/** One direct connection with two channels: one that never loses anything and one that never waits. */
class Line {
    constructor(room, peer, remote, link, servers) {
        Object.assign(this, { room, peer, remote, link, joined: false, over: false, early: [] });
        this.pc = new RTCPeerConnection({ iceServers: servers });
        // Both sides declare the channels with fixed numbers, so neither has to announce them.
        this.sure = this.pc.createDataChannel('sure', { negotiated: true, id: 0 });
        this.fast = this.pc.createDataChannel('fast', { negotiated: true, id: 1, ordered: false, maxRetransmits: 0 });
        for (const channel of [this.sure, this.fast]) {
            channel.binaryType = 'arraybuffer';
            channel.onmessage = event => { if (!this.over && event.data instanceof ArrayBuffer) emit(Kind.data, this.peer, new Uint8Array(event.data), ''); };
            channel.onopen = () => {
                if (this.joined || this.over || this.sure.readyState !== 'open' || this.fast.readyState !== 'open') return;
                this.joined = true;
                clearTimeout(this.timer);
                emit(Kind.joined, this.peer, null, '');
                this.tellPath();
            };
            channel.onclose = () => this.end();
        }
        this.pc.onicecandidate = event => { if (event.candidate) room.signal.send('CANDIDATE', remote, { candidate: event.candidate.toJSON(), type: 'data', connectionId: link }); };
        this.pc.onconnectionstatechange = () => { if (['failed', 'closed'].includes(this.pc.connectionState)) this.end(); };
        this.timer = setTimeout(() => { if (!this.joined) this.end(); }, 30000);
    }
    async tellPath() {
        // A better way may still win in the first seconds.
        for (const wait of [300, 4000]) {
            await new Promise(done => setTimeout(done, wait));
            if (this.over) return;
            const path = await pathOf(this.pc).catch(() => '');
            if (path && !this.over) emit(Kind.path, this.peer, null, path);
        }
    }
    async describe(sdp) {
        await this.pc.setRemoteDescription(sdp);
        for (const candidate of this.early.splice(0)) await this.pc.addIceCandidate(candidate).catch(() => {});
    }
    async candidate(candidate) {
        if (!this.pc.remoteDescription) this.early.push(candidate);
        else await this.pc.addIceCandidate(candidate).catch(() => {});
    }
    send(data, reliable) {
        const channel = reliable ? this.sure : this.fast;
        if (channel.readyState !== 'open' || (!reliable && channel.bufferedAmount > 65536)) return;
        try { channel.send(data); } catch { /* closing */ }
    }
    end(quiet) {
        if (this.over) return;
        this.over = true;
        clearTimeout(this.timer);
        this.room.lines.delete(this.peer);
        this.pc.close();
        if (!quiet && this.joined) emit(Kind.left, this.peer, null, '');
    }
}

function close() {
    const room = current;
    current = null;
    if (!room) return;
    room.signal.close();
    // Leaves time for a goodbye that was just sent.
    for (const line of [...room.lines.values()]) {
        const { peer } = line;
        room.lines.delete(peer);
        line.over = true;
        clearTimeout(line.timer);
        setTimeout(() => line.pc.close(), 400);
    }
}

function host(code, config) {
    close();
    const room = current = { config, lines: new Map() };
    room.signal = new Signal(prefix + code, config, {
        open: () => { if (current === room && !room.announced) { room.announced = true; emit(Kind.open, 0, null, ''); } },
        fail: reason => { if (current === room) emit(Kind.failed, 0, null, reason); },
        message: async ({ type, src, payload }) => {
            if (current !== room || !payload) return;
            try {
                if (type === 'OFFER') {
                    const servers = await iceServers(config);
                    if (current !== room || room.lines.size >= 8) return;
                    const line = new Line(room, nextPeer++, src, payload.connectionId, servers);
                    room.lines.set(line.peer, line);
                    await line.describe(payload.sdp);
                    await line.pc.setLocalDescription(await line.pc.createAnswer());
                    room.signal.send('ANSWER', src, { sdp: line.pc.localDescription.toJSON(), type: 'data', connectionId: line.link });
                } else if (type === 'CANDIDATE') {
                    // The first ones may overtake the line that is being prepared for them.
                    for (let wait = 0; wait < 20; wait++) {
                        const line = [...room.lines.values()].find(l => l.remote === src && l.link === payload.connectionId);
                        if (line) { await line.candidate(payload.candidate); return; }
                        await new Promise(done => setTimeout(done, 100));
                    }
                }
            } catch (error) { console.warn('co-op', error); }
        },
    });
}

function join(code, config) {
    const target = prefix + code;
    let room = current;
    if (room?.target !== target) {
        close();
        room = current = { config, target, lines: new Map(), expired: 0, expiredAt: 0 };
        room.signal = new Signal(random(), config, {
            // The service was lost on the way in: what was sent may be lost too.
            open: () => {
                const again = room.entered;
                room.entered = true;
                if (again && current === room && !room.answered && !room.lines.get(0)?.joined) join(code, config);
            },
            fail: reason => { if (current === room) emit(Kind.failed, 0, null, reason); },
            message: async ({ type, src, payload }) => {
                if (current !== room || src !== target) return;
                const line = room.lines.get(0);
                if (type === 'EXPIRE') {
                    // Nobody answers by that code. During a run the host may still be coming back.
                    // Whoever opened it may be in another app, sending the code: ask again a few times.
                    if (line?.joined || Date.now() - room.expiredAt < 1500) return;
                    room.expiredAt = Date.now();
                    if (++room.expired >= 5) { line?.end(true); emit(Kind.failed, 0, null, 'net_noRoom'); }
                    else setTimeout(() => { if (current === room && !room.lines.get(0)?.joined) join(code, config); }, 1500);
                    return;
                }
                if (!line || !payload || payload.connectionId !== line.link) return;
                try {
                    if (type === 'ANSWER') { room.answered = true; emit(Kind.step, 0, null, 'linking'); await line.describe(payload.sdp); }
                    else if (type === 'CANDIDATE') await line.candidate(payload.candidate);
                } catch (error) { console.warn('co-op', error); }
            },
        });
    }
    room.lines.get(0)?.end(true);
    room.answered = false;
    const turn = room.turn = (room.turn ?? 0) + 1;
    (async () => {
        try {
            const servers = await iceServers(config);
            if (current !== room || room.turn !== turn) return;
            // The names and fields are those of the PeerJS library: the public service hangs up on anything else.
            const line = new Line(room, 0, target, `dc_${random()}`, servers);
            room.lines.set(0, line);
            await line.pc.setLocalDescription(await line.pc.createOffer());
            room.signal.send('OFFER', target, { sdp: line.pc.localDescription.toJSON(), type: 'data', connectionId: line.link, label: line.link, reliable: true, serialization: 'binary' });
        } catch (error) { console.warn('co-op', error); }
    })();
}

/** @param {(kind: number, peer: number, data: Uint8Array | null, text: string) => void} deliver */
export function startNet(deliver) { emit = deliver; }

globalThis.gameNet = {
    // A page inside Claude may not open connections.
    can: () => typeof RTCPeerConnection === 'function' && typeof WebSocket === 'function' && !globalThis.claude
        && !/(^|\.)(claude\.ai|claudeusercontent\.com)$/.test(location.hostname),
    host: (code, config) => host(code, JSON.parse(config)),
    join: (code, config) => join(code, JSON.parse(config)),
    send: (peer, data, reliable) => current?.lines.get(peer)?.send(new Uint8Array(data), reliable),
    drop: peer => current?.lines.get(peer)?.end(true),
    close,
    /** The room named in the link that opened the page. */
    invited: () => /^#sala-([a-z]{5})$/i.exec(location.hash)?.[1].toUpperCase() ?? '',
    /** Hands the invitation over; true when it went to the clipboard instead of a share sheet. */
    share: (code, text) => {
        const url = `${location.href.split('#')[0]}#sala-${code}`;
        if (navigator.share && matchMedia('(pointer: coarse)').matches) { navigator.share({ text, url }).catch(() => {}); return false; }
        navigator.clipboard?.writeText(`${text} ${url}`).catch(() => {});
        return true;
    },
};
addEventListener('hashchange', () => { if (globalThis.gameNet.invited()) location.reload(); });
