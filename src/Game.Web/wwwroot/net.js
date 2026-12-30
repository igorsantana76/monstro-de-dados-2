// Connects the phones of a co-op room. The meeting service (PeerServer protocol) only passes the first messages along;
// after that everything goes straight from one phone to the other over WebRTC, or through a relay (relay.js) where no direct way opens.

import { idLength, RelayLine, Relays } from './relay.js';

const prefix = () => 'monstro-de-dados-2-' + (globalThis.gameChannel?.isQa?.() ? 'qa-' : ''), hostTopic = 'host';
const Kind = { open: 0, joined: 1, left: 2, data: 3, failed: 4, step: 5, path: 6 };
let emit = () => {};
let current = null; // the room being hosted or joined
let nextPeer = 1;

const random = () => Array.from(crypto.getRandomValues(new Uint8Array(12)), b => b.toString(36)).join('').slice(0, 16);

/** The browser tries every way at once and prefers the shortest: the local network, then the internet, then a TURN relay if there is one. */
function iceServers(config) {
    return config.iceServers.filter(s => s.urls).map(s => {
        const urls = s.urls.split(',').map(u => u.trim());
        return s.username ? { urls, username: s.username, credential: s.credential } : { urls };
    });
}

function addServer(list, server) {
    if (!server?.urls) return;
    const urls = Array.isArray(server.urls) ? server.urls : String(server.urls).split(',').map(u => u.trim()).filter(Boolean);
    if (urls.length === 0) return;
    list.push(server.username ? { urls, username: server.username, credential: server.credential } : { urls });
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

/**
 * One friend. The direct connection is tried first, with two channels: one that never loses anything and one that never waits.
 * If it does not open in time, the line moves to a relay where both have already met.
 */
class Line {
    constructor(room, peer, remote, link) {
        Object.assign(this, { room, peer, remote, link, joined: false, over: false, early: [], ways: [], relay: null, startedAt: Date.now() });
        this.pc = new RTCPeerConnection({ iceServers: room.servers });
        // Both sides declare the channels with fixed numbers, so neither has to announce them.
        this.sure = this.pc.createDataChannel('sure', { negotiated: true, id: 0 });
        this.fast = this.pc.createDataChannel('fast', { negotiated: true, id: 1, ordered: false, maxRetransmits: 0 });
        for (const channel of [this.sure, this.fast]) {
            channel.binaryType = 'arraybuffer';
            channel.onmessage = event => { if (!this.over && event.data instanceof ArrayBuffer) emit(Kind.data, this.peer, new Uint8Array(event.data), ''); };
            channel.onopen = () => {
                if (this.joined || this.over || this.sure.readyState !== 'open' || this.fast.readyState !== 'open') return;
                this.enter();
                this.tellPath();
            };
            channel.onclose = () => this.noDirect();
        }
        this.pc.onicecandidate = event => { if (event.candidate) room.tell('CANDIDATE', remote, { candidate: event.candidate.toJSON(), type: 'data', connectionId: link }); };
        this.pc.onconnectionstatechange = () => { if (['failed', 'closed'].includes(this.pc.connectionState)) this.noDirect(); };
        this.timer = setTimeout(() => { if (!this.joined) this.end(); }, 40000);
        if (!room.isHost) this.patience = setTimeout(() => { this.impatient = true; this.tryRelay(); }, (room.relayed ? 1.5 : room.config.relayAfterSeconds) * 1000); // no second wait for what already failed once
    }
    enter() {
        if (this.joined) return;
        this.joined = true;
        clearTimeout(this.timer);
        clearTimeout(this.patience);
        emit(Kind.joined, this.peer, null, '');
    }
    /** The direct way is closed. Before anybody came in, a relay may still do. */
    noDirect() {
        if (this.relay || this.over) return;
        if (this.joined) { this.end(); return; }
        this.impatient = true;
        this.tryRelay();
    }
    /** A guest moves to a relay where the host answered: the first in the list, which has the best ones first. */
    tryRelay() {
        if (this.room.isHost || this.joined || this.over || this.relay || this.ways.length === 0) return;
        this.useRelay(Math.min(...this.ways));
    }
    useRelay(index) {
        if (this.relay || this.over) return;
        this.relay = new RelayLine(this.room.relays, index, this.remoteTopic, {
            data: data => { if (!this.over) emit(Kind.data, this.peer, data, ''); },
            lost: () => this.end(),
        });
        this.room.relayed = true;
        this.pc.close();
        // The sign of life also tells the host that this line is in use, in case the first one is lost.
        if (!this.room.isHost) {
            const use = () => this.room.relays.note(index, this.remoteTopic, { type: 'USE', payload: { connectionId: this.link } });
            use();
            this.using = setInterval(use, 2000);
        }
        this.enter();
        emit(Kind.path, this.peer, null, 'pathRelay');
    }
    get remoteTopic() { return this.room.isHost ? this.remote : hostTopic; }
    async tellPath() {
        // A better way may still win in the first seconds.
        for (const wait of [300, 4000]) {
            await new Promise(done => setTimeout(done, wait));
            if (this.over || this.relay) return;
            const path = await pathOf(this.pc).catch(() => '');
            if (path && !this.over && !this.relay) emit(Kind.path, this.peer, null, path);
        }
    }
    async describe(sdp) {
        // The same description comes by every way that works.
        if (this.described || this.relay) return;
        this.described = true;
        await this.pc.setRemoteDescription(sdp);
        for (const candidate of this.early.splice(0)) await this.pc.addIceCandidate(candidate).catch(() => {});
    }
    async candidate(candidate) {
        if (this.relay) return;
        if (!this.pc.remoteDescription) this.early.push(candidate);
        else await this.pc.addIceCandidate(candidate).catch(() => {});
    }
    send(data, reliable) {
        if (this.relay) { this.relay.send(data, reliable); return; }
        const channel = reliable ? this.sure : this.fast;
        if (channel.readyState !== 'open' || (!reliable && channel.bufferedAmount > 65536)) return;
        try { channel.send(data); } catch { /* closing */ }
    }
    /** Stops the clocks and says goodbye where nobody would notice the silence. */
    release() {
        this.over = true;
        for (const clock of [this.timer, this.patience]) clearTimeout(clock);
        clearInterval(this.using);
        this.room.lines.delete(this.peer);
        if (this.relay) {
            this.relay.close();
            this.room.relays.note(this.relay.index, this.remoteTopic, { type: 'GONE', payload: { connectionId: this.link } });
        }
    }
    end(quiet) {
        if (this.over) return;
        this.release();
        this.pc.close();
        if (!quiet && this.joined) emit(Kind.left, this.peer, null, '');
    }
}

/** A room, hosted or joined, with every way to meet: the meeting service and all the relays, used at the same time. */
class Room {
    constructor(isHost, code, config) {
        Object.assign(this, { isHost, code, config, target: prefix() + code, lines: new Map(), servers: iceServers(config), expired: 0, expiredAt: 0 });
        // Short-lived TURN credentials from our own endpoint; public servers stay as fallback.
        this.serversReady = config.turnEndpoint
            ? fetch(config.turnEndpoint, { method: 'POST', headers: { 'content-type': 'application/json' }, body: '{"ttl":900}' })
                .then(answer => answer.ok ? answer.json() : null)
                .then(data => { const s = data?.iceServers; if (Array.isArray(s)) s.forEach(one => addServer(this.servers, one)); else addServer(this.servers, s); })
                .catch(() => {})
            : Promise.resolve();
        this.id = isHost ? this.target : random().padEnd(idLength, '0');
        this.signal = new Signal(this.id, config, {
            open: () => this.met(),
            fail: reason => this.failed(reason),
            message: message => { if (message.payload || message.type === 'EXPIRE') this.hear(message); },
        });
        this.relays = new Relays(config.relays, code, isHost ? hostTopic : this.id, {
            open: index => {
                this.met();
                const line = this.lines.get(0);
                if (!isHost && line && !line.joined) this.knock(index, line);
            },
            note: (index, src, message) => { if (message?.payload) this.hear({ ...message, src: isHost ? src : this.target }, index); },
            data: (index, src, body) => {
                for (const line of this.lines.values()) if (line.relay?.index === index && (!isHost || line.remote === src)) line.relay.take(body);
            },
        });
    }
    met() {
        if (current !== this || !this.isHost || this.announced) return;
        this.announced = true;
        emit(Kind.open, 0, null, '');
    }
    failed(reason) {
        if (reason === 'net_taken') { if (current === this) emit(Kind.failed, 0, null, reason); return; }
        // The relays can introduce the phones too. Only without any of them is it over.
        setTimeout(() => { if (current === this && !this.relays.alive) emit(Kind.failed, 0, null, reason); }, 8000);
    }
    tell(type, to, payload) {
        this.signal.send(type, to, payload);
        this.relays.note(-1, this.isHost ? to : hostTopic, { type, payload });
    }
    knock(index, line) { this.relays.note(index, hostTopic, { type: 'KNOCK', payload: { connectionId: line.link } }); }
    async hear(message, way = -1) {
        if (current !== this) return;
        try { await (this.isHost ? this.hearGuest(message, way) : this.hearHost(message, way)); }
        catch (error) { console.warn('co-op', error); }
    }
    /** The host's line to a guest, made at the first word from them, whatever way it came. */
    lineOf(src, link) {
        const known = [...this.lines.values()].find(l => l.remote === src && l.link === link);
        if (known || current !== this) return known;
        for (const old of [...this.lines.values()]) if (old.remote === src && !old.joined) old.end(true);
        if (this.lines.size >= 8) return undefined;
        const line = new Line(this, nextPeer++, src, link);
        this.lines.set(line.peer, line);
        return line;
    }
    async hearGuest({ type, src, payload }, way) {
        const link = payload?.connectionId;
        if (typeof src !== 'string' || typeof link !== 'string') return;
        if (type === 'OFFER' || type === 'KNOCK') {
            await this.serversReady;
            const line = this.lineOf(src, link);
            if (!line) return;
            if (type === 'KNOCK') { this.relays.note(way, src, { type: 'HERE', payload: { connectionId: link } }); return; }
            if (line.described || line.relay) return;
            await line.describe(payload.sdp);
            await line.pc.setLocalDescription(await line.pc.createAnswer());
            this.tell('ANSWER', src, { sdp: line.pc.localDescription.toJSON(), type: 'data', connectionId: link });
            return;
        }
        if (type === 'CANDIDATE') { await this.lineOf(src, link)?.candidate(payload.candidate); return; }
        const line = [...this.lines.values()].find(l => l.remote === src && l.link === link);
        if (type === 'USE' && way >= 0) {
            if (line) line.useRelay(way);
            else this.relays.note(way, src, { type: 'GONE', payload: { connectionId: link } });
        }
        else if (type === 'GONE' && line?.relay) line.end();
    }
    async hearHost({ type, src, payload }, way) {
        if (src !== this.target) return;
        const line = this.lines.get(0);
        if (type === 'EXPIRE') {
            // Nobody answers by that code. During a run the host may still be coming back.
            // Whoever opened it may be in another app, sending the code: ask again a few times.
            if (this.answered || line?.joined || Date.now() - this.expiredAt < 1500) return;
            this.expiredAt = Date.now();
            if (++this.expired >= 5) { line?.end(true); emit(Kind.failed, 0, null, 'net_noRoom'); }
            else setTimeout(() => { if (current === this && !this.answered) this.call(); }, 1500);
            return;
        }
        if (!line || payload?.connectionId !== line.link) return;
        if (type === 'CANDIDATE') { await line.candidate(payload.candidate); return; }
        if (type === 'GONE') { if (line.relay) line.end(); return; }
        if (type !== 'ANSWER' && type !== 'HERE') return;
        if (!this.answered) { this.answered = true; emit(Kind.step, 0, null, 'linking'); }
        if (type === 'ANSWER') await line.describe(payload.sdp);
        else {
            line.ways.push(way);
            if (line.impatient) line.tryRelay();
        }
    }
    /** A guest calls the host by every way at once. */
    async call() {
        await this.serversReady;
        this.lines.get(0)?.end(true);
        this.answered = false;
        try {
            const line = new Line(this, 0, this.target, `dc_${random()}`);
            this.lines.set(0, line);
            this.knock(-1, line);
            await line.pc.setLocalDescription(await line.pc.createOffer());
            // The names and fields are those of the PeerJS library: the public service hangs up on anything else.
            this.tell('OFFER', this.target, { sdp: line.pc.localDescription.toJSON(), type: 'data', connectionId: line.link, label: line.link, reliable: true, serialization: 'binary' });
            // Whatever was said while a service was still connecting is lost there: a second round finds it ready.
            for (const wait of [2500, 5000, 10000]) {
                setTimeout(() => {
                    if (line.over || line.joined) return;
                    this.knock(-1, line);
                    if (!line.described && line.pc.localDescription) {
                        this.relays.note(-1, hostTopic, { type: 'OFFER', payload: { sdp: line.pc.localDescription.toJSON(), connectionId: line.link } });
                    }
                }, wait);
            }
        } catch (error) { console.warn('co-op', error); }
    }
    close() {
        this.signal.close();
        // Leaves time for a goodbye that was just sent.
        for (const line of [...this.lines.values()]) {
            line.release();
            setTimeout(() => line.pc.close(), 400);
        }
        this.relays.close();
    }
}

function close() {
    const room = current;
    current = null;
    room?.close();
}

function host(code, config) {
    close();
    current = new Room(true, code, config);
}

function join(code, config) {
    if (!current || current.isHost || current.code !== code) {
        close();
        current = new Room(false, code, config);
    }
    current.call();
}

/** @param {(kind: number, peer: number, data: Uint8Array | null, text: string) => void} deliver */
export function startNet(deliver) { emit = deliver; }

const roomCode = text => /^[a-z]{5}$/i.test(text ?? '') ? text.toUpperCase() : '';
const pendingKey = () => `monstro-de-dados-2-pending-room${globalThis.gameChannel?.isQa?.() ? '-qa' : ''}`;
let latestVersion = '';

globalThis.gameNet = {
    // A page inside Claude may not open connections.
    can: () => typeof RTCPeerConnection === 'function' && typeof WebSocket === 'function' && !globalThis.claude
        && !/(^|\.)(claude\.ai|claudeusercontent\.com)$/.test(location.hostname),
    host: (code, config) => host(code, JSON.parse(config)),
    join: (code, config) => join(code, JSON.parse(config)),
    send: (peer, data, reliable) => current?.lines.get(peer)?.send(new Uint8Array(data), reliable),
    drop: peer => current?.lines.get(peer)?.end(true),
    close,
    /** The room named in the link that opened the page: ?sala=XXXXX or the old #sala-XXXXX. */
    invited: () => roomCode(new URLSearchParams(location.search).get('sala')) || roomCode(/^#sala-([a-z]{5})$/i.exec(location.hash)?.[1]),
    /** The secret after # in a new link; empty for a typed code or an old link. */
    invitedSecret: () => {
        const asked = roomCode(new URLSearchParams(location.search).get('sala'));
        if (!asked || /^#sala-[a-z]{5}$/i.test(location.hash)) return '';
        const secret = location.hash.slice(1);
        return /^[A-Za-z0-9_-]{16,64}$/.test(secret) ? secret : '';
    },
    /** The full invitation for this address. */
    inviteUrl: (code, secret) => `${location.href.split(/[?#]/)[0]}?sala=${encodeURIComponent(code)}#${encodeURIComponent(secret)}`,
    /** Hands the invitation over; true when it went to the clipboard instead of a share sheet. */
    share: (code, secret, text) => {
        const url = `${location.href.split(/[?#]/)[0]}?sala=${encodeURIComponent(code)}#${encodeURIComponent(secret)}`;
        if (navigator.share && matchMedia('(pointer: coarse)').matches) { navigator.share({ text, url }).catch(() => {}); return false; }
        navigator.clipboard?.writeText(`${text} ${url}`).catch(() => {});
        return true;
    },
    /** Asks the site which build is the newest one, for the online screen. */
    refreshVersion: async () => {
        try {
            const answer = await fetch(new URL('../version.json', import.meta.url), { cache: 'no-store' });
            if (!answer.ok) return;
            const data = await answer.json();
            latestVersion = typeof data.version === 'string' ? data.version : '';
        } catch { /* offline or no file */ }
    },
    version: () => latestVersion,
    /** Remembers the room through a reload, for updating and coming back. */
    rememberRoom: (code, secret, isHost) => {
        try { sessionStorage.setItem(pendingKey(), `${code}|${secret}|${isHost ? 1 : 0}`); } catch { /* not kept */ }
    },
    rememberedRoom: () => { try { return sessionStorage.getItem(pendingKey()) ?? ''; } catch { return ''; } },
    forgetRoom: () => { try { sessionStorage.removeItem(pendingKey()); } catch { /* nothing kept */ } },
    reload: () => location.reload(),
};
addEventListener('hashchange', () => { if (globalThis.gameNet.invited()) location.reload(); });
