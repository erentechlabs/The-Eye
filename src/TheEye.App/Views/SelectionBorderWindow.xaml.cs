using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TheEye.Models;
using TheEye.Native;

namespace TheEye.Views;

public partial class SelectionBorderWindow : Window
{
    private readonly DispatcherTimer _timer;
    private IntPtr _selectedHandle;

    public SelectionBorderWindow()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, (_, _) => RefreshBounds(), Dispatcher);
        Loaded += (_, _) => MakeClickThrough();
    }

    public void ShowFor(WindowInfo selectedWindow)
    {
        _selectedHandle = selectedWindow.Handle;
        ApplyBounds(selectedWindow.Bounds);
        if (!IsVisible) Show();
        _timer.Start();
    }

    public void HideBorder()
    {
        _timer.Stop();
        _selectedHandle = IntPtr.Zero;
        Hide();
    }

    private void RefreshBounds()
    {
        if (_selectedHandle == IntPtr.Zero || !NativeMethods.IsWindow(_selectedHandle))
        {
            HideBorder();
            return;
        }

        try
        {
            var physical = WindowGeometry.GetPhysicalBounds(_selectedHandle);
            ApplyBounds(WindowGeometry.PhysicalToDip(_selectedHandle, physical));
        }
        catch (InvalidOperationException)
        {
            HideBorder();
        }
    }

    private void ApplyBounds(Rect bounds)
    {
        const double padding = 3;
        Left = bounds.Left - padding;
        Top = bounds.Top - padding;
        Width = Math.Max(1, bounds.Width + padding * 2);
        Height = Math.Max(1, bounds.Height + padding * 2);
    }

    private void MakeClickThrough()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = NativeMethods.GetWindowLong(handle, NativeMethods.GwlExStyle);
        NativeMethods.SetWindowLong(
            handle,
            NativeMethods.GwlExStyle,
            style | NativeMethods.WsExTransparent | NativeMethods.WsExToolWindow | NativeMethods.WsExNoActivate);
    }
}
