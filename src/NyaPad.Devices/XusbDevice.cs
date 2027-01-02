using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nefarius.Utilities.DeviceManagement.Exceptions;
using Nefarius.Utilities.DeviceManagement.PnP;
using NyaPad.Core;

namespace NyaPad.Devices;

/// <summary>One controller in Xbox mode, read from its driver. XInput itself only gives a number from 0 to 3 and not which device that is, so it could not be hidden.</summary>
public sealed class XusbDevice : IDisposable
{
    static readonly Guid Kind = new("EC87F1E3-C13B-4100-B5F7-8B84D54260CB");
    const uint GetState = 0x8000E00C, SetState = 0x8000A010;
    static readonly byte[] Ask = [1, 1, 0]; // version 1.1, first controller

    readonly SafeFileHandle handle;
    readonly byte[] report = new byte[XusbReport.Size];

    XusbDevice(SafeFileHandle handle) => this.handle = handle;

    /// <summary>Path and instance id of the ones that are connected.</summary>
    public static List<(string Path, string InstanceId)> Find()
    {
        List<(string, string)> found = [];
        for (var i = 0; Devcon.FindByInterfaceGuid(Kind, out var path, out var id, i); i++) found.Add((path, id.ToUpperInvariant()));
        return found;
    }

    /// <summary>Made by a program, for example by NyaPad itself or by Steam.</summary>
    public static bool IsVirtual(string instanceId) => PnPDevice.GetDeviceByInstanceId(instanceId).IsVirtual();

    /// <summary>The same controller as Windows shows it to programs that don't use XInput.</summary>
    public static IReadOnlyList<string> Parts(string instanceId)
    {
        if (!instanceId.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase)) return [];
        List<string> parts = [];
        try { Collect(PnPDevice.GetDeviceByInstanceId(instanceId)); }
        catch (Exception e) when (e is PnPDeviceNotFoundException or ConfigManagerException) { throw new HideFailedException(e.Message, e); }
        return parts;

        void Collect(IPnPDevice device)
        {
            foreach (var child in device.Children ?? [])
            {
                parts.Add(child.InstanceId.ToUpperInvariant());
                Collect(child);
            }
        }
    }

    /// <summary>Null when it can't be opened now.</summary>
    public static XusbDevice? Open(string path)
    {
        var handle = CreateFile(path, 0xC0000000, 3, 0, 3, 0, 0); // read and write, shared with others, must exist
        if (!handle.IsInvalid) return new XusbDevice(handle);
        handle.Dispose();
        return null;
    }

    /// <summary>Null when the controller is gone or switched off.</summary>
    public PadState? Read() => DeviceIoControl(handle, GetState, Ask, Ask.Length, report, report.Length, out var size, 0) ? XusbReport.Parse(report.AsSpan(0, size)) : null;

    public bool Rumble(byte large, byte small)
    {
        var command = XusbReport.Rumble(large, small);
        return DeviceIoControl(handle, SetState, command, command.Length, null, 0, out _, 0);
    }

    public void Dispose() => handle.Dispose();

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateFileW")]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, nint security, uint open, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[]? output, int outputSize, out int returned, nint overlapped);
}
