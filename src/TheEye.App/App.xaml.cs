using System.Windows;
using System.Windows.Threading;

namespace TheEye;

public partial class App : System.Windows.Application
{
    private const string MutexName = "Local\\TheEye.Desktop.Singleton";
    private const string ActivationEventName = "Local\\TheEye.Desktop.ActivateSelection";
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _activationEvent;
    private RegisteredWaitHandle? _activationRegistration;
    private AppController? _controller;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            if (EventWaitHandle.TryOpenExisting(ActivationEventName, out var activationEvent))
            {
                using (activationEvent) activationEvent.Set();
            }
            Shutdown();
            return;
        }

        _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
        _activationRegistration = ThreadPool.RegisterWaitForSingleObject(
            _activationEvent,
            (_, _) => Dispatcher.BeginInvoke(new Action(async () =>
            {
                if (_controller is not null) await _controller.ActivateAsync();
            })),
            null,
            Timeout.Infinite,
            false);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        try
        {
            _controller = new AppController();
            await _controller.InitializeAsync();
            if (e.Args.Any(argument => argument.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
            {
                await _controller.OpenSettingsAsync();
            }
            else if (e.Args.Any(argument => argument.Equals("--select", StringComparison.OrdinalIgnoreCase)))
            {
                await _controller.StartNewSelectionAsync();
            }
        }
        catch (Exception exception)
        {
            MessageBox.Show($"TheEye could not start: {exception.Message}", "TheEye", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _activationRegistration?.Unregister(null);
        _activationEvent?.Dispose();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"An unexpected error occurred: {e.Exception.Message}", "TheEye", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            MessageBox.Show($"An unexpected error occurred: {exception.Message}", "TheEye", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

}
