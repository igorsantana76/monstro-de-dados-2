# Own TURN relay (work package 8)

The game joins two devices directly whenever a way exists. Mobile data often has no direct path, so a TURN relay carries the
connection. This repository includes the credential endpoint in `functions/turn.js` for Cloudflare Pages Functions, using
Cloudflare Realtime TURN (TURN is an open standard, RFC 8656):

1. Create a Cloudflare Realtime TURN key and set `TURN_KEY_ID` and `TURN_KEY_SECRET` in the Pages project environment (the
   secret never reaches the browser).
2. `POST /turn` returns `{ iceServers, ttl }` with a credential valid for 1 to 60 minutes (default 15 minutes) and
   `Cache-Control: no-store`. Add a Cloudflare rate limiting rule on `/turn` if needed; credentials are short-lived and
   the game only asks for one when it enters a room.
3. Set `turnEndpoint` in `content/network.json` to `/turn` (or the full URL of the function); public relays and ICE servers
   stay as a fallback. `net.js` fetches the short-lived credentials when a room starts. The match itself never passes
   through the Pages Function: only WebRTC bytes cross TURN.

This does not depend on the Pages migration for the code itself, but the endpoint has to be served next to the game (any
serverless function or `coturn` works). Until `turnEndpoint` is set, the game keeps using the public ICE servers and relays.
