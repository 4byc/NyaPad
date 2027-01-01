using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using NyaPad.Core;

namespace NyaPad.Devices;

/// <summary>A virtual Xbox 360 controller made by the ViGEmBus driver.</summary>
public sealed class VigemXboxPad : IVirtualPad
{
    readonly IXbox360Controller controller;

    public event Action<byte, byte>? Rumble;

    public VigemXboxPad(ViGEmClient client)
    {
        controller = client.CreateXbox360Controller();
        controller.AutoSubmitReport = false; // one report per state, not one per button
        controller.FeedbackReceived += OnFeedback;
        controller.Connect();
    }

    public void Submit(in PadState state)
    {
        var s = XboxMapper.Map(state);
        controller.SetButtonsFull(s.Buttons);
        controller.SetAxisValue(Xbox360Axis.LeftThumbX, s.LeftX);
        controller.SetAxisValue(Xbox360Axis.LeftThumbY, s.LeftY);
        controller.SetAxisValue(Xbox360Axis.RightThumbX, s.RightX);
        controller.SetAxisValue(Xbox360Axis.RightThumbY, s.RightY);
        controller.SetSliderValue(Xbox360Slider.LeftTrigger, s.LeftTrigger);
        controller.SetSliderValue(Xbox360Slider.RightTrigger, s.RightTrigger);
        controller.SubmitReport();
    }

    public void Dispose()
    {
        controller.FeedbackReceived -= OnFeedback;
        controller.Disconnect();
    }

    void OnFeedback(object sender, Xbox360FeedbackReceivedEventArgs e) => Rumble?.Invoke(e.LargeMotor, e.SmallMotor);
}
