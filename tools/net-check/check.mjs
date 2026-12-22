// Checks from a real network that the public services of content/network.json work, with the game's own code: the meeting
// service, and a conversation through each relay. Needs Node 22 or newer. Run by .github/workflows/net-check.yml.
import { readFileSync } from 'node:fs';
import { randomBytes } from 'node:crypto';
import { RelayLine, Relays } from '../../src/Game.Web/wwwroot/relay.js';

const file = new URL('../../content/network.json', import.meta.url);
const config = JSON.parse(readFileSync(file, 'utf8').replace(/^\s*\/\/.*$/gm, '').replace(/("(?:[^"\\]|\\.)*")|\/\/.*$/gm, (_, text) => text ?? ''));
const wait = ms => new Promise(done => setTimeout(done, ms));
const report = (name, ok, text) => { console.log(`${ok ? 'ok  ' : 'FAIL'} ${name}: ${text}`); return ok; };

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
    return report(url, back >= 28, open < 2 ? 'did not open' : `${back}/30 came back, ${Math.round(sum / Math.max(1, back))} ms there and back`);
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
    return report(config.signalUrl, got, got ? 'passes our messages on' : open < 2 ? 'did not open' : 'dropped our message');
}

const relays = await Promise.all([meeting(), ...config.relays.split(',').map(u => relay(u.trim()))]);
// One free relay out of order is no emergency; the game uses the others.
process.exit(relays[0] && relays.slice(1).some(Boolean) ? 0 : 1);
