using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace TheEye.Views;

public partial class WindowPickerOverlay : Window
{
    private bool _isCompletingSelection;

    public WindowPickerOverlay()
    {
        InitializeComponent();
    }

    public event Action<int, int>? PointSelected;
    public event EventHandler? CancelRequested;

    public void ShowPicker()
    {
        _isCompletingSelection = false;
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        if (!IsVisible) Show();
        Activate();
        Focus();
    }

    public void HidePicker() => Hide();

    private async void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isCompletingSelection) return;
        _isCompletingSelection = true;

        var screenPoint = PointToScreen(e.GetPosition(this));
        HidePicker();

        // Hide() marks the native window as invisible immediately, but DWM can still return
        // the stale overlay to WindowFromPoint in the same frame. Yield first so the click
        // resolves to the application window underneath it.
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Task.Delay(60);

        PointSelected?.Invoke(checked((int)Math.Round(screenPoint.X)), checked((int)Math.Round(screenPoint.Y)));
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }
}
