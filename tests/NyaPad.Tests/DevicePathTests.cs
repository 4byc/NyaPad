using NyaPad.Core;

namespace NyaPad.Tests;

public class DevicePathTests
{
    [Theory]
    [InlineData(@"\\?\hid#vid_054c&pid_09cc&mi_03#a&39fbc879&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"HID\VID_054C&PID_09CC&MI_03\A&39FBC879&0&0000")]
    [InlineData(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&09cc#b&2ec885bd&7&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&09CC\B&2EC885BD&7&0000")]
    public void Converts_usb_and_bluetooth_paths(string path, string expected) =>
        Assert.Equal(expected, DevicePath.ToInstanceId(path));

    [Theory]
    [InlineData("")]
    [InlineData("XInput#0")]
    public void Rejects_anything_that_is_not_a_hid_path(string path) =>
        Assert.Throws<FormatException>(() => DevicePath.ToInstanceId(path));
}
