# Co-op 2 to 8: what is in this branch

Implemented and tested in `Game.Core.Tests`:
- Upgrade choices without pausing (per-player decisions, timeout, protection window, group portal voting), `Content/coop.json` has `decisionSafetySeconds`, `teamMaxDistance`, `teamSpawnClear`.
- 8-slot room, multiple seats per device/connection, `LocalTransport`, approval queue, kick, secret links, QR encoder, version/channel/rules handshake, remembered room through reload, version.json publishing.
- Configurable host/guest send rates (direct and relay) and byte usage per player in HUD debug.
- Deterministic `DetMath` in Game.Core and its test.
- Local seats in the room: pads join by button, disconnect gives the seat to the autopilot and reconnect takes it back; 8 colours with numbers; shared top-down camera on the local screen; team distance/carry and spawn clearance; host local seats work in online rooms (e.g. 7 local + 1 online).

Not finished yet:
- Split screen for 2 local players in third person (package 5), automatic quality for split view.
- Card panel per local seat after the first (they currently rely on the timeout auto-choice); per-seat menu navigation.
- Guest-side multi-local rooms (4+4) and their lobby/update protocol.
- Windows/Linux native WebRTC/secure transport, native update path, cross-runtime checksum run.
- Switch controller investigation, local co-op on Switch, Switch online feasibility and shared rooms.
- Real TURN credentials: `functions/turn.js` and `network.json` `turnEndpoint` are wired (`net.js` asks for short-lived credentials when set); it still has to be deployed with `TURN_KEY_ID`/`TURN_KEY_SECRET` and measured against mobile data.
- Real-device validation: 8 pads, phone orientations/FPS, mobile data, QR scanning, Switch console.
