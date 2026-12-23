// The last way between two phones, for networks that let no direct connection through (common on mobile data): public message
// services (MQTT brokers) reached like any site. Everything is encrypted with a key made from the room code.

const text = new TextEncoder(), read = new TextDecoder();
export const idLength = 16;

/** The few parts of MQTT 3.1.1 needed here: one subscription, messages without confirmation. */
class Broker {
    constructor(url, topic, handlers) {
        Object.assign(this, { url, topic, handlers, ready: false, closed: false, rest: new Uint8Array(0) });
        this.open();
    }
    open() {
        if (this.closed) return;
        let socket;
        try { socket = new WebSocket(this.url, 'mqtt'); } catch { return; }
        this.socket = socket;
        this.rest = new Uint8Array(0);
        socket.binaryType = 'arraybuffer';
        const slow = setTimeout(() => { if (!this.ready) socket.close(); }, 10000);
        socket.onopen = () => {
            const id = `mdd2${Math.random().toString(36).slice(2, 14)}`;
            // Protocol 4 (3.1.1), a clean session, 60 s without a sign of life at most.
            this.packet(0x10, field('MQTT'), [4, 2, 0, 60], field(id));
        };
        socket.onmessage = event => { if (event.data instanceof ArrayBuffer) this.take(new Uint8Array(event.data)); };
        socket.onclose = () => {
            clearTimeout(slow);
            clearInterval(this.beat);
            this.ready = false;
            if (!this.closed) setTimeout(() => this.open(), 3000);
        };
    }
    packet(kind, ...parts) {
        if (this.socket?.readyState !== 1) return;
        const body = join(...parts), size = [];
        for (let left = body.length; size.length === 0 || left > 0; left >>= 7) size.push(left & 127 | (left > 127 ? 128 : 0));
        this.socket.send(join([kind], size, body));
    }
    publish(topic, data) { if (this.ready) this.packet(0x30, field(topic), data); }
    /** A packet may come in pieces, or several in one piece. */
    take(data) {
        this.rest = join(this.rest, data);
        for (;;) {
            let size = 0, at = 1, more = true;
            for (let shift = 0; more; shift += 7, at++) {
                if (at >= this.rest.length) return;
                if (shift > 21) { this.socket.close(); return; }
                size |= (this.rest[at] & 127) << shift;
                more = this.rest[at] > 127;
            }
            if (this.rest.length < at + size) return;
            const kind = this.rest[0] >> 4, body = this.rest.slice(at, at + size);
            this.rest = this.rest.slice(at + size);
            if (kind === 2) {
                if (body[1] !== 0) { this.socket.close(); return; }
                this.packet(0x82, [0, 1], field(this.topic), [0]);
                this.beat = setInterval(() => this.packet(0xc0), 25000);
            }
            else if (kind === 9 && !this.ready) { this.ready = true; this.handlers.open(); }
            else if (kind === 3) this.handlers.message(body.slice(2 + (body[0] << 8 | body[1])));
        }
    }
    close() {
        this.closed = true;
        clearInterval(this.beat);
        this.packet(0xe0);
        this.socket?.close();
    }
}

function join(...parts) {
    const all = new Uint8Array(parts.reduce((sum, p) => sum + p.length, 0));
    let at = 0;
    for (const p of parts) { all.set(p, at); at += p.length; }
    return all;
}
const field = value => { const bytes = text.encode(value); return join([bytes.length >> 8, bytes.length & 255], bytes); };

/**
 * All the relays of the list at once. Notes (JSON) go through every one of them; data goes through the one a line has settled on.
 * handlers: open(index), note(index, source, message), data(index, source, bytes).
 */
export class Relays {
    constructor(urls, code, me, handlers) {
        Object.assign(this, { me, handlers, brokers: [], closed: false, out: Promise.resolve(), in: Promise.resolve() });
        this.start(urls.split(',').map(u => u.trim()).filter(u => /^wss?:\/\//.test(u)), code).catch(error => console.warn('co-op relay', error));
    }
    async start(urls, code) {
        // Slow on purpose: the code is short, and this makes trying every code expensive.
        const base = await crypto.subtle.importKey('raw', text.encode(code), 'PBKDF2', false, ['deriveBits']);
        const bits = new Uint8Array(await crypto.subtle.deriveBits({ name: 'PBKDF2', hash: 'SHA-256', salt: text.encode('monstro-de-dados-2'), iterations: 200000 }, base, 384));
        this.key = await crypto.subtle.importKey('raw', bits.slice(0, 32), 'AES-GCM', false, ['encrypt', 'decrypt']);
        this.root = `mdd2/${Array.from(bits.slice(32), b => b.toString(16).padStart(2, '0')).join('')}/`;
        if (this.closed) return;
        this.brokers = urls.map((url, index) => new Broker(url, this.root + this.me, {
            open: () => this.handlers.open(index),
            message: sealed => { this.in = this.in.then(() => this.receive(index, sealed)).catch(() => { /* not from this room */ }); },
        }));
    }
    get alive() { return this.brokers.some(b => b.ready); }
    async receive(index, sealed) {
        const plain = new Uint8Array(await crypto.subtle.decrypt({ name: 'AES-GCM', iv: sealed.slice(0, 12) }, this.key, sealed.slice(12)));
        if (this.closed) return;
        const source = read.decode(plain.slice(1, 1 + idLength)).trim(), body = plain.slice(1 + idLength);
        if (plain[0] === 0) this.handlers.note(index, source, JSON.parse(read.decode(body)));
        else this.handlers.data(index, source, body);
    }
    /** Encrypting takes a moment and must not change the order. */
    push(index, to, kind, body) {
        const plain = join([kind], text.encode(this.me.padEnd(idLength)), body);
        this.out = this.out.then(async () => {
            if (!this.brokers.some((b, i) => b.ready && (index < 0 || i === index))) return;
            const iv = crypto.getRandomValues(new Uint8Array(12));
            const sealed = join(iv, new Uint8Array(await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, this.key, plain)));
            this.brokers.forEach((b, i) => { if (index < 0 || i === index) b.publish(this.root + to, sealed); });
        }).catch(error => console.warn('co-op relay', error));
    }
    /** To every relay when index is negative. */
    note(index, to, message) { this.push(index, to, 0, text.encode(JSON.stringify(message))); }
    data(index, to, body) { this.push(index, to, 1, body); }
    close() {
        this.closed = true;
        // Leaves time for a goodbye that was just sent.
        setTimeout(() => this.brokers.forEach(b => b.close()), 400);
    }
}

/** One conversation through one relay: keeps the order of what must arrive and repeats it until it is confirmed. */
export class RelayLine {
    constructor(relays, index, to, handlers) {
        Object.assign(this, { relays, index, to, handlers, sent: 0, expected: 0, unsure: new Map(), early: new Map(), quick: [], heardAt: Date.now() });
        // Small messages travel together, which is kinder to a service shared with others.
        this.pace = setInterval(() => this.flush(), 50);
        this.care = setInterval(() => {
            for (const [number, data] of this.unsure) this.put(1, number, data);
            this.put(2, this.expected);
            if (Date.now() - this.heardAt > 12000) this.handlers.lost();
        }, 1500);
    }
    put(kind, number, data = []) {
        const head = new Uint8Array(5);
        head[0] = kind;
        new DataView(head.buffer).setUint32(1, number);
        this.relays.data(this.index, this.to, join(head, data));
    }
    send(data, reliable) {
        if (!reliable) { this.quick.push(data); if (this.quick.length > 12) this.quick.shift(); return; }
        this.flush();
        this.unsure.set(this.sent, data);
        this.put(1, this.sent++, data);
    }
    flush() {
        if (this.quick.length === 0) return;
        this.put(0, 0, join(...this.quick.flatMap(d => [[d.length >> 8, d.length & 255], d])));
        this.quick = [];
    }
    take(body) {
        this.heardAt = Date.now();
        const number = new DataView(body.buffer, body.byteOffset).getUint32(1), data = body.slice(5);
        if (body[0] === 0) {
            for (let at = 0; at + 2 <= data.length;) {
                const size = data[at] << 8 | data[at + 1];
                this.handlers.data(data.slice(at + 2, at + 2 + size));
                at += 2 + size;
            }
        } else if (body[0] === 1) {
            if (number >= this.expected && number < this.expected + 1000) this.early.set(number, data);
            for (let next; (next = this.early.get(this.expected)); this.expected++) { this.early.delete(this.expected); this.handlers.data(next); }
            this.put(2, this.expected);
        } else for (const known of this.unsure.keys()) if (known < number) this.unsure.delete(known);
    }
    close() { clearInterval(this.pace); clearInterval(this.care); }
}
