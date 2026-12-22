// Checks from a real network that the public services of content/network.json work, with the game's own code: the meeting
// service, and a conversation through each relay. Needs Node 22 or newer. Run by .github/workflows/net-check.yml.
import { readFileSync } from 'node:fs';
import { connect as secure } from 'node:tls';
import { connect as plain } from 'node:net';
import { createSocket } from 'node:dgram';
import { createHash, createHmac, randomBytes } from 'node:crypto';
import { RelayLine, Relays } from '../../src/Game.Web/wwwroot/relay.js';

const file = new URL('../../content/network.json', import.meta.url);
const config = JSON.parse(readFileSync(file, 'utf8').replace(/^\s*\/\/.*$/gm, '').replace(/("(?:[^"\\]|\\.)*")|\/\/.*$/gm, (_, text) => text ?? ''));
const wait = ms => new Promise(done => setTimeout(done, ms));
let failures = 0;
const report = (name, ok, text) => { if (!ok) failures++; console.log(`${ok ? 'ok  ' : 'FAIL'} ${name}: ${text}`); };

/** 30 messages there and back, at the pace of a run. */
async function relay(url) {
    const code = 'T' + Math.random().toString(36).slice(2), id = 'guest'.padEnd(16, '0');
    let ends = {}, back = 0, sum = 0, open = 0;
    const sent = [];
    const side = (me, peer) => new Relays(url, code, me, {
        open: () => { open++; }, note: () => {}, data: (_, __, body) => ends[me].take(body),
    });
    const host = side('host', id), guest = side(id, 'host');
    ends = {
        host: new RelayLine(host, 0, id, { lost: () => {}, data: d => ends.host.send(d, false) }),
        [id]: new RelayLine(guest, 0, 'host', { lost: () => {}, data: d => { back++; sum += performance.now() - sent[d[0]]; } }),
    };
    for (let i = 0; i < 100 && open < 2; i++) await wait(100);
    if (open === 2) for (let i = 0; i < 30; i++) { sent[i] = performance.now(); ends[id].send(new Uint8Array([i]), i % 5 === 0); await wait(50); }
    await wait(2000);
    for (const end of Object.values(ends)) end.close();
    host.close(); guest.close();
    report(url, back >= 28, open < 2 ? 'did not open' : `${back}/30 came back, ${Math.round(sum / Math.max(1, back))} ms there and back`);
}

async function meeting() {
    const id = `net-check-${randomBytes(5).toString('hex')}`;
    const socket = name => new WebSocket(`${config.signalUrl}peerjs?key=${config.signalKey}&id=${name}&token=x${name}&version=1.5.5`);
    const a = socket(id + 'a'), b = socket(id + 'b');
    let open = 0, got = false;
    for (const s of [a, b]) s.onmessage = e => { const m = JSON.parse(e.data); if (m.type === 'OPEN') open++; if (m.type === 'OFFER') got = true; };
    for (let i = 0; i < 80 && open < 2; i++) await wait(100);
    if (open === 2) b.send(JSON.stringify({ type: 'OFFER', dst: id + 'a', payload: { sdp: { type: 'offer', sdp: 'v=0\r\n' }, type: 'data', connectionId: 'dc_x', label: 'dc_x', reliable: true, serialization: 'binary' } }));
    for (let i = 0; i < 40 && !got; i++) await wait(100);
    a.close(); b.close();
    report(config.signalUrl, got, got ? 'passes our messages on' : open < 2 ? 'did not open' : 'dropped our message');
}

/** Asks a TURN relay for an address, as a browser would. */
async function turn(url, { username, credential, secret }) {
    const [, tls, host, port, tcp] = /turn(s?):([^:?]+):(\d+)(\?transport=tcp)?/.exec(url);
    const user = secret ? String(Math.floor(Date.now() / 1000) + 3600) : username;
    const pass = secret ? createHmac('sha1', secret).update(user).digest('base64') : credential;
    const attribute = (type, value) => { const b = Buffer.alloc(4 + Math.ceil(value.length / 4) * 4); b.writeUInt16BE(type); b.writeUInt16BE(value.length, 2); value.copy(b, 4); return b; };
    const packet = (body, key) => {
        const head = Buffer.concat([Buffer.from([0, 3, 0, 0, 0x21, 0x12, 0xa4, 0x42]), randomBytes(12)]);
        head.writeUInt16BE(body.length + (key ? 24 : 0), 2);
        return key ? Buffer.concat([head, body, attribute(8, createHmac('sha1', key).update(head).update(body).digest())]) : Buffer.concat([head, body]);
    };
    const udp = attribute(0x19, Buffer.from([17, 0, 0, 0]));
    const type = await new Promise(done => {
        const s = tls || tcp ? (tls ? secure : plain)({ host, port: +port, servername: host }) : createSocket('udp4');
        if (!tls && !tcp) { s.write = data => s.send(data, +port, host); s.destroy = () => {}; setTimeout(() => s.write(packet(udp)), 0); }
        let reached = !tls && !tcp ? 'no answer' : 'no connection';
        setTimeout(() => { s.destroy(); done(reached); }, 10000);
        s.on('error', e => done(e.message)).on(tls ? 'secureConnect' : 'connect', () => { reached = 'no answer'; s.write(packet(udp)); });
        s.on(tls || tcp ? 'data' : 'message', d => {
            if (d.readUInt16BE(0) === 0x103) { s.destroy(); done('gave an address'); return; }
            const found = {};
            for (let at = 20; at + 4 <= d.length; at += 4 + Math.ceil(d.readUInt16BE(at + 2) / 4) * 4) found[d.readUInt16BE(at)] = d.subarray(at + 4, at + 4 + d.readUInt16BE(at + 2));
            const error = found[9] ? found[9][2] * 100 + found[9][3] : 0;
            if (error !== 401 || s.asked) { s.destroy(); done(`refused (${error})`); return; }
            s.asked = true;
            const key = createHash('md5').update(`${user}:${found[0x14]}:${pass}`).digest();
            s.write(packet(Buffer.concat([udp, attribute(6, Buffer.from(user)), attribute(0x14, found[0x14]), attribute(0x15, found[0x15])]), key));
        });
    });
    report(url, type === 'gave an address', type);
}

await Promise.all([meeting(), ...config.relays.split(',').map(u => relay(u.trim())), ...config.iceServers.flatMap(s => s.urls.split(',').filter(u => /^turn/.test(u.trim())).map(u => turn(u.trim(), s)))]);
// TEMP
await Promise.all([..."standard.relay.metered.ca global.relay.metered.ca".split(" ").flatMap(h => [`turn:${h}:80`, `turn:${h}:443?transport=tcp`, `turns:${h}:443?transport=tcp`].map(u => turn(u, { secret: "openrelayprojectsecret" }))), ...["turn:openrelay.metered.ca:80", "turn:openrelay.metered.ca:443?transport=tcp", "turns:openrelay.metered.ca:443?transport=tcp"].map(u => turn(u, { username: "openrelayproject", credential: "openrelayproject" })), relay("wss://broker.emqx.io:8084/mqtt"), relay("wss://broker.hivemq.com:8884/mqtt"), relay("wss://test.mosquitto.org:8081/mqtt")]);
process.exit(failures ? 1 : 0);
