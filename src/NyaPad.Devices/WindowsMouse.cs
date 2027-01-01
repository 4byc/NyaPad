using System.Runtime.InteropServices;
using NyaPad.Core;

namespace NyaPad.Devices;

/// <summary>The Windows mouse. Windows ignores it in programs that run as administrator.</summary>
public sealed unsafe class WindowsMouse : IMouse
{
    const uint TypeMouse = 0, Moved = 0x0001;

    public void Move(int x, int y) => Send(new MouseInput { X = x, Y = y, Flags = Moved });

    public void Button(MouseButtons button, bool down) => Send(new MouseInput
    {
        Flags = button switch
        {
            MouseButtons.Left => down ? 0x0002u : 0x0004u,
            MouseButtons.Right => down ? 0x0008u : 0x0010u,
            MouseButtons.Back or MouseButtons.Forward => down ? 0x0080u : 0x0100u,
            _ => down ? 0x0020u : 0x0040u,
        },
        Data = button switch { MouseButtons.Back => 1, MouseButtons.Forward => 2, _ => 0 },
    });

    public void Scroll(int amount) => Send(new MouseInput { Data = (uint)amount, Flags = 0x0800 });

    static void Send(MouseInput mouse)
    {
        var input = new Input { Type = TypeMouse, Mouse = mouse };
        SendInput(1, &input, sizeof(Input));
    }

    // MouseInput is the largest member of the Windows union, so the size is right for the whole INPUT
    [StructLayout(LayoutKind.Sequential)]
    struct Input { public uint Type; public MouseInput Mouse; }

    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public int X, Y; public uint Data, Flags, Time; public nuint Extra; }

    [DllImport("user32.dll")]
    static extern uint SendInput(uint count, Input* inputs, int size);
}
