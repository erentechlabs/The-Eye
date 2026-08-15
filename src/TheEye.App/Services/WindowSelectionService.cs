using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using TheEye.Models;
using TheEye.Native;

namespace TheEye.Services;

public sealed class WindowSelectionService : IDisposable
{
    private readonly NativeMethods.HookProc _keyboardCallback;
    private IntPtr _keyboardHook;
    private HotkeyGesture _gesture = HotkeyGesture.Parse(Core.AppConstants.DefaultHotkey);
    private bool _isAwaitingWindow;
    private bool _disposed;

    public WindowSelectionService()
    {
        _keyboardCallback = KeyboardHookCallback;
    }

    public event EventHandler<WindowInfo>? WindowSelected;
    public event EventHandler<string>? SelectionFailed;
    public event EventHandler? AnalyzeRequested;
    public event EventHandler? CancelRequested;

    public bool IsActive => _keyboardHook != IntPtr.Zero;
    public bool IsAwaitingWindow => _isAwaitingWindow;

    public void StartWindowSelection(string hotkey) => StartKeyboardHook(hotkey, isAwaitingWindow: true);

    public void StartAnalysisSession(string hotkey) => StartKeyboardHook(hotkey, isAwaitingWindow: false);

    private void StartKeyboardHook(string hotkey, bool isAwaitingWindow)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _gesture = HotkeyGesture.Parse(hotkey);
        StopHooks();

        var module = NativeMethods.GetModuleHandle(null);
        _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WhKeyboardLl, _keyboardCallback, module, 0);
        if (_keyboardHook == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "The keyboard shortcut listener could not start.");
        }

        _isAwaitingWindow = isAwaitingWindow;
    }

    public bool SelectWindowAt(int screenX, int screenY)
    {
        if (!IsActive || !_isAwaitingWindow) return false;

        try
        {
            var point = new NativeMethods.Point { X = screenX, Y = screenY };
            if (!TryFindWindowAtPoint(point, out var window))
            {
                SelectionFailed?.Invoke(
                    this,
                    "No selectable application window was found at this point. Click the title bar or content area of the window.");
                return false;
            }

            _isAwaitingWindow = false;
            WindowSelected?.Invoke(this, window);
            return true;
        }
        catch (Exception exception)
        {
            SelectionFailed?.Invoke(this, $"The window could not be selected: {exception.Message}");
            return false;
        }
    }

    public void Stop() => StopHooks();

    public void UpdateHotkey(string hotkey) => _gesture = HotkeyGesture.Parse(hotkey);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopHooks();
        GC.SuppressFinalize(this);
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 &&
            (wParam.ToInt32() == NativeMethods.WmKeyDown || wParam.ToInt32() == NativeMethods.WmSysKeyDown) &&
            _keyboardHook != IntPtr.Zero)
        {
            var data = Marshal.PtrToStructure<NativeMethods.KbdLlHookStruct>(lParam);
            if (data.VkCode == NativeMethods.VkEscape)
            {
                System.Windows.Application.Current.Dispatcher.BeginInvoke(() => CancelRequested?.Invoke(this, EventArgs.Empty));
                return new IntPtr(1);
            }

            if (!IsAwaitingWindow && _gesture.IsPressed(data.VkCode))
            {
                System.Windows.Application.Current.Dispatcher.BeginInvoke(() => AnalyzeRequested?.Invoke(this, EventArgs.Empty));
                return new IntPtr(1);
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
    }

    private static bool TryFindWindowAtPoint(NativeMethods.Point point, out WindowInfo window)
    {
        // After the overlay is hidden, WindowFromPoint returns the real window visible to the user.
        var raw = NativeMethods.WindowFromPoint(point);
        var root = NativeMethods.GetAncestor(raw, NativeMethods.GaRoot);
        if (TryCreateWindowInfo(root, requireTitle: false, out window) ||
            (raw != root && TryCreateWindowInfo(raw, requireTitle: false, out window)))
        {
            return true;
        }

        // Fall back to a z-ordered top-level window scan for custom-drawn or transparent windows.
        WindowInfo? enumeratedWindow = null;
        NativeMethods.EnumWindows((handle, _) =>
        {
            if (!TryCreateWindowInfo(handle, requireTitle: true, out var candidate)) return true;
            var physical = WindowGeometry.GetPhysicalBounds(handle);
            if (point.X < physical.Left || point.X >= physical.Right ||
                point.Y < physical.Top || point.Y >= physical.Bottom)
            {
                return true;
            }

            enumeratedWindow = candidate;
            return false;
        }, IntPtr.Zero);

        window = enumeratedWindow!;
        return enumeratedWindow is not null;
    }

    private static bool TryCreateWindowInfo(IntPtr handle, bool requireTitle, out WindowInfo window)
    {
        window = null!;
        if (handle == IntPtr.Zero ||
            !NativeMethods.IsWindow(handle) ||
            !NativeMethods.IsWindowVisible(handle) ||
            NativeMethods.IsIconic(handle))
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(handle, out var processId);
        if (processId == (uint)Environment.ProcessId) return false;

        int cloaked;
        if (NativeMethods.DwmGetWindowAttribute(
                handle,
                NativeMethods.DwmwaCloaked,
                out cloaked,
                sizeof(int)) == 0 && cloaked != 0)
        {
            return false;
        }

        var length = NativeMethods.GetWindowTextLength(handle);
        if (requireTitle && length == 0) return false;
        var titleBuilder = new StringBuilder(Math.Max(length + 1, 2));
        NativeMethods.GetWindowText(handle, titleBuilder, titleBuilder.Capacity);
        var title = string.IsNullOrWhiteSpace(titleBuilder.ToString()) ? "Untitled window" : titleBuilder.ToString().Trim();

        try
        {
            var physicalBounds = WindowGeometry.GetPhysicalBounds(handle);
            window = new WindowInfo(handle, title, WindowGeometry.PhysicalToDip(handle, physicalBounds));
            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    private void StopHooks()
    {
        _isAwaitingWindow = false;
        if (_keyboardHook == IntPtr.Zero) return;
        NativeMethods.UnhookWindowsHookEx(_keyboardHook);
        _keyboardHook = IntPtr.Zero;
    }
}
