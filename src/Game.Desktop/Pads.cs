using System.Numerics;
using Game.Engine;
using SDL;
using static SDL.SDL3;

/// <summary>The controllers of a computer, through SDL3: it knows their names, makes them vibrate and has no limit of 4. Nothing else uses it.</summary>
internal sealed unsafe class Pads : IDisposable
{
    // In the order of the web's standard gamepad; the triggers, 6 and 7, are axes.
    private static readonly SDL_GamepadButton[] s_order =
    [
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_INVALID, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_INVALID,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_STICK, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_STICK,
        SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT,
    ];

    private sealed record Opened(SDL_JoystickID Id, nint Pad, PadKind Kind, PadLook Look);

    private readonly List<Opened> _open = [];
    private readonly bool _ready;
    private int _wait;

    public Pads()
    {
        try
        {
            // The window is raylib's, so for SDL the game is always in the background.
            SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1");
            // Ctrl+C and the closing of the window stay with whoever had them.
            SDL_SetHint(SDL_HINT_NO_SIGNAL_HANDLERS, "1");
            _ready = SDL_Init(SDL_InitFlags.SDL_INIT_GAMEPAD);
            if (!_ready) Console.Error.WriteLine($"controllers off: {SDL_GetError()}");
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException) { Console.Error.WriteLine($"controllers off: {e.Message}"); }
    }

    public void Read(List<PadState> into)
    {
        if (!_ready) return;
        SDL_Event e;
        while (SDL_PollEvent(&e)) { } // nobody else empties the queue
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            if (SDL_GamepadConnected((SDL_Gamepad*)_open[i].Pad)) continue;
            SDL_CloseGamepad((SDL_Gamepad*)_open[i].Pad);
            _open.RemoveAt(i);
        }
        if (--_wait <= 0) { _wait = 30; Look(); }
        foreach (Opened one in _open)
        {
            var pad = (SDL_Gamepad*)one.Pad;
            uint buttons = 0;
            for (int b = 0; b < s_order.Length; b++)
                if (s_order[b] != SDL_GamepadButton.SDL_GAMEPAD_BUTTON_INVALID && SDL_GetGamepadButton(pad, s_order[b])) buttons |= 1u << b;
            if (Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER) > 0.5f) buttons |= 1u << 6;
            if (Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER) > 0.5f) buttons |= 1u << 7;
            into.Add(new PadState((int)one.Id, one.Kind, buttons,
                new Vector2(Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX), Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY)),
                new Vector2(Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX), Axis(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY)), Look: one.Look));

            float Axis(SDL_GamepadAxis axis) => Math.Max(-1, SDL_GetGamepadAxis(pad, axis) / 32767f);
        }
    }

    /// <summary>Opens the ones that were plugged in, twice a second at 60 FPS.</summary>
    private void Look()
    {
        int count = 0;
        SDL_JoystickID* ids = SDL_GetGamepads(&count);
        if (ids == null) return;
        for (int i = 0; i < count; i++)
        {
            SDL_JoystickID id = ids[i];
            if (_open.Exists(o => o.Id == id)) continue;
            SDL_Gamepad* pad = SDL_OpenGamepad(id);
            if (pad == null) continue;
            string name = $"{SDL_GetGamepadVendor(pad):x4} {SDL_GetGamepadProduct(pad):x4} {SDL_GetGamepadName(pad)}";
            _open.Add(new Opened(id, (nint)pad, PadState.KindOf(name), PadState.LookOf(name)));
        }
        SDL_free(ids);
    }

    public void Rumble(int id, float heavy, float light, float seconds)
    {
        if (_open.Find(o => (int)o.Id == id) is { } one)
            SDL_RumbleGamepad((SDL_Gamepad*)one.Pad, (ushort)(heavy * 65535), (ushort)(light * 65535), (uint)(seconds * 1000));
    }

    public void Dispose()
    {
        foreach (Opened one in _open) SDL_CloseGamepad((SDL_Gamepad*)one.Pad);
        _open.Clear();
        if (_ready) SDL_Quit();
    }
}
