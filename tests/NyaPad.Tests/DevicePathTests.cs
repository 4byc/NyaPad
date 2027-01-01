using NyaPad.Core;

namespace NyaPad.Tests;

public class DevicePathTests
{
    [Theory]
    [InlineData(@"\\?\hid#vid_054c&pid_09cc&mi_03#a&1a2b3c4d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"HID\VID_054C&PID_09CC&MI_03\A&1A2B3C4D&0&0000")]
    [InlineData(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&09cc#b&1a2b3c4d&7&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&09CC\B&1A2B3C4D&7&0000")]
    [InlineData(@"\\?\hid#vid_054c&pid_0ce6&mi_03#8&1a2b3c4d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"HID\VID_054C&PID_0CE6&MI_03\8&1A2B3C4D&0&0000")]
    [InlineData(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&0ce6#9&1a2b3c4d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&0CE6\9&1A2B3C4D&0&0000")]
    public void Converts_usb_and_bluetooth_paths(string path, string expected) =>
        Assert.Equal(expected, DevicePath.ToInstanceId(path));

    [Theory]
    [InlineData("")]
    [InlineData("XInput#0")]
    public void Rejects_anything_that_is_not_a_hid_path(string path) =>
        Assert.Throws<FormatException>(() => DevicePath.ToInstanceId(path));
}
