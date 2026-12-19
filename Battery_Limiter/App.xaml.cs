using Battery_Limiter.Services;
using H.NotifyIcon;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Input;
using WinRT.Interop;

namespace Battery_Limiter;

public partial class App : Application
{
    private const int SwRestore = 9;

    private Window? _window;
    private BatteryMonitorService? _monitorService;
    private NotificationService? _notificationService;
    private TaskbarIcon? _trayIcon;
    private CancellationTokenSource? _monitorCancellation;
    private Task? _monitorTask;
    private bool _isExiting;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int command);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ConfigurationService.init();
        var limits = ConfigurationService.load();

        _notificationService = new NotificationService();

        _monitorService = new BatteryMonitorService(limits);
        _monitorService.NotificationRequested += _notificationService.Show;

        _window = new MainWindow(_monitorService);
        _window.Closed += MainWindow_Closed;
        InitializeTrayIcon();

        AutostartService.EnsureCommandUpToDate();

        if (!IsTrayLaunch())
        {
            _window.Activate();
        }

        _monitorCancellation = new CancellationTokenSource();
        _monitorTask = Task.Run(
            () => _monitorService.RunAsync(_monitorCancellation.Token));
    }

    private static bool IsTrayLaunch()
    {
        foreach (string argument in Environment.GetCommandLineArgs())
        {
            if (string.Equals(argument, AutostartService.TrayArgument, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void InitializeTrayIcon()
    {
        var contextMenu = new MenuFlyout();
        var openItem = new MenuFlyoutItem
        {
            Text = "Open Battery Limiter",
            Command = new RelayCommand(ShowMainWindow),
        };
        var exitItem = new MenuFlyoutItem
        {
            Text = "Exit",
            Command = new RelayCommand(ExitApplication),
        };
        contextMenu.Items.Add(openItem);
        contextMenu.Items.Add(new MenuFlyoutSeparator());
        contextMenu.Items.Add(exitItem);

        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "Battery Limiter",
            IconSource = new BitmapImage(new Uri("ms-appx:///Assets/BatteryLimiter.ico")),
            NoLeftClickDelay = true,
            LeftClickCommand = new RelayCommand(ShowMainWindow),
            ContextFlyout = contextMenu,
        };
        _trayIcon.ForceCreate(enablesEfficiencyMode: false);
    }

    private void ShowMainWindow()
    {
        if (_window is null || _isExiting)
        {
            return;
        }

        _window.Show();
        _window.Activate();
        BringToForeground(_window);

        // The Windows 11 tray overflow can return focus to the previous window
        // right after the tray command runs. Re-assert foreground after it closes.
        _ = ActivateAfterTrayClosesAsync(_window);
    }

    private async Task ActivateAfterTrayClosesAsync(Window window)
    {
        await Task.Delay(150);
        if (_isExiting)
        {
            return;
        }

        window.DispatcherQueue.TryEnqueue(() =>
        {
            if (_isExiting)
            {
                return;
            }

            window.Activate();
            BringToForeground(window);
        });
    }

    private static void BringToForeground(Window window)
    {
        IntPtr windowHandle = WindowNative.GetWindowHandle(window);
        IntPtr foregroundHandle = GetForegroundWindow();
        if (windowHandle == IntPtr.Zero || foregroundHandle == windowHandle)
        {
            return;
        }

        uint foregroundThread = GetWindowThreadProcessId(foregroundHandle, out _);
        uint currentThread = GetCurrentThreadId();
        bool attached = foregroundThread != 0 &&
            foregroundThread != currentThread &&
            AttachThreadInput(currentThread, foregroundThread, true);

        try
        {
            ShowWindow(windowHandle, SwRestore);
            BringWindowToTop(windowHandle);
            SetForegroundWindow(windowHandle);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _window?.Close();
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        if (!_isExiting)
        {
            args.Handled = true;
            _window?.Hide();
            return;
        }

        Shutdown();
    }

    private void Shutdown()
    {
        _monitorCancellation?.Cancel();

        if (_monitorService is not null && _notificationService is not null)
        {
            _monitorService.NotificationRequested -= _notificationService.Show;
        }

        _notificationService?.Dispose();
        _monitorCancellation?.Dispose();
        _monitorCancellation = null;
    }

    private sealed class RelayCommand(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute();
    }
}
