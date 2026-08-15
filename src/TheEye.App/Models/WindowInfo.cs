using System.Windows;

namespace TheEye.Models;

public sealed record WindowInfo(IntPtr Handle, string Title, Rect Bounds);
