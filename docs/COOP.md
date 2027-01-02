# Co-op 2 to 8: what is in this branch

Implemented and tested in `Game.Core.Tests`:
- Upgrade choices without pausing (per-player decisions, timeout, protection window, group portal voting), `Content/coop.json` has `decisionSafetySeconds`, `teamMaxDistance`, `teamSpawnClear`.
- 8-slot room, multiple seats per device/connection, `LocalTransport`, approval queue, kick, secret links, QR encoder, version/channel/rules handshake, remembered room through reload, version.json publishing.
- Configurable host/guest send rates (direct and relay) and byte usage per player in HUD debug.
- Deterministic `DetMath` in Game.Core and its test.
- Local seats in the room: pads join by button on the host or on a guest, disconnect gives the seat to the autopilot and reconnect takes it back; 8 colours with numbers; shared top-down camera on the local screen; team distance/carry and spawn clearance.
- Any split of the 8 seats between local seats and other devices works (8 online devices, 2 local + 6 online, 3 + 5, ..., 7 local + 1 online); the guest adds local seats in the lobby and the host allocates them as one screen.

- Local card panels: one at a time on the device, lowest local seat first, each controller walks its own panel and confirms its own card; a panel already answered waits for the host frame without showing twice.
- Desktop native online co-op on Windows/Linux (not offered to players for now, decision 132): `NativeTransport.cs` speaks the same PeerJS signaling and WebRTC data channels as `net.js` through DataChannelDotnet (MIT wrapper) and libdatachannel (MPL-2.0 native library; OpenSSL on Linux, bundled OpenSSL DLLs on Windows). TURN endpoint credentials are fetched when `turnEndpoint` is set. No new dependency on web or Switch.
- 8-player online text and local-seat hint updated.

Not finished yet:
- Automatic quality for the split view.
- Native update path on desktop (Igor asked to wait), readable clipboard invitation/QR for desktop hosts, and the public MQTT relay fallback in the native transport (direct WebRTC/TURN works; browser still has the relay fallback). Online multiplayer is web-only for now (B5 and PC online entry skipped for now).
- Version notice, publish version.json, kicked-device block list and secret rotation: done (decisions 124, 125).
- Cross-runtime checksum run on real browser/Mono/Switch devices.
- Switch controller investigation, local co-op on Switch, Switch online feasibility and shared rooms.
- Real TURN credentials: `functions/turn.js` and `network.json` `turnEndpoint` are wired (`net.js` asks for short-lived credentials when set); it still has to be deployed with `TURN_KEY_ID`/`TURN_KEY_SECRET` and measured against mobile data.
- Real-device validation: 8 pads, phone orientations/FPS, mobile data, QR scanning, Switch console.

- Group portal vote ignores Away/Idle/Downed voters: absent players neither block nor decide, returning/revived players join an open vote, autopilot-only runs resolve with the safe option (`RulesVersion` 3).

- Group 1–2 fixes (2026-12-31): version notice and publish `version.json` (124), removed devices blocked and room secret rotated (125), absent players no longer block the group portal vote (`RulesVersion` 3, 126), explicit local input owners with per-seat cards, explicit Start-hold join, local seat removal and controller reconnect/reclaim (`Protocol` 3, 127). Online multiplayer is web-only for now; B3–B5 (PC invite/QR, PC room code, native MQTT relay fallback) are skipped for now.
- Extra local seats have their own name, open character picker, ready toggle and `...` editor driven by their own controller/keyboard (128); repeated characters allowed, owner `RunRules` shared, saved per local position in `Profile.ExtraSeats`.
- The room of one device shows up to 8 places (4 upright) with the model of each controller, and each player picks character and build on their own card (147). Builds that choose the cards by themselves, 3 or 4 weapons for everybody, and the pause of one that stops all: 146, 148, 149. In a room one may also take the cards by hand, a custom build needs 6 weapons and 6 improvements before the run, and everything is open to everybody: 165. With a controller the weapons and improvements of a custom build are picked on the own card by pictures, and on a Switch the lights of each controller follow the number of its player: 152.
- Simultaneous compact card panels per local seat (129): per-seat reveal/guard/ban state, independent `Ui` focus contexts, adaptive layout for 2–8 local seats, tools reachable, single local seat keeps the old full panel. Portrait 5–8 local seats are very compact (reported with picture).
- Two local seats in third person use split screen (130): deterministic per-screen mode via lobby messages and `CommandKind.Split`; split pairs exempt from team distance/spawn clearance with safe gather when returning; two chase views, per-view HUD/cards inside own half, per-seat camera input and both-seat guest prediction; shared scenes full screen with touch and pointer isolated per half (132); duplicated shared HUD elements remain. Config `graphics.json splitDistance/splitFov/splitDivider/splitScale`, console `splitSwitch`.
- Switch local co-op (131): up to 4 local seats, no local secret crypto, online hidden, controller kind refresh, shared top-down by default (`splitSwitch=false`); single sideways Joy-Con SL/SR/rotation, handheld/detach and real-console FPS still need hardware verification.
- Review fixes (132): one person per device uses every input, seat 1 can be given back, no teleport when leaving the split (`RulesVersion` 5), controls stay for who is not choosing, version refusals before reading other protocols.
- A beaten map leads to survival or leaving in every difficulty (166, `nextMap` in `coop.json`); "Vencer e sair" in the scene and in the pause takes out only who chooses it (`RulesVersion` 8).
