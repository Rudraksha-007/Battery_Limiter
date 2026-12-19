using Microsoft.Win32;
using System;

namespace Battery_Limiter.Services;

public static class AutostartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "BatteryLimiter";
    public const string TrayArgument = "--tray";

    private static string? BuildCommand()
    {
        string? executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return null;
        }

        return $"\"{executablePath}\" {TrayArgument}";
    }

    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) is string value &&
                   !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            using RegistryKey key =
                Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)!;

            if (enabled)
            {
                string? command = BuildCommand();
                if (command is null)
                {
                    return false;
                }

                key.SetValue(ValueName, command, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void EnsureCommandUpToDate()
    {
        try
        {
            using RegistryKey? key =
                Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key?.GetValue(ValueName) is not string current ||
                string.IsNullOrWhiteSpace(current))
            {
                return;
            }

            string? command = BuildCommand();
            if (command is null || string.Equals(current, command, StringComparison.Ordinal))
            {
                return;
            }

            key.SetValue(ValueName, command, RegistryValueKind.String);
        }
        catch
        {
            // Keep the existing startup entry if it cannot be updated.
        }
    }
}
