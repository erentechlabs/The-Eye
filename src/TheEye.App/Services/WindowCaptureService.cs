using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TheEye.Native;

namespace TheEye.Services;

public sealed class WindowCaptureService
{
    public byte[] CapturePng(IntPtr windowHandle)
    {
        var bounds = WindowGeometry.GetPhysicalBounds(windowHandle);
        var width = checked((int)Math.Ceiling(bounds.Width));
        var height = checked((int)Math.Ceiling(bounds.Height));

        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        var deviceContext = graphics.GetHdc();
        bool captured;
        try
        {
            captured = NativeMethods.PrintWindow(windowHandle, deviceContext, NativeMethods.PwRenderFullContent);
        }
        finally
        {
            graphics.ReleaseHdc(deviceContext);
        }

        if (!captured || IsNearlyBlank(bitmap))
        {
            try
            {
                graphics.CopyFromScreen(
                    checked((int)bounds.X),
                    checked((int)bounds.Y),
                    0,
                    0,
                    new Size(width, height),
                    CopyPixelOperation.SourceCopy);
            }
            catch (Exception exception) when (exception is ExternalException or Win32Exception)
            {
                throw new InvalidOperationException("The window could not be captured. Make sure it is visible and not minimized.", exception);
            }
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static bool IsNearlyBlank(Bitmap bitmap)
    {
        var samples = 0;
        var nonBlack = 0;
        var stepX = Math.Max(1, bitmap.Width / 12);
        var stepY = Math.Max(1, bitmap.Height / 12);
        for (var x = stepX / 2; x < bitmap.Width; x += stepX)
        {
            for (var y = stepY / 2; y < bitmap.Height; y += stepY)
            {
                var color = bitmap.GetPixel(x, y);
                samples++;
                if (color.R > 8 || color.G > 8 || color.B > 8) nonBlack++;
            }
        }

        return samples > 0 && nonBlack <= samples / 50;
    }
}
