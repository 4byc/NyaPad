namespace NyaPad.Core;

/// <summary>What a screen reader should say when the status changes: what others see at a glance.</summary>
public static class StatusNews
{
    public static IEnumerable<string> Between(EngineStatus before, EngineStatus now)
    {
        if (now.Problem is { } problem && problem != before.Problem) yield return problem;
        if (ReferenceEquals(before.Players, now.Players)) yield break;
        foreach (var p in now.Players)
        {
            var old = before.Players.FirstOrDefault(o => o.Pad.Id == p.Pad.Id);
            var who = $"P{p.Number} {p.Pad.Name}";
            if (p.Connected != (old?.Connected ?? false)) yield return p.Connected ? L.T($"{who} connected", $"{who} tersambung") : L.T($"{who} disconnected", $"{who} terputus");
            else if (old != null && old.Number != p.Number) yield return L.T($"{p.Pad.Name} is P{p.Number} now", $"{p.Pad.Name} sekarang P{p.Number}");
            if (Low(p) && !(old != null && Low(old))) yield return L.T($"{who}: battery {p.Battery}%", $"{who}: baterai {p.Battery}%");
        }
    }

    static bool Low(PlayerStatus p) => p is { Connected: true, Charging: false, Battery: <= NyaMood.LowBattery };
}
