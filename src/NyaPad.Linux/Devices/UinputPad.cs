using System.Diagnostics;
using System.Text;
using NyaPad.Core;
using static NyaPad.Linux.Devices.Native;

namespace NyaPad.Linux.Devices;

/// <summary>A virtual Xbox 360 controller, the kind nearly every game knows.</summary>
sealed unsafe class UinputPad : IVirtualPad
{
    const ushort Usb = 3, Microsoft = 0x045E, Xbox360 = 0x028E, Version = 0x0110;

    readonly int fd;
    readonly XboxEvents events = new();
    readonly RumbleMixer mixer = new();
    readonly Thread listener;
    volatile bool closing;

    public event Action<byte, byte>? Rumble;

    /// <exception cref="DriverMissingException"/>
    /// <exception cref="IOException"/>
    public UinputPad()
    {
        fd = Open(Permission.Device, O_RDWR | O_NONBLOCK | O_CLOEXEC);
        if (fd < 0) throw Error is EACCES or EPERM or ENOENT ? new DriverMissingException(Driver.Uinput) : new IOException($"{Permission.Device}: {Message}");
        try { Create(); }
        catch
        {
            Close(fd);
            throw;
        }
        listener = new Thread(Listen) { IsBackground = true, Name = "Rumble" };
        listener.Start();
    }

    void Create()
    {
        foreach (var type in (ushort[])[Code.EV_KEY, Code.EV_ABS, Code.EV_FF]) Must(Ioctl(fd, UI_SET_EVBIT, type), "event type");
        foreach (var (key, _) in XboxEvents.Keys) Must(Ioctl(fd, UI_SET_KEYBIT, key), "button");
        foreach (var effect in (ushort[])[Code.FF_RUMBLE, Code.FF_GAIN]) Must(Ioctl(fd, UI_SET_FFBIT, effect), "rumble");
        foreach (var stick in (ushort[])[Code.ABS_X, Code.ABS_Y, Code.ABS_RX, Code.ABS_RY]) Axis(stick, short.MinValue, short.MaxValue, 16, 128);
        foreach (var trigger in (ushort[])[Code.ABS_Z, Code.ABS_RZ]) Axis(trigger, 0, 255);
        foreach (var hat in (ushort[])[Code.ABS_HAT0X, Code.ABS_HAT0Y]) Axis(hat, -1, 1);

        var setup = new Setup { Bus = Usb, Vendor = Microsoft, Product = Xbox360, Version = Version, MaxEffects = 16 };
        Encoding.ASCII.GetBytes("Microsoft X-Box 360 pad").CopyTo(new Span<byte>(setup.Name, 79));
        Must(Ioctl(fd, UI_DEV_SETUP, (nint)(&setup)), "setup");
        Must(Ioctl(fd, UI_DEV_CREATE, 0), "create");
    }

    void Axis(ushort code, int min, int max, int fuzz = 0, int flat = 0)
    {
        Must(Ioctl(fd, UI_SET_ABSBIT, code), "axis");
        var axis = new AbsSetup { Code = code, Info = new AbsInfo { Min = min, Max = max, Fuzz = fuzz, Flat = flat } };
        Must(Ioctl(fd, UI_ABS_SETUP, (nint)(&axis)), "axis range");
    }

    public void Submit(in PadState state)
    {
        var changes = events.Next(state);
        if (changes.Count == 0) return;
        var all = stackalloc Event[changes.Count];
        for (var i = 0; i < changes.Count; i++) all[i] = new Event { Type = changes[i].Type, Code = changes[i].Code, Value = changes[i].Value };
        if (Write(fd, all, changes.Count * sizeof(Event)) < 0) throw new IOException($"virtual controller: {Message}");
    }

    // A game waits until its effect is accepted, so this must not depend on anything else
    void Listen()
    {
        var clock = Stopwatch.StartNew();
        (byte, byte) felt = default;
        var poll = new PollFd { Fd = fd, Events = POLLIN };
        while (!closing)
        {
            if (Poll(&poll, 1, 20) > 0)
            {
                if ((poll.Happened & (POLLERR | POLLHUP)) != 0) return;
                Event e;
                while (Read(fd, &e, sizeof(Event)) == sizeof(Event)) Handle(e, clock.Elapsed);
            }
            var now = mixer.At(clock.Elapsed);
            if (now == felt) continue;
            felt = now;
            Rumble?.Invoke(now.Large, now.Small);
        }
    }

    void Handle(in Event e, TimeSpan now)
    {
        switch (e.Type, e.Code)
        {
            case (Code.EV_UINPUT, 1):
                var upload = new Upload { Request = (uint)e.Value };
                if (Ioctl(fd, UI_BEGIN_FF_UPLOAD, (nint)(&upload)) < 0) return;
                if (upload.Effect.Type == Code.FF_RUMBLE) mixer.Upload(upload.Effect.Id, upload.Effect.Strong, upload.Effect.Weak, TimeSpan.FromMilliseconds(upload.Effect.LengthMs));
                upload.Result = 0;
                Ioctl(fd, UI_END_FF_UPLOAD, (nint)(&upload));
                break;
            case (Code.EV_UINPUT, 2):
                var erase = new Erase { Request = (uint)e.Value };
                if (Ioctl(fd, UI_BEGIN_FF_ERASE, (nint)(&erase)) < 0) return;
                mixer.Erase((int)erase.Effect);
                erase.Result = 0;
                Ioctl(fd, UI_END_FF_ERASE, (nint)(&erase));
                break;
            case (Code.EV_FF, Code.FF_GAIN): mixer.Gain = Math.Clamp(e.Value, 0, 0xFFFF); break;
            case (Code.EV_FF, _): mixer.Play(e.Code, e.Value, now); break;
        }
    }

    public void Dispose()
    {
        if (closing) return;
        closing = true;
        listener.Join();
        Ioctl(fd, UI_DEV_DESTROY, 0);
        Close(fd);
    }
}
