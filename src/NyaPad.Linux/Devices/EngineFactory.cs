using NyaPad.Core;

namespace NyaPad.Linux.Devices;

static class EngineFactory
{
    public static EngineParts Build(Action<string>? log = null)
    {
        if (!Permission.Given) throw new DriverMissingException(Driver.Uinput);
        var pads = new EvdevPads(log);
        // Linux itself gives a controller back when its program ends, so nothing is ever left hidden
        return new EngineParts(_ => new UinputPad(), pads, () => pads, 0, null, new Nothing(), new NoMouse());
    }

    sealed class Nothing : IDisposable { public void Dispose() { } }

    sealed class NoMouse : IMouse
    {
        public void Move(int x, int y) { }
        public void Button(MouseButtons button, bool down) { }
        public void Scroll(int amount) { }
    }
}
