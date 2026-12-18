using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Battery_Limiter.Services;

public class BatteryMonitorService
{
    private (int UpperLimit, int LowerLimit) _limits;
    private bool _alertActive = false;

    // UI -> Worker communication
    private readonly Channel<byte> _reloadChannel =
        Channel.CreateBounded<byte>(
            new BoundedChannelOptions(1)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropWrite
            });

    public BatteryMonitorService(
        (int UpperLimit, int LowerLimit) limits)
    {
        _limits = limits;
    }

    // Called by UI after successfully saving configuration
    public void RequestReload()
    {
        _reloadChannel.Writer.TryWrite(0);
    }

    // Background monitoring loop
    public async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(5));

        CheckBattery();

        Task<bool> timerTask =
            timer.WaitForNextTickAsync(token).AsTask();

        Task<bool> reloadTask =
            _reloadChannel.Reader.WaitToReadAsync(token).AsTask();

        try
        {
            while (true)
            {
                await Task.WhenAny(timerTask, reloadTask);

                // Periodic battery check
                if (timerTask.IsCompleted)
                {
                    if (!await timerTask)
                        break;

                    CheckBattery();

                    timerTask =
                        timer.WaitForNextTickAsync(token).AsTask();
                }

                // Configuration reload request
                if (reloadTask.IsCompleted)
                {
                    if (!await reloadTask)
                        break;

                    while (_reloadChannel.Reader.TryRead(out _))
                    {
                    }

                    _limits = ConfigurationService.load();

                    CheckBattery();

                    reloadTask =
                        _reloadChannel.Reader.WaitToReadAsync(token).AsTask();
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Worker stopped.
        }
    }

    private void CheckBattery()
    {
        // 1. Verify that a battery is installed.
        if (!PowerStatusService.isBatteryInstalled())
        {
            _alertActive = false;
            return;
        }

        // 2. Collect current battery information.
        PowerSource source = PowerStatusService.GetCurrentPowerSource();
        int batteryLevel = PowerStatusService.GetBatteryPercentage();

        if (batteryLevel is < 0 or > 100)
            return;

        // 3. Evaluate conditions.
        bool isPluggedIn = source == PowerSource.AC;

        string? notification = null;

        if (isPluggedIn && batteryLevel >= _limits.UpperLimit)
        {
            notification = "Battery has reached the upper charging limit.";
        }
        else if (batteryLevel < _limits.LowerLimit)
        {
            notification = "Battery has dropped below the lower limit.";
        }

        // 4. Notify only when a condition becomes active.
        bool conditionActive = notification != null;

        if (conditionActive && !_alertActive)
        {
            NotificationRequested?.Invoke(notification!);
        }

        _alertActive = conditionActive;
    }
    public event Action<string>? NotificationRequested;
}