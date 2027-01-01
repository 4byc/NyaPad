using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using NyaPad.Core;

namespace NyaPad.Devices;

/// <summary>A virtual DualShock 4 made by the ViGEmBus driver.</summary>
public sealed class VigemDs4Pad : IVirtualPad
{
    readonly IDualShock4Controller controller;
    readonly Thread listener;
    volatile bool stopped;

    public event Action<byte, byte>? Rumble;

    public VigemDs4Pad(ViGEmClient client)
    {
        controller = client.CreateDualShock4Controller();
        controller.AutoSubmitReport = false; // one report per state, not one per button
        controller.Connect();
        listener = new Thread(Listen) { IsBackground = true, Name = "NyaPad PlayStation rumble" };
        listener.Start();
    }

    public void Submit(in PadState state)
    {
        var s = Ds4Mapper.Map(state);
        controller.SetButtonsFull(s.Buttons); // the directions are part of these bits
        controller.SetSpecialButtonsFull(s.Special);
        controller.SetAxisValue(DualShock4Axis.LeftThumbX, s.LeftX);
        controller.SetAxisValue(DualShock4Axis.LeftThumbY, s.LeftY);
        controller.SetAxisValue(DualShock4Axis.RightThumbX, s.RightX);
        controller.SetAxisValue(DualShock4Axis.RightThumbY, s.RightY);
        controller.SetSliderValue(DualShock4Slider.LeftTrigger, s.LeftTrigger);
        controller.SetSliderValue(DualShock4Slider.RightTrigger, s.RightTrigger);
        controller.SubmitReport();
    }

    public void Dispose()
    {
        stopped = true;
        controller.Disconnect();
        listener.Join(1000);
    }

    void Listen()
    {
        while (!stopped)
        {
            try
            {
                var report = controller.AwaitRawOutputReport(200, out var timedOut);
                if (!timedOut && !stopped && Ds4Mapper.Rumble(report.ToArray()) is var (large, small)) Rumble?.Invoke(large, small);
            }
            catch (Exception) when (stopped) { } // disconnected while waiting
            catch (Exception) { Thread.Sleep(500); } // no rumble for now; the buttons still work
        }
    }
}
