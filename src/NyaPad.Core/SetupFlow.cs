namespace NyaPad.Core;

public enum SetupStep { Driver, Controller, Conflicts, Test, Done }

public static class SetupFlow
{
    /// <summary>The first step that is not done. Steps that are already fine are never shown.</summary>
    public static SetupStep Next(EngineStatus s, bool conflictsAccepted, bool testPassed) => s switch
    {
        { State: not EngineState.Running } => SetupStep.Driver,
        { Pad: null } => SetupStep.Controller,
        { Conflicts.Count: > 0 } when !conflictsAccepted => SetupStep.Conflicts,
        _ => testPassed ? SetupStep.Done : SetupStep.Test,
    };
}

/// <summary>Setup's button test: the four face buttons and both sticks.</summary>
public sealed class ButtonTest
{
    const int Moved = 16000; // about half way; far above stick drift

    readonly List<(string Name, Func<PadState, bool> Done)> missing =
    [
        ("✕", s => s.Buttons.HasFlag(PadButtons.Cross)),
        ("○", s => s.Buttons.HasFlag(PadButtons.Circle)),
        ("□", s => s.Buttons.HasFlag(PadButtons.Square)),
        ("△", s => s.Buttons.HasFlag(PadButtons.Triangle)),
        (L.T("Left stick", "Stik kiri"), s => Far(s.LeftX) || Far(s.LeftY)),
        (L.T("Right stick", "Stik kanan"), s => Far(s.RightX) || Far(s.RightY)),
    ];

    public IReadOnlyList<string> Missing => [.. missing.Select(m => m.Name)];
    public bool Passed => missing.Count == 0;
    public void Add(PadState s) => missing.RemoveAll(m => m.Done(s));

    static bool Far(short axis) => Math.Abs((int)axis) > Moved;
}
