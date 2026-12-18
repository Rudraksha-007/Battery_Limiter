using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace Battery_Limiter.Services;

public sealed class NotificationService : IDisposable
{
    private readonly DispatcherQueue? _dispatcherQueue;
    private bool _isRegistered;

    public NotificationService()
    {
        // The notification manager is created on the UI thread, so keep the
        // dispatcher queue to marshal Show calls coming from the monitor thread.
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        try
        {
            AppNotificationManager.Default.Register();
            _isRegistered = true;
        }
        catch
        {
            // Notifications are optional. The monitor can keep running if the
            // OS or deployment does not support app notifications.
            _isRegistered = false;
        }
    }

    public void Show(string message)
    {
        if (!_isRegistered)
        {
            return;
        }

        if (_dispatcherQueue is null || _dispatcherQueue.HasThreadAccess)
        {
            ShowCore(message);
        }
        else
        {
            _dispatcherQueue.TryEnqueue(() => ShowCore(message));
        }
    }

    private void ShowCore(string message)
    {
        if (!_isRegistered)
        {
            return;
        }

        try
        {
            var notification = new AppNotificationBuilder()
                .AddText("Battery Limiter")
                .AddText(message)
                .BuildNotification();

            AppNotificationManager.Default.Show(notification);
        }
        catch
        {
            // A failed notification must never take down the monitor loop.
        }
    }

    public void Dispose()
    {
        if (!_isRegistered)
        {
            return;
        }

        _isRegistered = false;

        try
        {
            AppNotificationManager.Default.Unregister();
        }
        catch
        {
            // Nothing else to clean up if unregistering fails.
        }
    }
}
