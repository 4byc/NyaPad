using NyaPad.Core;
using SDL;
using static SDL.SDL3;

namespace NyaPad.Devices;

/// <summary>Reads DualShock 4 controllers through SDL. Use from the thread that created it.</summary>
public sealed unsafe class SdlPadSource : IPadSource
{
    const ushort Sony = 0x054C;
    static readonly ushort[] DualShock4 = [0x05C4, 0x09CC, 0x0BA0]; // v1, v2, USB wireless adapter

    const uint RumbleMs = 5000;
    const ulong RumbleRefreshNs = 4_000_000_000;

    static readonly (SDL_GamepadButton From, PadButtons To)[] Buttons =
    [
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH, PadButtons.Cross),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST, PadButtons.Circle),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST, PadButtons.Square),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH, PadButtons.Triangle),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER, PadButtons.L1),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, PadButtons.R1),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_STICK, PadButtons.L3),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_STICK, PadButtons.R3),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK, PadButtons.Share),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START, PadButtons.Options),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_GUIDE, PadButtons.PS),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_TOUCHPAD, PadButtons.Touchpad),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP, PadButtons.Up),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN, PadButtons.Down),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT, PadButtons.Left),
        (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT, PadButtons.Right),
    ];

    sealed class OpenPad
    {
        public required nint Handle;
        public ulong ChangedAt; // 0 = nothing new since the last Poll
        public byte Large, Small;
        public ulong RumbleSentAt;
    }

    readonly Dictionary<uint, OpenPad> open = [];

    public event Action<PadInfo>? Connected;
    public event Action<uint>? Disconnected;

    /// <summary>Id, current state, and when SDL saw the change (same clock as <see cref="NowNs"/>).</summary>
    public event Action<uint, PadState, ulong>? StateChanged;

    /// <summary>A DS4 is there but cannot be used. The text is for the user.</summary>
    public event Action<string>? Problem;

    public ulong NowNs => SDL_GetTicksNS();

    public SdlPadSource()
    {
        // Off by default, and then input stops as soon as a game has the focus.
        SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1"u8);
        // SDL would otherwise catch Ctrl+C itself, and NyaPad would never get to restore the controller.
        SDL_SetHint(SDL_HINT_NO_SIGNAL_HANDLERS, "1"u8);
        if (!SDL_Init(SDL_InitFlags.SDL_INIT_GAMEPAD))
            throw new InvalidOperationException($"SDL failed to start: {SDL_GetError()}");
    }

    public void Poll()
    {
        SDL_Event e;
        while (SDL_PollEvent(&e))
        {
            switch (e.Type)
            {
                case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED: Open(e.gdevice.which); break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED: Close((uint)e.gdevice.which); break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION: Mark((uint)e.gaxis.which, e.gaxis.timestamp); break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
                case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP: Mark((uint)e.gbutton.which, e.gbutton.timestamp); break;
            }
        }

        foreach (var (id, pad) in open)
        {
            if (pad.ChangedAt != 0)
            {
                var at = pad.ChangedAt;
                pad.ChangedAt = 0;
                StateChanged?.Invoke(id, Read((SDL_Gamepad*)pad.Handle), at);
            }
            // SDL stops a rumble after its duration, but a game sets it once and expects it to last.
            if ((pad.Large | pad.Small) != 0 && NowNs - pad.RumbleSentAt > RumbleRefreshNs) SendRumble(pad);
        }
    }

    public void Rumble(uint id, byte large, byte small)
    {
        if (!open.TryGetValue(id, out var pad)) return;
        (pad.Large, pad.Small) = (large, small);
        SendRumble(pad);
    }

    public bool IsCharging(uint id)
    {
        if (!open.TryGetValue(id, out var pad)) return false;
        int percent;
        return SDL_GetGamepadPowerInfo((SDL_Gamepad*)pad.Handle, &percent) is SDL_PowerState.SDL_POWERSTATE_CHARGING or SDL_PowerState.SDL_POWERSTATE_CHARGED;
    }

    public void SetLight(uint id, Rgb color)
    {
        if (open.TryGetValue(id, out var pad)) SDL_SetGamepadLED((SDL_Gamepad*)pad.Handle, color.R, color.G, color.B);
    }

    public int? BatteryPercent(uint id)
    {
        if (!open.TryGetValue(id, out var pad)) return null;
        int percent;
        SDL_GetGamepadPowerInfo((SDL_Gamepad*)pad.Handle, &percent);
        return percent < 0 ? null : percent;
    }

    public void Dispose()
    {
        foreach (var pad in open.Values) SDL_CloseGamepad((SDL_Gamepad*)pad.Handle);
        open.Clear();
        SDL_Quit();
    }

    void Open(SDL_JoystickID id)
    {
        if (SDL_GetGamepadVendorForID(id) != Sony || !DualShock4.Contains(SDL_GetGamepadProductForID(id))) return;

        var name = SDL_GetGamepadNameForID(id) ?? "DualShock 4";
        string instanceId;
        try
        {
            instanceId = DevicePath.ToInstanceId(SDL_GetGamepadPathForID(id) ?? "");
        }
        catch (FormatException e)
        {
            Problem?.Invoke(L.T($"{name} can't be used: {e.Message}", $"{name} tidak bisa dipakai: {e.Message}"));
            return;
        }

        var handle = SDL_OpenGamepad(id);
        if (handle == null)
        {
            Problem?.Invoke(L.T($"{name} can't be opened: {SDL_GetError()}", $"{name} tidak bisa dibuka: {SDL_GetError()}"));
            return;
        }
        // SDL leaves the light at a blue so dim that it looks off.
        SDL_SetGamepadLED(handle, 0, 0, 255);
        open[(uint)id] = new OpenPad { Handle = (nint)handle, ChangedAt = NowNs };
        var bluetooth = SDL_GetGamepadConnectionState(handle) == SDL_JoystickConnectionState.SDL_JOYSTICK_CONNECTION_WIRELESS;
        Connected?.Invoke(new PadInfo((uint)id, name, instanceId, bluetooth));
    }

    void Close(uint id)
    {
        if (!open.Remove(id, out var pad)) return;
        SDL_CloseGamepad((SDL_Gamepad*)pad.Handle);
        Disconnected?.Invoke(id);
    }

    // Keeps the oldest change, so the measured delay is the worst one in the batch.
    void Mark(uint id, ulong timestamp)
    {
        if (open.TryGetValue(id, out var pad) && pad.ChangedAt == 0) pad.ChangedAt = timestamp;
    }

    void SendRumble(OpenPad pad)
    {
        pad.RumbleSentAt = NowNs;
        SDL_RumbleGamepad((SDL_Gamepad*)pad.Handle, (ushort)(pad.Large * 257), (ushort)(pad.Small * 257), RumbleMs);
    }

    static PadState Read(SDL_Gamepad* pad)
    {
        var buttons = PadButtons.None;
        foreach (var (from, to) in Buttons)
            if (SDL_GetGamepadButton(pad, from)) buttons |= to;

        return new PadState(buttons,
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER));
    }
}
