using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// Playing with friends: the way in, the room, and what the run shows about the group.
public sealed partial class GameApp
{
    // One colour per place in the room, used for names, bars and marks on the screen edge.
    private static readonly Color[] PlayerColors =
    [
        new(255, 216, 80, 255), new(110, 210, 255, 255), new(150, 235, 120, 255), new(255, 140, 190, 255),
        new(190, 140, 255, 255), new(255, 160, 70, 255), new(90, 230, 210, 255), new(240, 236, 205, 255),
    ];

    private CoopSession? _coop;
    private int _coopRun, _coopSteps, _roomSize;
    private readonly int[] _answeredSeat = Enumerable.Repeat(-1, CoopSession.MaxPlayers).ToArray();
    private bool _coopDone, _toldSolo;
    private string _invited = "", _invitedSecret = "", _onlineNote = "", _latestVersion = "", _refusedVersion = "";
    private string _pendingRoom = "", _pendingSecret = "";
    private bool _pendingHost, _autoJoinTried, _showQr, _versionAsked;
    private int _editLocal = -1;
    private readonly LocalTransport _localNet = new();
    private readonly List<int> _localSources = [];
    private readonly List<string> _localStable = [];
    private readonly HashSet<int> _padSwallow = [];
    private readonly Dictionary<int, double> _joinHeld = [];
    private readonly HashSet<int> _joinSpent = [];
    private bool _localMode;

    /// <summary>Two local seats in split third-person views.</summary>
    private bool SplitActive
    {
        get
        {
            return SplitAllowed && InCoop && _coop is { } splitRoom && _sim is { } splitRun
                && splitRoom.LocalCount == 2 && splitRun.ScreenSize(splitRun.Local) == 2 && splitRun.IsSplit(splitRun.Screens[splitRun.Local]);
        }
    }

    /// <summary>Whether this device can draw two views at once.</summary>
    private bool SplitAllowed =>
#if SWITCH
        _content.Graphics.SplitSwitch;
#else
        true;
#endif
    private bool WantsSplit(CoopSession room) => room.LocalCount == 2 && ChaseView && SplitAllowed;

    /// <summary>A shared screen frames all the players on this device together.</summary>
    private bool SharedScreen => InCoop && _coop is { } room && _sim is { } run && run.ScreenSize(run.Local) > 1 && !SplitActive;

    /// <summary>The run on the screen belongs to the co-op room.</summary>
    private bool InCoop => _coop is not null && _sim is not null && _sim == _coop.Sim;

    private Guest Me(bool ready) => new(_profile.Name, _content.Monsters[_monster].Id, _profile.Rules(_content), ready, Builds.Resolve(_content, _profile.CoopBuild, _content.Monsters[_monster].Id), _profile.CoopWeapons, OutfitOf(_content.Monsters[_monster].Id), _profile.CoopImprovements);

    private void EnterRoom(string? room, string secret = "", string hostRoom = "", bool local = false)
    {
        ITransport transport;
        if (local) transport = _localNet;
        else if (_platform.Transport is { } online) transport = online;
        else return;
        LeaveRoom();
        if (_profile.DeviceId == 0) _profile.DeviceId = (ulong)Random.Shared.NextInt64(1, long.MaxValue);
        if (_profile.Name == "") _profile.Name = $"{_content.Text("guestName")}{_profile.DeviceId % 90 + 10}";
        Persist();
        _monster = Math.Clamp(_monster, 0, _content.Monsters.Length - 1);
        _onlineNote = "";
        _keysHere = _input.Device != Device.Pad;
        _roomSize = 1;
        _coopRun = 0;
        _showQr = false;
        _localMode = local;
        _localSources.Clear();
        _localStable.Clear();
        _padSwallow.Clear();
        _joinHeld.Clear();
        _joinSpent.Clear();
        (_editLocal, _buildPage, _draft) = (-1, false, null);
        _coop = new CoopSession(transport, _files, _content.Network, Me(false), _profile.DeviceId, local ? null : room, _workers, null,
            _platform.Version, _platform.Channel, secret, hostRoom);
        // Who opened the room with a controller is already player 1 with it, so the first button of another one joins.
        PadReader? opener = _input.Device == Device.Pad ? _input.Pad : null;
        _localSources.Add(opener?.State.Id ?? -1);
        _localStable.Add(opener?.State.Stable ?? "");
        if (room is null)
        {
            if (!RoomDifficultyOpen(_map, _difficulty)) (_map, _difficulty) = (0, 0);
            _coop.Choose(new RunSetup(_seed, _map, _difficulty, CoopSlots));
        }
        if (!local) _platform.RememberRoom(_coop.Room, _coop.Secret, room is null);
        _padSteps.Clear();
        _padWeapons.Clear();
        if (opener is not null) { _padSwallow.Add(opener.State.Id); StartPicking(_coop, 0); }
        _scene = Scene.Room;
    }

    private void LeaveRoom()
    {
        if (_coop is null) return;
        _coop.Leave();
        if (InCoop) _sim = null;
        _coop.DisposeRun();
        _coop = null;
        _localMode = false;
        _localSources.Clear();
        _localStable.Clear();
        _padSwallow.Clear();
        _joinHeld.Clear();
        _joinSpent.Clear();
        (_editLocal, _buildPage, _draft) = (-1, false, null);
        _platform.ForgetRoom();
        _versionAsked = false;
        _content = _files.Load();
        _draft = null;
        // What was open only in the room is not taken to who plays alone.
        if (!_profile.MonsterOpen(_content, _content.Monsters[_monster])) _monster = Math.Max(0, Array.FindIndex(_content.Monsters, m => _profile.MonsterOpen(_content, m)));
        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) (_map, _difficulty) = (0, 0);
    }

    private void AskUpdate()
    {
        if (!_platform.UpdatesInPlace) return;
        if (_coop is { } room)
        {
            // A host reopens the same code; a guest returns to the same room.
            _platform.RememberRoom(room.Room, room.Secret, room.IsHost);
        }
        _platform.ReloadForUpdate();
    }

    /// <summary>
    /// Called instead of <see cref="Frame"/> while the page is out of sight, as when the host sends the code in another app: the
    /// room still answers and, on the host, the run goes on for the others. Nothing is drawn.
    /// </summary>
    public void KeepRoom(double nowSeconds)
    {
        if (_coop is not { } room || !room.IsHost && room.Stage == CoopStage.Running) return;
        room.Hidden = true;
        _now = Math.Max(_now, nowSeconds);
        AdvanceCoop(default);
        room.Hidden = false;
    }

    /// <summary>Keeps the room and its run going, whatever screen is open.</summary>
    private void AdvanceCoop(InputSnapshot input)
    {
        _coopSteps = 0;
        if (_coop is null) return;
        NoteBefore();
        SyncLocalRoom(_coop);
        Span<InputSnapshot> many = stackalloc InputSnapshot[CoopSession.MaxPlayers];
        for (int i = 0; i < _coop.LocalCount && i < many.Length; i++) many[i] = LocalSeatInput(i, _scene == Scene.Play ? input : default);
        _coopSteps = _coop.AdvanceMany(_now, many[..Math.Max(1, Math.Min(_coop.LocalCount, many.Length))]);
        if (_coop.Runs != _coopRun)
        {
            _coopRun = _coop.Runs;
            if (_sim is not null && !_simOfRoom) _sim.Dispose();
            _content = _coop.Sim!.Content;
            Show(_coop.Sim);
            _simOfRoom = true;
            _coopDone = _toldSolo = _menuWas = _heldWas = _holdAsked = false;
            Array.Fill(_answeredSeat, -1);
            (_editLocal, _buildPage, _draft) = (-1, false, null);
            NoteBefore();
        }
        if (_coop.Members.Count > _roomSize && _scene == Scene.Room) Play("level");
        _roomSize = _coop.Members.Count;
        if (!InCoop) return;
        if (_coop.Solo && !_toldSolo)
        {
            _toldSolo = true;
            Say(_content.Text("net_solo"));
        }
        if ((_sim!.Outcome != Outcome.Running || _coop.Stage == CoopStage.Lobby) && !_coopDone)
        {
            _coopDone = true;
            FinishRun(_sim);
        }
        else FollowPause(_sim);
    }

    /// <summary>How a player is called on the screen: only the number when everybody is on this device, where nobody gave a name.</summary>
    private string Called(PlayerState p) => AllHere ? $"{_content.Text("player")} {p.Index + 1}" : $"{p.Index + 1} {p.Name}";

    private bool AllHere => InCoop && _coop is { IsHost: true, Secret: "" };

    private bool _menuWas, _heldWas, _holdAsked;

    /// <summary>The run stops for everybody while somebody has the pause open, and goes on for everybody when anybody closes it (decision 148).</summary>
    private void FollowPause(Simulation sim)
    {
        bool held = sim.Held >= 0, menu = _scene == Scene.Pause || MenuOverRun;
        if (held && !_heldWas)
        {
            _holdAsked = false;
            // Somebody else stopped it: the same screen opens here.
            if (!menu && _scene == Scene.Play) { _scene = Scene.Pause; menu = _menuWas = true; }
        }
        else if (!held && _heldWas)
        {
            if (menu && _menuWas) { _scene = Scene.Play; menu = false; }
            _menuWas = menu;
        }
        _heldWas = held;
        if (menu != _menuWas)
        {
            _menuWas = menu;
            _holdAsked = menu;
            _coop!.Do(_coop.Slot + (menu && _pauseBy < _coop.LocalCount ? _pauseBy : 0), new Command(CommandKind.Hold, (byte)(menu ? 1 : 0)));
        }
        // Without the stop, as while it is on its way, the cards wait for nobody and come back over this screen.
        if (menu && !held && !_holdAsked && Choosing(sim)) _scene = Scene.Play;
    }

    /// <summary>This device has a local seat with cards to answer.</summary>
    private bool Choosing(Simulation sim)
    {
        int count = InCoop ? _coop!.LocalCount : 1;
        for (int local = 0; local < count; local++) if (SeatDecisionOpen(sim, local, out _)) return true;
        return false;
    }

    /// <summary>Whether one local seat still has its decision to answer (a panel already answered waits for the host's frame).</summary>
    private bool SeatDecisionOpen(Simulation sim, int local, out Decision decision)
    {
        decision = null!;
        if (sim.Cheering || local < 0) return false;
        int index = InCoop ? _coop!.Slot + local : sim.Local;
        if (local >= _answeredSeat.Length || index < 0 || index >= sim.Players.Length) return false;
        PlayerState p = sim.Players[index];
        if (p.Decision is not { } open) return false;
        if (InCoop && p.DecisionSerial == _answeredSeat[local]) return false;
        decision = open;
        return true;
    }

    /// <summary>The first local seat with cards to answer, or -1; kept for the single-seat screen and checks.</summary>
    private int ActiveCardSeat(Simulation sim)
    {
        if (sim.Cheering) return -1;
        int count = InCoop ? _coop!.LocalCount : 1;
        for (int local = 0; local < count; local++) if (SeatDecisionOpen(sim, local, out _)) return local;
        return -1;
    }

    /// <summary>The controller that plays one local seat, or -1 for the keyboard and the touch. Alone on the device there is no owner: everything answers.</summary>
    private int LocalSeatSource(int local) => _coop is { LocalCount: > 1 } room && local >= 0 && local < room.LocalCount && local < _localSources.Count ? _localSources[local] : -1;

    /// <summary>Anything the player does besides moving: at once when alone, through the room in co-op.</summary>
    private void Do(Simulation sim, CommandKind kind, int value = 0)
    {
        if (InCoop)
        {
            int slot = sim.Player.Index, local = slot - _coop!.Slot;
            if (local >= 0 && local < _coop.LocalCount && local < _answeredSeat.Length && kind is CommandKind.Choose or CommandKind.Ban or CommandKind.Reroll or CommandKind.Skip)
                _answeredSeat[local] = sim.Player.DecisionSerial;
            _coop.Do(slot, new Command(kind, (byte)value, (byte)sim.Player.DecisionSerial));
            return;
        }
        switch (kind)
        {
            case CommandKind.Choose: sim.Choose(value); break;
            case CommandKind.Ban: sim.Ban(value); break;
            case CommandKind.Reroll: sim.Reroll(); break;
            case CommandKind.Skip: sim.Skip(); break;
            case CommandKind.GoOn: sim.GoOnPlaying(); break;
            case CommandKind.Hold: sim.Hold(sim.Player.Index, value != 0); break;
            case CommandKind.Split: sim.SetSplit(sim.Player.Index, value != 0); break;
        }
    }

    private PadReader? PadFor(int id)
    {
        if (id < 0) return null;
        foreach (PadReader pad in _input.Pads) if (pad.Present && pad.State.Id == id) return pad;
        return null;
    }

    /// <summary>Clears the per-frame suppression of a pad press that took or reclaimed a seat.</summary>
    private void BeginCoopFrame() => _padSwallow.Clear();

    private InputSnapshot LocalSeatInput(int seat, InputSnapshot fallback)
    {
        if (_coop is not { } room || seat < 0 || seat >= room.LocalCount || seat >= _localSources.Count) return seat == 0 ? fallback : default;
        int source = LocalSeatSource(seat);
        InputSnapshot snap;
        if (source < 0) snap = seat == 0 ? fallback : _input.LocalInput;
        else if (_padSwallow.Contains(source)) snap = default;
        else
        {
            PadReader? pad = PadFor(source);
            snap = pad is null ? default : new InputSnapshot(pad.Asked.Move, pad.Asked.Roll, pad.Asked.Ult);
        }
        if (SplitActive && _coop is { } splitRoom && seat < 2) snap = RotateByView(snap, _splitYaw[seat]);
        return snap;
    }

    /// <summary>The lowest local seat waiting for a controller, preferring the same stable controller when known.</summary>
    private int LostSeatFor(CoopSession room, PadState pad)
    {
        int pick = -1;
        for (int s = 0; s < room.LocalCount && s < _localSources.Count; s++)
        {
            if (_localSources[s] < 0 || !room.IsLocalAway(s) || PadFor(_localSources[s]) is not null) continue;
            if (pad.Stable != "" && s < _localStable.Count && _localStable[s] == pad.Stable) return s;
            if (pick < 0) pick = s;
        }
        return pick;
    }

    private void DropLocalArrays(int localIndex)
    {
        if (localIndex < 0) return;
        if (localIndex < _localSources.Count) _localSources.RemoveAt(localIndex);
        if (localIndex < _localStable.Count) _localStable.RemoveAt(localIndex);
        if (_editLocal >= 0 && (_editLocal == localIndex || _editLocal >= (_coop?.LocalCount ?? 0))) (_editLocal, _buildPage, _draft) = (-1, false, null);
    }

    /// <summary>A new extra local player: its remembered name and character for this local position when available and open.</summary>
    private Guest NewLocalGuest(CoopSession room, int localIndex)
    {
        CoopSeat? saved = localIndex > 0 && localIndex - 1 < _profile.ExtraSeats.Count ? _profile.ExtraSeats[localIndex - 1] : null;
        string name = CoopSession.CleanName(saved?.Name ?? "");
        if (name == "") name = $"{_content.Text("guestName")}{room.Slot + localIndex + 1}";
        string monster = _content.Monsters[Math.Clamp(_monster, 0, _content.Monsters.Length - 1)].Id;
        if (saved is { Monster.Length: > 0 } && _content.Monsters.FirstOrDefault(m => m.Id == saved.Monster) is { } found && RoomMonsterOpen(found))
            monster = saved.Monster;
        return new Guest(name, monster, _profile.Rules(_content), true, Builds.Resolve(_content, SavedBuild(localIndex), monster), saved?.Weapons ?? (localIndex == 0 ? _profile.CoopWeapons : ""), OutfitOf(monster), saved?.Improvements ?? (localIndex == 0 ? _profile.CoopImprovements : ""));
    }

    /// <summary>Saves the name and character of every extra local position, matching what the room shows now.</summary>
    private void StoreLocalSeats(CoopSession room)
    {
        int extras = Math.Max(0, room.LocalCount - 1);
        while (_profile.ExtraSeats.Count < extras) _profile.ExtraSeats.Add(new CoopSeat());
        // Those who are not here today keep their name and character for the next time.
        for (int i = 1; i < room.LocalCount && i < room.Locals.Count; i++)
            (_profile.ExtraSeats[i - 1].Name, _profile.ExtraSeats[i - 1].Monster) = (room.Locals[i].Name, room.Locals[i].Monster);
        for (int i = 0; i < room.LocalCount && i < room.Locals.Count; i++) SaveBuild(i, room.Locals[i]);
        if (room.Locals.Count > 0) _profile.Name = room.Locals[0].Name;
        if (room.Locals.Count > 0 && Array.FindIndex(_content.Monsters, m => m.Id == room.Locals[0].Monster) is var at and >= 0)
            (_monster, _profile.LastMonster) = (at, at);
        Persist();
    }

    /// <summary>Edits one of this device's local seats with the owner's rules and remembers its name/character.</summary>
    private void UpdateLocalSeat(CoopSession room, int localIndex, string? name = null, string? monster = null, bool? ready = null, string? build = null, string? weapons = null, string? improvements = null)
    {
        if (room.Stage != CoopStage.Lobby || localIndex < 0 || localIndex >= room.LocalCount || localIndex >= room.Locals.Count) return;
        Guest current = room.Locals[localIndex];
        string nextName = name is null ? current.Name : CoopSession.CleanName(name);
        if (nextName == "") nextName = current.Name;
        string nextMonster = monster ?? current.Monster;
        bool nextReady = ready ?? current.Ready;
        var guest = new Guest(nextName, nextMonster, _profile.Rules(_content), nextReady,
            build ?? (nextMonster == current.Monster ? current.Build : Builds.Resolve(_content, SavedBuild(localIndex), nextMonster)), weapons ?? current.Weapons, OutfitOf(nextMonster), improvements ?? current.Improvements);
        // A custom build still to be finished is not ready. Who has no button to say so is ready again as soon as it is.
        bool noButton = _localMode ? LocalSeatSource(localIndex) < 0 : room.IsHost && localIndex == 0;
        guest = guest with { Ready = Builds.Complete(_content, guest) && (nextReady || ready is null && noButton) };
        room.UpdateLocal(localIndex, guest);
        StoreLocalSeats(room);
    }

    private bool _keysHere; // somebody used the keyboard, the mouse or the touch in this room

    /// <summary>A controller held on Start joins as one more player; the one that had taken player 1 gives it back.</summary>
    private void HoldToJoin(PadReader pad)
    {
        CoopSession room = _coop!;
        int id = pad.State.Id;
        if (!_joinHeld.ContainsKey(id)) _joinHeld[id] = _now;
        if (_joinSpent.Contains(id) || _now - _joinHeld[id] < _content.Coop.JoinHoldSeconds) return;
        _joinSpent.Add(id);
        Join(pad);
    }

    /// <summary>One more local player with this controller, when there is a free place.</summary>
    private void Join(PadReader pad)
    {
        CoopSession room = _coop!;
        int id = pad.State.Id;
        if (room.Members.Count >= CoopSession.MaxPlayers || room.LocalCount >= LocalPlaces) return;
        if (!room.AddLocal(NewLocalGuest(room, room.LocalCount))) return;
        while (_localSources.Count < room.LocalCount - 1) { _localSources.Add(-1); _localStable.Add(""); }
        if (_localSources[0] == id)
        {
            (_localSources[0], _localStable[0]) = (-1, "");
            if (_localMode) UpdateLocalSeat(room, 0, ready: true);
        }
        _localSources.Add(id);
        _localStable.Add(pad.State.Stable);
        room.SetLocalAway(room.LocalCount - 1, false);
        _padSwallow.Add(id);
        StoreLocalSeats(room);
        room.SetLocalSplit(WantsSplit(room));
        StartPicking(room, room.LocalCount - 1);
        Play("level");
    }

    private double _swapUntil;
    private readonly HashSet<(int, int)> _swapRefused = [];

    /// <summary>
    /// Where the controllers have lights with their number, the one of player 1 becomes the first, and so on (asked for by Igor). One exchange at a time,
    /// with no button down so that none is felt twice. True while the console makes it: a controller that is missing then was not lost.
    /// </summary>
    private bool MatchLights(CoopSession room)
    {
        if (_now < _swapUntil) return true;
        if (!_platform.PadLights || !_localMode || room.Stage != CoopStage.Lobby) return false;
        for (int s = 0; s < room.LocalCount && s < _localSources.Count; s++)
        {
            int id = _localSources[s];
            if (id < 0 || id == s || _swapRefused.Contains((id, s))) continue;
            PadReader? mine = PadFor(id), other = PadFor(s);
            // The controller that is part of the console is always the first and has no lights.
            if (mine is null || mine.State.Shape == PadLook.Handheld || other?.State.Shape == PadLook.Handheld) continue;
            if (mine.State.Buttons != 0 || other is { } there && there.State.Buttons != 0) continue;
            if (!_platform.SwapPads(id, s)) { _swapRefused.Add((id, s)); continue; }
            for (int i = 0; i < _localSources.Count; i++) _localSources[i] = Now(_localSources[i]);
            foreach (HashSet<int> set in (HashSet<int>[])[_padSwallow, _joinSpent])
            {
                int[] all = [.. set.Select(Now)];
                set.Clear();
                set.UnionWith(all);
            }
            Exchange(_padSteps);
            Exchange(_padWeapons);
            _joinHeld.Clear();
            _swapUntil = _now + 0.25;
            return true;

            int Now(int old) => old == id ? s : old == s ? id : old;

            void Exchange<T>(Dictionary<int, T> by)
            {
                bool a = by.Remove(id, out T? one), b = by.Remove(s, out T? two);
                if (a) by[s] = one!;
                if (b) by[id] = two!;
            }
        }
        return false;
    }

    /// <summary>
    /// Local seats and their owners. Keyboard/mouse/touch own seat 1 until a controller takes it over with a normal
    /// button; from then on a button on any other controller joins as one more player. Holding Start (joinHoldSeconds) joins
    /// too, for who plays with the keyboard or the touch as player 1. A lost controller's seat goes to the autopilot and a button on any pad takes the first lost seat back.
    /// </summary>
    private void SyncLocalRoom(CoopSession room)
    {
        if (room.Stage is not (CoopStage.Lobby or CoopStage.Running)) return;
        if (MatchLights(room)) return;
        while (_localSources.Count < room.LocalCount) { _localSources.Add(-1); _localStable.Add(""); }
        if (_localSources.Count > room.LocalCount)
        {
            _localSources.RemoveRange(room.LocalCount, _localSources.Count - room.LocalCount);
            if (_localStable.Count > room.LocalCount) _localStable.RemoveRange(room.LocalCount, _localStable.Count - room.LocalCount);
        }
        while (_localStable.Count < _localSources.Count) _localStable.Add("");
        if (room.Stage == CoopStage.Lobby && _writing is null)
        {
            // The keyboard, the mouse or a finger was used in this room: player 1 is theirs again when they ask for it.
            bool keys = _input.KeyMenu != default, used = keys || _input.MainUsed;
            _keysHere |= used;
            if (_localSources[0] >= 0 && (keys || used && room.LocalCount == 1))
            {
                (_localSources[0], _localStable[0]) = (-1, "");
                if (_localMode) UpdateLocalSeat(room, 0, ready: true); // the keyboard and the touch choose with the buttons on the screen
            }
        }
        foreach (PadReader pad in _input.Pads)
        {
            if (!pad.Present) continue;
            int id = pad.State.Id;
            int at = _localSources.IndexOf(id);
            // Player 1 with a controller only because it was the first to press something: the keyboard and the touch are also here, so it may still join as another player.
            if (at == 0 && room.Stage == CoopStage.Lobby && _keysHere && pad.State.Down(9)) { HoldToJoin(pad); continue; }
            bool press = pad.Fresh != 0 || pad.Pressed(0) || pad.StartedPressed;
            if (at >= 0)
            {
                if (press && room.IsLocalAway(at)) room.SetLocalAway(at, false);
                if (!pad.State.Down(9)) { _joinHeld.Remove(id); _joinSpent.Remove(id); }
                continue;
            }
            if (_padSwallow.Contains(id)) continue; // its press already did something in this frame, as leaving its place
            // A controller with no seat takes a lost one first, whatever its new id.
            int lost = LostSeatFor(room, pad.State);
            if (press && lost >= 0)
            {
                _localSources[lost] = id;
                _localStable[lost] = pad.State.Stable;
                room.SetLocalAway(lost, false);
                _padSwallow.Add(id);
                Play("select");
                continue;
            }
            if (room.Stage == CoopStage.Lobby)
            {
                // Holding Start/Menu/Options always joins as one more player, a dedicated action no menu press uses.
                if (pad.State.Down(9))
                {
                    HoldToJoin(pad);
                    continue;
                }
                _joinHeld.Remove(id);
                _joinSpent.Remove(id);
                if (_writing is not null || !pad.StartedPressed && pad.Fresh is not (>= InputMap.Pad and < InputMap.Pad + 32)) continue;
                // The first controller may take over seat 1 (keyboard/mouse/touch) without creating another seat.
                if (_localSources[0] < 0)
                {
                    _localSources[0] = id;
                    _localStable[0] = pad.State.Stable;
                    _padSwallow.Add(id);
                    StartPicking(room, 0);
                    Play("select");
                }
                // Player 1 already has another controller: this one is another person. Some systems show one controller twice, with the same buttons down.
                else if (!_input.Pads.Any(o => o != pad && o.Present && (o.State.Buttons & pad.State.Buttons) != 0)) Join(pad);
            }
        }
        if (room.Stage == CoopStage.Lobby)
        {
            bool wantSplit = WantsSplit(room);
            if (room.LocalSplit != wantSplit) room.SetLocalSplit(wantSplit);
        }
        // Forget hold state of pads that went away.
        if (_joinHeld.Count > 0 || _joinSpent.Count > 0)
        {
            foreach (int id in _joinHeld.Keys.ToArray()) if (PadFor(id) is null) _joinHeld.Remove(id);
            foreach (int id in _joinSpent.ToArray()) if (PadFor(id) is null || !_joinHeld.ContainsKey(id)) _joinSpent.Remove(id);
        }
        if (room.LocalCount == 1)
        {
            // Without its controller, this person goes on with whatever else is there.
            if (_localSources[0] >= 0 && PadFor(_localSources[0]) is null) (_localSources[0], _localStable[0]) = (-1, "");
            if (room.IsLocalAway(0)) room.SetLocalAway(0, false);
            return;
        }
        for (int s = 0; s < room.LocalCount && s < _localSources.Count; s++)
        {
            int id = _localSources[s];
            if (id < 0) { if (room.IsLocalAway(s)) room.SetLocalAway(s, false); continue; }
            bool away = PadFor(id) is null;
            if (room.IsLocalAway(s) != away) room.SetLocalAway(s, away);
        }
    }

    // ---- Screens -------------------------------------------------------------------------------------------------

    private void DrawOnline()
    {
        if (!_autoJoinTried)
        {
            _autoJoinTried = true;
            if (_platform.Transport is not null && (_invited != "" || _pendingRoom != ""))
            {
                string room = _invited != "" ? _invited : _pendingRoom;
                string secret = _invited != "" ? _invitedSecret : _pendingSecret;
                bool host = _invited == "" && _pendingHost;
                _invited = ""; _pendingRoom = "";
                EnterRoom(host ? null : room, secret, host ? room : "");
                return;
            }
        }
        Backdrop(0);
        if (!_versionAsked) { _versionAsked = true; _platform.RefreshVersion(); }
        _latestVersion = _platform.LatestVersion();
        bool pageDiffers = _latestVersion != "" && !string.Equals(_platform.Version, _latestVersion, StringComparison.Ordinal);
        bool refusedOlder = _refusedVersion != "" && CoopSession.CompareVersion(_platform.Version, _refusedVersion) < 0;
        bool update = pageDiffers || refusedOlder;
        // Wide: what it is and the name on the left, the ways in on the right.
        Sheet s = OpenSheet(_content.Text("online"));
        bool wide = _view.Wide;
        int w = wide ? (s.Width - 12) / 2 : s.Width, left = s.Left, y = s.Top, row = wide ? Math.Clamp((s.Height - 2 * SectionGap - 4) / 4, 22, 28) : 30;
        bool can = _platform.Transport is not null;
        y = Explain(_content.Text(can ? "onlineText" : OperatingSystem.IsBrowser() ? "onlineBlocked" : "onlineOnlyWeb"), left, y, w, Ui.Bright) + 4;
        if (_onlineNote != "")
        {
            string note = _onlineNote;
            if (note == "net_version" && _refusedVersion != "")
            {
                int cmp = CoopSession.CompareVersion(_platform.Version, _refusedVersion);
                note = cmp < 0 ? "net_youOutdated" : cmp > 0 ? "net_hostOutdated" : "net_rules";
            }
            y = Explain(_content.Text(note), left, y, w, Ui.Gold) + 4;
        }
        if (update)
        {
            y = Explain(_content.Text(_platform.UpdatesInPlace ? "net_updateHint" : "net_updatePc"), left, y, w, Ui.Gold) + 4;
            if (_platform.UpdatesInPlace)
            {
                if (_ui.Button(left, y, w, 22, _content.Text("net_update"), Ui.Gold)) { Play("tap"); AskUpdate(); return; }
                y += 26;
            }
        }
        if (can)
        {
            if (_ui.Button(left, y, w, 22, $"{_content.Text("yourName")}: {(_profile.Name == "" ? "-" : _profile.Name)}")) AskName();
            y += 28;
        }
        if (wide) { Divide(s.Middle, s.Top, s.Height, upright: true); (left, y) = (s.Right - w, s.Top); }
        if (can)
        {
            y = Section(_content.Text("onlineFar"), left, y, w);
            if (_invited != "")
            {
                if (_ui.Button(left, y, w, row - 3, $"{_content.Text("enterRoom")} {_invited}", Ui.Gold)) { Play("tap"); string room = _invited, secret = _invitedSecret; _invited = _invitedSecret = ""; EnterRoom(room, secret); return; }
                y += row;
            }
            if (_ui.Button(left, y, w, row - 3, _content.Text("createRoom"), _invited == "" ? Ui.Gold : null)) { Play("tap"); EnterRoom(null); return; }
            y += row;
            if (_ui.Button(left, y, w, row - 3, _content.Text("typeRoom")))
            {
                Play("tap");
                AskText(_content.Text("typeRoomHint"), "", typed =>
                {
                    string code = CoopSession.CleanRoom(typed);
                    if (code == "") _onlineNote = "net_badCode";
                    else EnterRoom(code);
                });
            }
            y += row + 2;
        }
        y = Section(_content.Text("onlineNear"), left, y, w, Ui.Bright);
        if (_ui.Button(left, y, w, row - 3, _content.Text("localPlay"), Ui.Gold)) { Play("tap"); EnterRoom(null, local: true); return; }
        if (BackButton()) _onlineNote = "";
    }

    private void AskName() => AskText(_content.Text("yourName"), _profile.Name, typed =>
    {
        string name = CoopSession.CleanName(typed);
        if (name == "") return;
        _profile.Name = name;
        Persist();
        if (_coop is { Stage: CoopStage.Lobby } room && room.Slot < room.Members.Count) room.Update(Me(room.Members[room.Slot].Guest.Ready));
    });

    private void DrawRoom()
    {
        if (_coop is not { } room) { _scene = Scene.Online; return; }
        if (room.Stage == CoopStage.Closed)
        {
            string why = room.Reason;
            string other = room.OtherVersion;
            string keepRoom = room.Room, keepSecret = room.Secret;
            bool wasHost = room.IsHost;
            LeaveRoom();
            if (why == "net_removed") _platform.ForgetRoom();
            else _platform.RememberRoom(keepRoom, keepSecret, wasHost);
            _refusedVersion = other;
            _onlineNote = why;
            _scene = Scene.Online;
            return;
        }
        SyncLocalRoom(room);
        if (room.Stage == CoopStage.Lobby && _editLocal >= 0)
        {
            if (_editLocal >= room.LocalCount) (_editLocal, _buildPage, _draft) = (-1, false, null);
            else { Backdrop(0, room.Setup.Map < _content.Maps.Length ? room.Setup.Map : null); if (_buildPage) DrawBuildPage(room, _editLocal); else DrawSeatEditor(room, _editLocal); return; }
        }
        if (_localMode) { DrawLocalRoom(room); return; }
        // Wide: the people on the left, the choices on the right.
        bool wide = _view.Wide;
        Sheet s = Measure();
        bool host = room.IsHost, talking = room.Stage != CoopStage.Connecting;
        int h = _view.Height, mid = s.Middle, w = wide ? (s.Width - 12) / 2 : s.Width, from = wide ? s.Right - w : s.Left;
        const int body = 38;

        // Where everything goes. The rows of people take what the choices leave.
        int rowsTop, rowsBottom, controlsTop, monsterY, mapY = 0, diffY = 0, infoY = 0, inviteY = s.Top + (wide ? 0 : 0);
        if (wide)
        {
            int pitch = Math.Clamp((s.Height - 22) / 4, 23, 26);
            (rowsTop, rowsBottom) = (s.Top, s.Bottom);
            monsterY = s.Top + 24;
            mapY = monsterY + 2 * pitch;
            diffY = mapY + pitch;
            infoY = monsterY + 2 * pitch + 2;
            controlsTop = host ? diffY + 21 : infoY + 20;
        }
        else
        {
            rowsTop = s.Top + 25;
            if (host)
            {
                diffY = s.Bottom - 20;
                mapY = diffY - 23;
                monsterY = mapY - 46;
            }
            else
            {
                infoY = s.Bottom - 20;
                monsterY = infoY - 48;
            }
            controlsTop = monsterY - 3;
            rowsBottom = controlsTop - 3;
        }
        int shown = Math.Min(CoopSession.MaxPlayers, room.Members.Count + (room.Members.Count < CoopSession.MaxPlayers ? 1 : 0));
        int avail = Math.Max(1, rowsBottom - rowsTop), row = Math.Min(44, avail / Math.Max(1, shown));
        bool compact = row < 24;
        Span<Rectangle> bodies = stackalloc Rectangle[CoopSession.MaxPlayers];
        int seen = 0;
        if (talking && !compact) for (; seen < Math.Min(shown, room.Members.Count); seen++) bodies[seen] = new Rectangle(s.Left, rowsTop + seen * row, body, row - 2);

        Backdrop(0, room.Setup.Map < _content.Maps.Length ? room.Setup.Map : null);
        // A request or the QR code is over the room: what is below waits.
        _ui.Covered = room.Pending.Count > 0 || _showQr;
        OpenSheet($"{_content.Text("room")}  {string.Join(' ', room.Room.ToCharArray())}", windows: bodies[..seen]);
        bool leave = FootBack();
        if (leave) { Play("back"); LeaveRoom(); _scene = Scene.Online; return; }
        if (room.Stage == CoopStage.Connecting)
        {
            _font.Center(_content.Text(room.Step) + new string('.', (int)(_now * 2) % 4), mid, h / 2, Ui.Bright);
            return;
        }
        if (wide) Divide(s.Middle, s.Top, s.Height, upright: true); else Divide(s.Left, controlsTop, s.Width);
        int inviteW = room.IsHost ? (w - 4) / 2 : w;
        if (_ui.Button(from, inviteY, inviteW, 21, _content.Text("invite"), room.IsHost && room.Members.Count == 1 ? Ui.Gold : null))
        {
            Play("tap");
            if (_platform.Invite(room.Room, room.Secret, _content.Text("inviteText"))) Say(_content.Text("inviteCopied"));
        }
        if (room.IsHost && _ui.Button(from + 4 + inviteW, inviteY, w - 4 - inviteW, 21, _content.Text("net_qr"))) { Play("tap"); _showQr = true; }

        for (int i = 0; i < shown; i++)
        {
            int y = rowsTop + i * row;
            int x = compact ? s.Left : s.Left + body, innerW = s.Left + w - x;
            Raylib.DrawRectangle(x, y, Math.Max(1, innerW), Math.Max(1, row - 2), SlotFill with { A = 120 });
            Raylib.DrawRectangleLines(s.Left, y, w, Math.Max(1, row - 2), i < room.Members.Count ? PlayerColors[i] : Dim);
            if (i >= room.Members.Count)
            {
                _font.Draw(GameFont.Clip(_content.Text("freeSlot"), Math.Max(20, innerW - 8)), x + (compact ? 4 : 6), y + Math.Max(1, (row - 11) / 2), Ui.Soft);
                continue;
            }
            Guest guest = room.Members[i].Guest;
            int kind = Math.Max(0, Array.FindIndex(_content.Monsters, m => m.Id == guest.Monster));
            if (!compact) ShowHero(kind, new(s.Left + body / 2, y + row - 5), row / 40f, guest.Ready ? "walk" : "idle", 0.3f, worn: Outfit.Read(_content, guest.Monster, guest.Outfit));
            string name = guest.Name + (i == room.Slot ? $" ({_content.Text("you")})" : "");
            int localAt = i - room.Slot;
            bool localSeat = room.Owns(i) && localAt >= 0 && localAt < room.LocalCount;
            bool waitsPad = localSeat && room.IsLocalAway(localAt);
            string state = _content.Text(waitsPad ? "stateWaitPad" : i == 0 ? "hostName" : guest.Ready ? "ready" : "choosing");
            Color stateColor = waitsPad ? Ui.Soft : guest.Ready ? Ui.Gold : Ui.Soft;
            bool canKick = room.IsHost && !room.Owns(i);
            bool editable = room.Stage == CoopStage.Lobby && localSeat;
            bool canRemove = editable && localAt > 0;
            int slots = (canKick ? 1 : 0) + (editable ? 1 : 0) + (canRemove ? 1 : 0);
            int edge = s.Left + w - 20, right = s.Left + w - (slots == 0 ? 4 : 22 + 20 * (slots - 1)), stateW = GameFont.Width(state), textX = x + (compact ? 4 : 5);
            if (row >= 38)
            {
                int line1 = y + 3, line2 = y + 14, line3 = y + row - 14;
                _font.Draw(GameFont.Clip(name, Math.Max(10, right - 4 - textX)), textX, line1, PlayerColors[i]);
                _font.Draw(GameFont.Clip(_content.Monsters[kind].Name, Math.Max(10, right - textX)), textX, line2, Ui.Bright);
                string path = i == room.Slot ? room.Path : room.Members[i].Path;
                if (path != "")
                {
                    string pathText = _content.Text(path);
                    if (GameFont.Width(pathText) <= right - 4 - stateW - textX) _font.Draw(pathText, textX, line3, Ui.Soft);
                }
                _font.Draw(state, right - stateW, line3, stateColor);
            }
            else if (row >= 24)
            {
                int line1 = y + 3, line2 = y + row - 12;
                _font.Draw(GameFont.Clip(name, Math.Max(10, right - 4 - textX)), textX, line1, PlayerColors[i]);
                _font.Draw(GameFont.Clip(_content.Monsters[kind].Name, Math.Max(10, right - 4 - stateW - textX)), textX, line2, Ui.Bright);
                _font.Draw(state, right - stateW, line2, stateColor);
            }
            else
            {
                int ty = y + Math.Max(1, (row - 11) / 2);
                _font.Draw(GameFont.Clip(name, Math.Max(6, right - 4 - stateW - textX)), textX, ty, PlayerColors[i]);
                _font.Draw(state, right - stateW, ty, stateColor);
            }
            // The row buttons shrink with the row so even eight seats never overlap.
            int rowButton = Math.Clamp(row - 2, 8, 18), rowButtonY = y + Math.Max(0, (row - 2 - rowButton) / 2), slot = 0;
            if (canKick)
            {
                if (_ui.Button(edge, rowButtonY, rowButton, rowButton, _content.Text("net_kick")))
                {
                    Play("back");
                    room.Kick(i);
                    // The host's remembered invitation and QR must use the rotated secret.
                    _platform.RememberRoom(room.Room, room.Secret, true);
                    return;
                }
                slot++;
            }
            if (editable)
            {
                if (_ui.Button(edge - 20 * slot, rowButtonY, rowButton, rowButton, _content.Text("seatEdit")))
                {
                    Play("tap");
                    _editLocal = localAt;
                    _ui.Relight();
                    return;
                }
                slot++;
            }
            if (canRemove)
            {
                if (_ui.Button(edge - 20 * slot, rowButtonY, rowButton, rowButton, _content.Text("net_remove")))
                {
                    Play("back");
                    if (room.RemoveLocal(localAt))
                    {
                        DropLocalArrays(localAt);
                        StoreLocalSeats(room);
                        room.SetLocalSplit(WantsSplit(room));
                    }
                    return;
                }
            }
        }

        // A short hint in the spare room, and the temporary message instead when there is one.
        string? words = null;
        string more = _content.Text(_localSources[0] >= 0 ? "localMorePad" : "localMore");
        Color wordsColor = Ui.Soft;
        if (_now < _messageUntil) { words = _message; wordsColor = Ui.Gold; }
        else if (room.LocalCount < LocalPlaces && room.Members.Count < CoopSession.MaxPlayers) words = more;
        if (words is not null)
        {
            if (wide) Explain(words, from, controlsTop + 3, w, wordsColor, s.Bottom + 2);
            else Explain(words, s.Left, rowsTop + shown * row + 2, w, wordsColor, rowsBottom + 2);
        }

        _monster = Math.Clamp(_monster, 0, _content.Monsters.Length - 1);
        int change = Picker(monsterY, _content.Monsters[_monster].Name);
        if (change != 0)
        {
            do _monster = (_monster + change + _content.Monsters.Length) % _content.Monsters.Length;
            while (!RoomMonsterOpen(_content.Monsters[_monster]));
            UpdateLocalSeat(room, 0, monster: _content.Monsters[_monster].Id);
        }
        bool askSlots = host && _content.Coop.SlotChoices.Length > 1;
        int buildW = askSlots ? w * 3 / 5 - 2 : w;
        if (_ui.Button(from, monsterY + 23, buildW, 21, Builds.Complete(_content, room.Locals[0]) ? BuildLabel(room.Locals[0].Build, room.Locals[0].Monster) : SeatBuildName(room.Locals[0]), Builds.Complete(_content, room.Locals[0]) ? null : Ui.Gold)) { OpenBuild(0); return; }
        if (askSlots) DrawSlotChoice(from + 4 + buildW, monsterY + 23, w - 4 - buildW, 21);
        if (host)
        {
            change = Picker(mapY, _content.Maps[_map].Name);
            if (change != 0)
            {
                do _map = (_map + change + _content.Maps.Length) % _content.Maps.Length;
                while (!RoomMapOpen(_map));
            }
            if (!RoomDifficultyOpen(_map, _difficulty)) _difficulty = 0;
            string[] names = [.. Enumerable.Range(0, 3).Select(d => RoomDifficultyOpen(_map, d) ? _content.Difficulties[d].Name : "-")];
            var places = PartsFor(from, w, 2, names);
            for (int d = 0; d < 3; d++)
            {
                bool open = RoomDifficultyOpen(_map, d);
                if (_ui.Button(places[d].X, diffY, places[d].Width, 20, names[d], d == _difficulty ? Ui.Gold : null) && open) { PlayChoice(d * 2); _difficulty = d; }
            }
            room.Choose(new RunSetup(_seed, _map, _difficulty, CoopSlots));
            if (FootGo(_content.Text(room.CanStart ? "play" : room.Members.Count < 2 ? "waitFriends" : Builds.Complete(_content, room.Locals[0]) ? "waitReady" : "waitBuild"), room.CanStart ? Ui.Gold : null) && room.CanStart)
            {
                Play("start");
                room.Start();
                NewSeed(); // another map next time
            }
        }
        else
        {
            bool ready = room.Locals[0].Ready;
            string place = $"{_content.Maps[Math.Min(room.Setup.Map, _content.Maps.Length - 1)].Name} - {_content.Difficulties[Math.Min(room.Setup.Difficulty, 2)].Name}{(room.Setup.Slots > 0 ? " - " + SlotWords(room.Setup.Slots) : "")}";
            _smallFont.Draw(SmallClip(place, w), from, infoY, Ui.Bright);
            _smallFont.Draw(SmallClip(_content.Text(ready ? "waitHost" : "tapReady"), w), from, infoY + SmallLine + 1, Ui.Soft);
            if (FootGo(_content.Text(ready ? "notReady" : "ready"), ready ? null : Ui.Gold))
            {
                if (!ready && !Builds.Complete(_content, room.Locals[0])) { OpenBuild(0); EditRoomBuild(room.Locals[0]); return; }
                PlaySwitch(!ready);
                UpdateLocalSeat(room, 0, ready: !ready);
            }
        }
        _ui.Covered = false;
        if (room.Pending.Count > 0) { DrawPending(room, mid, h); return; }
        if (_showQr) { DrawQr(room, mid, h); return; }
        bool pageDiffers = _latestVersion != "" && !string.Equals(_platform.Version, _latestVersion, StringComparison.Ordinal);
        bool hostOutdated = room.IsHost && (room.HostOutdated || pageDiffers);
        if (hostOutdated)
        {
            int bw = Math.Min(w - 16, 260), bh = _platform.UpdatesInPlace ? 34 : 26;
            int bx = _view.Width / 2 - bw / 2, by = h - 26 - bh;
            Ui.Box(bx, by, bw, bh, Ui.Panel with { A = 235 }, Ui.Gold);
            string text = room.HostOutdated ? "net_newerGuest" : _platform.UpdatesInPlace ? "net_hostUpdateHint" : "net_updatePc";
            _font.Center(GameFont.Clip(_content.Text(text), bw - 8), _view.Width / 2, by + 3, Ui.Gold);
            if (_platform.UpdatesInPlace && _ui.Button(bx + 4, by + 15, bw - 8, 16, _content.Text("net_update"), Ui.Gold)) { Play("tap"); AskUpdate(); return; }
        }

        int Picker(int y, string label)
        {
            Ui.Box(from + 28, y, w - 56, 21, SlotFill with { A = 120 }, Ui.Border);
            _font.CenterIn(label, from + 28, y, w - 56, 21, Ui.Bright);
            int step = _ui.Button(from, y, 26, 21, "<") ? -1 : _ui.Button(from + w - 26, y, 26, 21, ">") ? 1 : 0;
            if (step != 0) Play("select", step * 2);
            return step;
        }
    }

    /// <summary>The editor for one local seat: its own character, name and ready state, driven only by its owner.</summary>
    private void DrawSeatEditor(CoopSession room, int local)
    {
        // Wide: the character in a window on the left, what is chosen on the right.
        Sheet s = Measure();
        bool wide = _view.Wide;
        int stand = wide ? s.Width * 2 / 5 : s.Width, standH = wide ? s.Height : Math.Clamp(s.Height - 150, 60, 130);
        int w = wide ? s.Width - stand - 12 : s.Width, from = s.Right - w, mid = from + w / 2, pitch = 27;
        var window = new Rectangle(s.Left, s.Top, stand, standH);
        Guest guest = room.Locals[local];
        int kind = Math.Max(0, Array.FindIndex(_content.Monsters, m => m.Id == guest.Monster));
        OpenSheet($"{_content.Text("player")} {room.Slot + local + 1}", PlayerColors[(room.Slot + local) % PlayerColors.Length], windows: window);
        Raylib.DrawRectangleLinesEx(window, 1, PauseLine);
        ShowHero(kind, new(s.Left + stand / 2, s.Top + standH - 12), MathF.Min(2.4f, (standH - 20) / 44f), guest.Ready ? "walk" : "idle", 0.3f, worn: Outfit.Read(_content, guest.Monster, guest.Outfit));
        int y = wide ? s.Top : s.Top + standH + 5;
        Ui.Box(from + 30, y, w - 60, 24, SlotFill with { A = 120 }, Ui.Border);
        _font.CenterIn(_content.Monsters[kind].Name, from + 30, y, w - 60, 24, Ui.Bright);
        int step = _ui.Button(from, y, 28, 24, "<") ? -1 : _ui.Button(from + w - 28, y, 28, 24, ">") ? 1 : 0;
        if (step == 0) step = _ui.Tabs(new Rectangle(from, y, 28, 24), new Rectangle(from + w - 28, y, 28, 24));
        if (step != 0)
        {
            var open = new List<MonsterDef>();
            foreach (MonsterDef m in _content.Monsters) if (RoomMonsterOpen(m)) open.Add(m);
            if (open.Count > 0)
            {
                int at = open.FindIndex(m => m.Id == guest.Monster);
                if (at < 0) at = 0;
                at = (at + step + open.Count) % open.Count;
                UpdateLocalSeat(room, local, monster: open[at].Id);
                Play("select", step * 2);
                guest = room.Locals[local];
            }
        }
        y += pitch;
        if (_ui.Button(from, y, w, 24, Builds.Complete(_content, guest) ? BuildLabel(guest.Build, guest.Monster) : SeatBuildName(guest), Builds.Complete(_content, guest) ? null : Ui.Gold)) { Play("tap"); (_buildPage, _buildFromRoom) = (true, false); _ui.Relight(); return; }
        y += pitch;
        string nameText = GameFont.Clip($"{_content.Text("yourName")}: {guest.Name}", w - 8);
        if (_ui.Button(from, y, w, 24, nameText))
        {
            Play("tap");
            AskSeatName(room, local);
        }
        y += pitch;
        if (_ui.Button(from, y, w, 24, _content.Text(guest.Ready ? "notReady" : "ready"), guest.Ready ? null : Ui.Gold))
        {
            if (!guest.Ready && !Builds.Complete(_content, guest)) { Play("tap"); (_buildPage, _buildFromRoom) = (true, false); EditRoomBuild(guest); return; }
            PlaySwitch(!guest.Ready);
            UpdateLocalSeat(room, local, ready: !guest.Ready);
        }
        y += 28;
        int owner = LocalSeatSource(local);
        string hint = _content.Text(owner >= 0 ? "seatOwnerPad" : "seatOwnerKeys");
        Explain(hint, from, y, w, bottom: s.Bottom + 2);
        if (FootBack())
        {
            Play("back");
            (_editLocal, _buildPage, _draft) = (-1, false, null);
            _ui.Relight();
        }
    }

    private void AskSeatName(CoopSession room, int local)
    {
        Guest guest = room.Locals[local];
        int source = LocalSeatSource(local);
        void Done(string typed)
        {
            string clean = CoopSession.CleanName(typed);
            if (clean != "") UpdateLocalSeat(room, local, name: clean);
        }
        if (source < 0 && _platform.HasText && _input.Device != Device.Pad)
            _platform.Ask(_content.Text("yourName"), guest.Name, Done);
        else
        {
            _writing = new Typing(_content.Text("yourName"), guest.Name, Done, source);
            _ui.Relight();
        }
    }

    /// <summary>Debug: bytes sent and received per player, so a lower send rate can be chosen from real measurements.</summary>
    private void DrawNetUsage()
    {
        if (_coop is not { } room || _sim is not { } sim) return;
        int y = _view.Height - (_view.Wide ? 24 : 90) - 11 * Math.Min(room.Members.Count, 8) - 4;
        for (int i = 0; i < room.Members.Count && i < 8; i++)
        {
            (long sent, long recv) = room.Usage(i);
            string line = string.Format(System.Globalization.CultureInfo.InvariantCulture, _content.Text("netUsage"),
                room.Members[i].Guest.Name, (sent / 1024f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), (recv / 1024f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            _font.Draw(line, 4, y, PlayerColors[i % PlayerColors.Length]);
            y += 11;
        }
    }

    private void DrawPending(CoopSession room, int mid, int h)
    {
        int count = Math.Min(room.Pending.Count, 4);
        int width = Math.Min(_view.Width - 16, 280), x = _view.Width / 2 - width / 2;
        int height = 22 + count * 24;
        int y = Math.Max(8, h / 2 - height / 2);
        Ui.Box(x, y, width, height, Ui.Panel with { A = 250 }, Ui.Gold);
        _font.Center(_content.Text("net_pending", room.Pending.Count), _view.Width / 2, y + 4, Ui.Gold);
        for (int i = 0; i < count; i++)
        {
            var p = room.Pending[i];
            int row = y + 18 + i * 24;
            _font.Draw(GameFont.Clip(p.Name, width - 118), x + 6, row + 4, Ui.Bright);
            if (_ui.Button(x + width - 112, row, 52, 18, _content.Text("net_accept"), Ui.Gold)) { Play("tap"); room.AcceptPending(i); return; }
            if (_ui.Button(x + width - 56, row, 52, 18, _content.Text("net_reject"))) { Play("back"); room.RejectPending(i); return; }
        }
    }

    private void DrawQr(CoopSession room, int mid, int h)
    {
        string url = _platform.InviteUrl(room.Room, room.Secret);
        bool[,] modules;
        try { modules = Game.Core.Net.Qr.Encode(url); }
        catch (ArgumentException) { _showQr = false; return; }
        int size = modules.GetLength(0), pad = 4, max = Math.Min(_view.Width - 24, _view.Height - 80);
        int scale = Math.Max(1, (max - pad * 2) / size);
        int side = size * scale + pad * 2, left = _view.Width / 2 - side / 2, top = Math.Max(8, (_view.Height - side) / 2 - 10);
        Ui.Box(left - 4, top - 4, side + 8, side + 34, Ui.Panel, Ui.Gold);
        Raylib.DrawRectangle(left, top, side, side, Color.White);
        for (int r = 0; r < size; r++)
        for (int c = 0; c < size; c++)
            if (modules[r, c]) Raylib.DrawRectangle(left + pad + c * scale, top + pad + r * scale, scale, scale, new Color(12, 14, 34, 255));
        _font.Center(_content.Text("net_scan"), _view.Width / 2, top + side + 6, Ui.Gold);
        _font.Center(room.Room, _view.Width / 2, top + side + 16, Ui.Bright);
        if (_ui.Button(_view.Width / 2 - 40, top + side + 26, 80, 18, _content.Text("back"))) { Play("back"); _showQr = false; }
    }
    // ---- During the run ------------------------------------------------------------------------------------------

    /// <summary>The friends: name, health and state, under the level and the bits. Returns where the next line can go.</summary>
    private int DrawGroup(Simulation sim)
    {
        int y = 34;
        foreach (PlayerState p in sim.Players)
        {
            if (p.Index == sim.Local) continue;
            Color color = PlayerColors[p.Index % PlayerColors.Length];
            _font.Draw(Called(p), 4, y, p.Away ? Ui.Soft : color);
            float health = p.Downed ? p.Rescue / sim.Content.Coop.ReviveSeconds : p.Hp / (p.Monster.MaxHp + p.Stats["maxHp"]);
            Bar(5, y + 11, 44, health, p.Downed ? Danger : new Color(100, 220, 100, 255));
            bool localLost = _coop is { } localRoom && localRoom.Owns(p.Index)
                && p.Index >= localRoom.Slot && p.Index < localRoom.Slot + localRoom.LocalCount && localRoom.IsLocalAway(p.Index - localRoom.Slot);
            string state = localLost ? "stateWaitPad" : p.Away ? "stateAway" : p.Downed ? "stateDown" : "";
            if (state != "") _font.Draw(_content.Text(state), Math.Max(54, 10 + GameFont.Width(p.Name)), y, p.Downed && !p.Away ? Danger : Ui.Soft);
            y += 16;
        }
        return y;
    }

    /// <summary>What the group is waiting for, in the middle of the screen.</summary>
    /// <param name="cards">Cards are open in this view: only what is wrong with the connection is said, in the room that they leave.</param>
    private void DrawWaiting(Simulation sim, bool cards)
    {
        int side = cards && !_drawingSplitView && (_view.Wide || _view.Width > _view.Height * 1.3f) ? (int)CompactRegion(0, 2).Width + 3 : 0;
        int mid = _view.Width / 2, y = cards ? 74 : _view.Height / 2 + 24;
        void Panel(params string[] lines)
        {
            int height = lines.Length * 11 + 8;
            int width = Math.Min(_view.Width - 28 - side * 2, 260);
            Ui.Box(mid - width / 2, y, width, height, Ui.Panel, Ui.Border);
            for (int i = 0; i < lines.Length; i++) _font.CenterWithin(lines[i], mid, y + 4 + i * 11, width - 6, i == 0 ? Ui.Gold : Ui.Bright);
        }
        if (_coop!.Silence > 1.2) { Panel(_content.Text("waitSignal"), $"{Math.Max(0, (int)(_content.Network.LostSeconds - _coop.Silence))} s"); return; }
        if (_coop.Backlog > 150) { Panel(_content.Text("catchingUp"), $"{100L * _coop.Played / (_coop.Played + _coop.Backlog)}%"); return; }
        if (sim.Cheering || cards) return;
        if (sim.GroupDecisionOpen && !Choosing(sim))
        {
            PlayerState[] slow = [.. sim.Players.Where(p => !p.Downed && !p.Away && !p.Idle && p.Decision is { Group: true } && !p.DecisionVoted)];
            if (slow.Length == 0) return;
            float left = slow.Max(p => sim.Content.Coop.DecisionSeconds - p.DecisionAge);
            Panel([_content.Text("waitChoice"), .. GameFont.Wrap(string.Join(", ", slow.Select(p => p.Name)), Math.Min(_view.Width - 40, 250)), $"{Math.Max(0, (int)MathF.Ceiling(left))} s"]);
        }
        else if (sim.Player.Downed) Panel(_content.Text("youFell"), _content.Text("youFellText"));
    }

    private void DrawTeamResult(Simulation sim, int left, int y)
    {
        _font.Center(_content.Text("team"), (left + _view.Width - 16) / 2, y, Ui.Soft);
        foreach (PlayerState p in sim.Players)
        {
            y += 12;
            _font.Draw(Called(p), left, y, PlayerColors[p.Index % PlayerColors.Length]);
            string score = $"{p.Kills} {_content.Text("killsShort")}  {(int)p.DamageBy.Values.Sum()}";
            _font.Draw(score, _view.Width - 16 - GameFont.Width(score), y, Ui.Bright);
        }
    }
}
