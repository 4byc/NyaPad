using System.Collections.Concurrent;
using Nefarius.Utilities.DeviceManagement.Exceptions;
using Nefarius.Utilities.DeviceManagement.PnP;
using NyaPad.Core;
using SDL;
using static SDL.SDL3;

namespace NyaPad.Devices;

/// <summary>Reads DualShock 4 and DualSense controllers through SDL. Use from the thread that created it.</summary>
public sealed unsafe class SdlPadSource : IPadSource
{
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
        public readonly int[] Contacts = new int[2]; // number of the touch each finger made
        public int LastContact;
        public ulong MotionAt;
        public bool LightLost; // SDL skips a color it sent less than 5 seconds ago
    }

    readonly Dictionary<uint, OpenPad> open = [];

    public event Action<PadInfo>? Connected;
    public event Action<uint>? Disconnected;
    public event Action<uint>? Ready;

    /// <summary>Id, current state, and when SDL saw the change (same clock as <see cref="NowNs"/>).</summary>
    public event Action<uint, PadState, ulong>? StateChanged;

    public event Action<uint, MotionSample>? Moved;

    /// <summary>A controller is there but cannot be used. The text is for the user.</summary>
    public event Action<string>? Problem;

    public ulong NowNs => SDL_GetTicksNS();

    readonly Action<string>? log;
    readonly bool others;
    readonly CancellationTokenSource closing = new();
    readonly List<Task> asking = [];
    readonly ConcurrentQueue<uint> ready = new();

    /// <param name="log">May be called from another thread.</param>
    /// <param name="others">Also use gamepads of other makers.</param>
    public SdlPadSource(Action<string>? log = null, bool others = false)
    {
        (this.log, this.others) = (log, others);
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
                case SDL_EventType.SDL_EVENT_GAMEPAD_TOUCHPAD_DOWN: Landed((uint)e.gtouchpad.which, e.gtouchpad.finger, e.gtouchpad.timestamp); break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_TOUCHPAD_MOTION:
                case SDL_EventType.SDL_EVENT_GAMEPAD_TOUCHPAD_UP: Mark((uint)e.gtouchpad.which, e.gtouchpad.timestamp); break;
                case SDL_EventType.SDL_EVENT_GAMEPAD_SENSOR_UPDATE when e.gsensor.sensor == (int)SDL_SensorType.SDL_SENSOR_GYRO:
                    Turned((uint)e.gsensor.which, e.gsensor.data[1], e.gsensor.data[0], e.gsensor.sensor_timestamp);
                    break;
            }
        }

        while (ready.TryDequeue(out var now))
        {
            if (!open.TryGetValue(now, out var listening)) continue;
            listening.LightLost = true;
            Ready?.Invoke(now);
        }

        foreach (var (id, pad) in open)
        {
            if (pad.ChangedAt != 0)
            {
                var at = pad.ChangedAt;
                pad.ChangedAt = 0;
                StateChanged?.Invoke(id, Read(pad), at);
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
        if (!open.TryGetValue(id, out var pad)) return;
        if (pad.LightLost) SDL_SetGamepadLED((SDL_Gamepad*)pad.Handle, color.R, color.G, (byte)(color.B ^ 1));
        pad.LightLost = false;
        if (!SDL_SetGamepadLED((SDL_Gamepad*)pad.Handle, color.R, color.G, color.B)) log?.Invoke($"Light not sent: {SDL_GetError()}");
    }

    public void SetMotion(uint id, bool on)
    {
        if (!open.TryGetValue(id, out var pad)) return;
        pad.MotionAt = 0;
        if (!SDL_SetGamepadSensorEnabled((SDL_Gamepad*)pad.Handle, SDL_SensorType.SDL_SENSOR_GYRO, on) && on)
            Problem?.Invoke(L.T("This controller's motion sensor can't be used.", "Sensor gerak controller ini tidak bisa dipakai."));
    }

    public void SetTriggers(uint id, TriggerSettings triggers)
    {
        if (!open.TryGetValue(id, out var pad)) return;
        fixed (byte* report = TriggerEffect.Report(triggers))
            if (!SDL_SendGamepadEffect((SDL_Gamepad*)pad.Handle, (nint)report, 47)) log?.Invoke($"Triggers not set: {SDL_GetError()}");
    }

    public bool TurnOff(uint id) =>
        open.TryGetValue(id, out var pad) && BluetoothAddress.Parse(SDL_GetGamepadSerial((SDL_Gamepad*)pad.Handle)) is { } address && BluetoothLink.Disconnect(address);

    public int? BatteryPercent(uint id)
    {
        if (!open.TryGetValue(id, out var pad)) return null;
        int percent;
        SDL_GetGamepadPowerInfo((SDL_Gamepad*)pad.Handle, &percent);
        return percent < 0 ? null : percent;
    }

    public void Dispose()
    {
        closing.Cancel(); // they use SDL, so they must end before it does
        try { Task.WaitAll(asking.ToArray(), TimeSpan.FromSeconds(1)); }
        catch (AggregateException) { }
        foreach (var pad in open.Values) SDL_CloseGamepad((SDL_Gamepad*)pad.Handle);
        open.Clear();
        SDL_Quit();
    }

    void Open(SDL_JoystickID id)
    {
        var (vendor, product, path) = (SDL_GetGamepadVendorForID(id), SDL_GetGamepadProductForID(id), SDL_GetGamepadPathForID(id) ?? "");
        var known = PadModel.Name(vendor, product);
        if (known == null && !(others && PadModel.CanUse(vendor, path))) return;
        var name = known ?? SDL_GetGamepadNameForID(id) ?? "Gamepad";
        string instanceId;
        try
        {
            instanceId = DevicePath.ToInstanceId(path);
            // A virtual DS4, ours or another program's, has the same numbers as a real one. Using our own would be a loop.
            if (PnPDevice.GetDeviceByInstanceId(instanceId).IsVirtual()) return;
        }
        catch (Exception e) when (e is FormatException or PnPDeviceNotFoundException or ConfigManagerException)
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
        open[(uint)id] = new OpenPad { Handle = (nint)handle, ChangedAt = NowNs };
        var bluetooth = SDL_GetGamepadConnectionState(handle) == SDL_JoystickConnectionState.SDL_JOYSTICK_CONNECTION_WIRELESS;
        var light = known != null || SDL_GetBooleanProperty(SDL_GetGamepadProperties(handle), "SDL.joystick.cap.rgb_led"u8, false);
        Connected?.Invoke(new PadInfo((uint)id, name, instanceId, bluetooth, SDL_GetNumGamepadTouchpads(handle))
        {
            Serial = BluetoothAddress.Parse(SDL_GetGamepadSerial(handle))?.ToString("x12"), HasLight = light, HasMotion = SDL_GamepadHasSensor(handle, SDL_SensorType.SDL_SENSOR_GYRO), MaybeDongle = !bluetooth && (known == null || PadModel.IsDongle(vendor, product)), HasTriggers = known?.StartsWith("DualSense") == true,
        });
        if (!bluetooth || known == null) return;
        asking.RemoveAll(t => t.IsCompleted);
        asking.Add(Task.Run(() =>
        {
            log?.Invoke(FullReports.Ask(path, closing.Token));
            ready.Enqueue((uint)id);
        }));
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

    void Landed(uint id, int finger, ulong timestamp)
    {
        if (finger is 0 or 1 && open.TryGetValue(id, out var pad)) pad.Contacts[finger] = ++pad.LastContact;
        Mark(id, timestamp);
    }

    void Turned(uint id, float yaw, float pitch, ulong timestamp)
    {
        if (!open.TryGetValue(id, out var pad)) return;
        var elapsed = pad.MotionAt == 0 || timestamp < pad.MotionAt ? 0 : timestamp - pad.MotionAt;
        pad.MotionAt = timestamp;
        Moved?.Invoke(id, new MotionSample(yaw, pitch, TimeSpan.FromMicroseconds(elapsed / 1000.0)));
    }

    void SendRumble(OpenPad pad)
    {
        pad.RumbleSentAt = NowNs;
        SDL_RumbleGamepad((SDL_Gamepad*)pad.Handle, (ushort)(pad.Large * 257), (ushort)(pad.Small * 257), RumbleMs);
    }

    static PadState Read(OpenPad from)
    {
        var pad = (SDL_Gamepad*)from.Handle;
        var buttons = PadButtons.None;
        foreach (var (button, to) in Buttons)
            if (SDL_GetGamepadButton(pad, button)) buttons |= to;

        var (newest, other) = Fingers(from);
        return new PadState(buttons,
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER),
            SDL_GetGamepadAxis(pad, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER),
            newest, other);
    }

    static (TouchPoint Newest, TouchPoint Other) Fingers(OpenPad pad)
    {
        TouchPoint newest = default, other = default;
        for (var i = 0; i < pad.Contacts.Length; i++)
        {
            SDLBool down;
            float x, y, pressure;
            if (!SDL_GetGamepadTouchpadFinger((SDL_Gamepad*)pad.Handle, 0, i, &down, &x, &y, &pressure) || !down) continue;
            var finger = new TouchPoint(true, x, y, pad.Contacts[i]);
            (newest, other) = !newest.Down || finger.Contact > newest.Contact ? (finger, newest) : (newest, finger);
        }
        return (newest, other);
    }
}
