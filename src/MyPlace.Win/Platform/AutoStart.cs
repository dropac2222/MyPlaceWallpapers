using System;
using Microsoft.Win32;

namespace MyPlace.Win.Platform;

/// <summary>Автозапуск вместе с Windows: запись в реестре текущего пользователя (права администратора не нужны).</summary>
public static class AutoStart
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MyPlaceWallpapers";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(ValueName) != null;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(KeyPath);
        if (enabled)
        {
            string exe = Environment.ProcessPath ?? "";
            key.SetValue(ValueName, "\"" + exe + "\" --background");
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
