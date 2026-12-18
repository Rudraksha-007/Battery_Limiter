using Battery_Limiter.Services;
PowerSource source = PowerStatusService.GetCurrentPowerSource();
Console.WriteLine($"Current power source: {source}");
Console.WriteLine("Press any key to exit...");
Console.ReadKey();