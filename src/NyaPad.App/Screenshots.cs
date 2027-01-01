using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NyaPad.Core;

namespace NyaPad.App;

/// <summary>Pictures of every page with sample data, for checking the look.</summary>
static class Screenshots
{
    static readonly PadState Pressed = new(PadButtons.Cross | PadButtons.Up | PadButtons.R1 | PadButtons.L3, -20000, 15000, 30000, 0, 12000, 32767);
    static readonly EngineStatus Ready = new(EngineState.Running, Pad: new PadInfo(1, "PS4 Controller", "A", true), Battery: 80, Input: Pressed);

    static readonly Dictionary<string, EngineStatus> Samples = new()
    {
        ["siap"] = Ready,
        ["menunggu"] = new(EngineState.Running),
        ["terputus"] = new(EngineState.Running, WaitingForReturn: true),
        ["bentrok"] = Ready with { Conflicts = ["DS4Windows", "reWASD"], Battery = 10 },
        ["driver"] = new(EngineState.DriverMissing, MissingDriver: Driver.HidHide),
        ["gagal"] = new(EngineState.Failed, Error: "Perangkat tidak merespons."),
        ["mulai"] = new(EngineState.Starting),
    };

    public static void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, status) in Samples)
        {
            var window = new MainWindow(() => status, new() { [Page.Home] = new HomePage(() => { }, () => { }) });
            Picture(window, Path.Combine(folder, $"utama-{name}.png"), 884, 601);
            Picture(window, Path.Combine(folder, $"utama-{name}-kecil.png"), 604, 441);
        }
    }

    static void Picture(MainWindow window, string file, int width, int height)
    {
        window.Refresh();
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0, 0, width, height));
        root.UpdateLayout();
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(root);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var stream = File.Create(file);
        png.Save(stream);
    }
}
