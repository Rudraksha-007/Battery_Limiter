
using System.Runtime.InteropServices;

namespace Battery_Limiter.Services;

public enum PowerSource
{
    Unknown,
    AC,
    Battery
}

public static class PowerStatusService
{
    // Windows API data structure
    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    // Import the native Windows function
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(
        out SystemPowerStatus status
    );

    public static PowerSource GetCurrentPowerSource()
    {
        if (!GetSystemPowerStatus(out var status))
            return PowerSource.Unknown;

        return status.ACLineStatus switch
        {   
            0 => PowerSource.Battery,
            1 => PowerSource.AC,
            _ => PowerSource.Unknown
        };
    }

    public static bool isBatteryInstalled()
    {
        if (!GetSystemPowerStatus(out var status))
            return false;
        if (status.BatteryFlag==255) //255 indicates unknown status, no fucking battery.
            return false;
        return status.BatteryFlag != 128; //128 indicates no battery is installed
    }


    public static int GetBatteryPercentage()
    {
        if (!GetSystemPowerStatus(out var status))
            return -1;

        if (status.BatteryLifePercent == 255)
            return -1; // Percentage is unknown.

        return status.BatteryLifePercent;
    }
}