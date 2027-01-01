using NyaPad.Core;
using SDL;
using static SDL.SDL3;

namespace NyaPad.Devices;

/// <summary>
/// Makes a Bluetooth controller send its full reports. SDL asks once with a light command, which a DualShock 4 may ignore;
/// then the touchpad, motion and battery stay silent. Reading the calibration is the other way to ask for them.
/// </summary>
static unsafe class FullReports
{
    const int Tries = 5;
    static readonly byte[] Calibration = [0x05, 0x02];

    /// <summary>Returns what happened, for the log. Takes up to a few seconds, so never call it on the engine's thread.</summary>
    public static string Ask(string path, CancellationToken stop)
    {
        var device = SDL_hid_open_path(path);
        if (device == null) return $"Full reports: the controller can't be opened ({SDL_GetError()})";
        try
        {
            var first = Report(device, stop);
            if (first is { } id && BluetoothReport.IsFull(id)) return "Full reports: on";
            var answers = new List<string>();
            var data = stackalloc byte[64];
            for (var i = 0; i < Tries && !stop.IsCancellationRequested; i++)
            {
                var ask = Calibration[i % Calibration.Length];
                new Span<byte>(data, 64).Clear();
                data[0] = ask;
                answers.Add($"{ask:X2}={SDL_hid_get_feature_report(device, data, 64)}");
                if (Report(device, stop) is { } now && BluetoothReport.IsFull(now)) return $"Full reports: turned on ({string.Join(", ", answers)})";
            }
            return $"Full reports: still off, no touchpad, motion or battery (report {first:X2}, {string.Join(", ", answers)})";
        }
        finally { SDL_hid_close(device); }
    }

    // The newest kind of report: full as soon as one is, otherwise the last one seen within half a second
    static byte? Report(SDL_hid_device* device, CancellationToken stop)
    {
        var data = stackalloc byte[1024];
        byte? last = null;
        var until = Environment.TickCount64 + 500;
        while (Environment.TickCount64 < until && !stop.IsCancellationRequested)
        {
            var size = SDL_hid_read_timeout(device, data, 1024, 50);
            if (size < 0) return null;
            if (size == 0) continue;
            last = data[0];
            if (BluetoothReport.IsFull(data[0])) return last;
        }
        return last;
    }
}
