// Cloudflare Pages Function: issues short-lived TURN credentials so two devices can connect when a direct way fails.
// The secret stays in the environment; the client receives only one short-lived username and password.
// Set TURN_KEY_ID and TURN_KEY_SECRET in the Pages project (Cloudflare Realtime TURN). Add a Cloudflare rate
// limiting rule for /turn if abuse becomes a problem; no credential is cached by this function.

const json = (body, status = 200) => new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json', 'cache-control': 'no-store' },
});

export async function onRequestPost({ request, env }) {
    if (!env.TURN_KEY_ID || !env.TURN_KEY_SECRET) return json({ error: 'turn_not_configured' }, 503);
    let ttl = 900;
    try {
        const body = await request.json();
        if (Number.isFinite(body?.ttl)) ttl = Math.max(60, Math.min(3600, Math.floor(body.ttl)));
    } catch { /* no body: use the default */ }
    const key = encodeURIComponent(env.TURN_KEY_ID);
    const answer = await fetch(`https://rtc.live.cloudflare.com/v1/turn/keys/${key}/credentials/generate`, {
        method: 'POST',
        headers: { authorization: `Bearer ${env.TURN_KEY_SECRET}`, 'content-type': 'application/json' },
        body: JSON.stringify({ ttl }),
    });
    if (!answer.ok) return json({ error: 'turn_unavailable' }, 502);
    const data = await answer.json().catch(() => null);
    if (!data?.iceServers?.urls) return json({ error: 'turn_bad_answer' }, 502);
    return json({ iceServers: data.iceServers, ttl });
}
