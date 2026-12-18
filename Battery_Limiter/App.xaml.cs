using Battery_Limiter.Services;
using Microsoft.UI.Xaml;

namespace Battery_Limiter;

public partial class App : Application
{
    private Window? _window;
    private BatteryMonitorService? _monitorService;
    private NotificationService? _notificationService;
    private CancellationTokenSource? _monitorCancellation;
    private Task? _monitorTask;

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
        _window.Activate();

        _monitorCancellation = new CancellationTokenSource();
        _monitorTask = Task.Run(
            () => _monitorService.RunAsync(_monitorCancellation.Token));
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _monitorCancellation?.Cancel();

        if (_monitorService is not null && _notificationService is not null)
        {
            _monitorService.NotificationRequested -= _notificationService.Show;
        }

        _notificationService?.Dispose();
    }
}
