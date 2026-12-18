using System;
using System.Threading;
using System.Threading.Tasks;

namespace Battery_Limiter.Services;

public class BatteryMonitorService
{
    public async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(5)
        );

        while (await timer.WaitForNextTickAsync(token)
                          .ConfigureAwait(false))
        {

            
        }
    }
}