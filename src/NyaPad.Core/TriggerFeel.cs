namespace NyaPad.Core;

/// <summary>
/// Imitates trigger effects with the rumble motors, for controllers without adaptive triggers: a kick when the gun fires, or shaking while the trigger
/// is held. Heavy can't be imitated. Call it for every state, so a trigger that is held already doesn't fire.
/// </summary>
public sealed class TriggerFeel
{
    // Of 32767, at the places where a DualSense does the same
    const short Starts = 7700, Fires = 14000;
    static readonly TimeSpan Kick = TimeSpan.FromMilliseconds(90); // shorter, and a motor hardly gets going

    bool leftPulled, rightPulled;
    TimeSpan kickEnds;

    public (byte Large, byte Small) Update(in PadState s, TriggerSettings t, TimeSpan now)
    {
        var (left, right) = (Fired(ref leftPulled, s.LeftTrigger), Fired(ref rightPulled, s.RightTrigger));
        if (left && t.Left == TriggerMode.Gun || right && t.Right == TriggerMode.Gun) kickEnds = now + Kick;
        var force = (byte)(Math.Clamp(t.Strength, 1, 100) * 255 / 100);
        if (now < kickEnds && (t.Left == TriggerMode.Gun || t.Right == TriggerMode.Gun)) return (force, force);
        return t.Left == TriggerMode.Vibration && s.LeftTrigger > Starts || t.Right == TriggerMode.Vibration && s.RightTrigger > Starts ? ((byte)(force / 3), force) : default;
    }

    static bool Fired(ref bool pulled, short at)
    {
        var before = pulled;
        pulled = at >= (pulled ? Starts : Fires); // must be let go before it fires again
        return pulled && !before;
    }
}
