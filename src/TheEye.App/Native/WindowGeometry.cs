using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;

namespace TheEye.Native;

internal static class WindowGeometry
{
    internal static Rect GetPhysicalBounds(IntPtr handle)
    {
        if (!NativeMethods.IsWindow(handle))
        {
            throw new InvalidOperationException("The selected window is no longer open.");
        }

        var size = Marshal.SizeOf<NativeMethods.Rect>();
        NativeMethods.Rect frame;
        if (NativeMethods.DwmGetWindowAttribute(
                handle,
                NativeMethods.DwmwaExtendedFrameBounds,
                out frame,
                size) != 0 &&
            !NativeMethods.GetWindowRect(handle, out frame))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "The window coordinates could not be read.");
        }

        if (frame.Right <= frame.Left || frame.Bottom <= frame.Top)
        {
            throw new InvalidOperationException("The window has no visible area.");
        }

        return new Rect(frame.Left, frame.Top, frame.Right - frame.Left, frame.Bottom - frame.Top);
    }

    internal static Rect PhysicalToDip(IntPtr handle, Rect physicalRect)
    {
        var dpi = NativeMethods.GetDpiForWindow(handle);
        var scale = dpi > 0 ? dpi / 96d : 1d;
        return new Rect(
            physicalRect.X / scale,
            physicalRect.Y / scale,
            physicalRect.Width / scale,
            physicalRect.Height / scale);
    }

    internal static Rect GetWorkAreaDip(IntPtr handle)
    {
        var monitor = NativeMethods.MonitorFromWindow(handle, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo
        {
            Size = (uint)Marshal.SizeOf<NativeMethods.MonitorInfo>()
        };

        if (monitor == IntPtr.Zero || !NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            return SystemParameters.WorkArea;
        }

        var physical = new Rect(
            info.Work.Left,
            info.Work.Top,
            info.Work.Right - info.Work.Left,
            info.Work.Bottom - info.Work.Top);
        return PhysicalToDip(handle, physical);
    }
}
