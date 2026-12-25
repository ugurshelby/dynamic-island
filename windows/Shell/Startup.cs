using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Isoletta;

internal static class Startup
{
    const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "Isoletta";
    public const int WmHotkey = 0x0312;
    public const int PanelHotKey = 1, IslandHotKey = 2, MicrophoneHotKey = 3;
    const uint ModAlt = 0x0001, ModControl = 0x0002, ModNoRepeat = 0x4000;
    const uint VkK = 0x4B, VkA = 0x41, VkM = 0x4D;

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int index, int value);

    static string? CommandLine() =>
        Environment.ProcessPath is { Length: > 0 } path ? $"\"{path}\"" : null;

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception) { return false; }
    }

    public static void RepairAutoStart()
    {
        try
        {
            string? expected = CommandLine();
            if (expected == null) return;
            using var read = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            if (read?.GetValue(ValueName) is not string existing || string.IsNullOrWhiteSpace(existing)) return;
            if (string.Equals(existing, expected, StringComparison.OrdinalIgnoreCase)) return;
            // An entry with its own arguments was written by the user.
            if (existing.Trim() is not ['"', .., '"'] entry || entry[1..^1].Contains('"')) return;
            // Only a moved folder needs repair; another working copy keeps its own entry.
            if (System.IO.File.Exists(existing.Trim().Trim('"'))) return;
            using var write = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
            write?.SetValue(ValueName, expected, RegistryValueKind.String);
        }
        catch (Exception) { }
    }

    public static string? SetAutoStart(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true) ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key == null) return Tr("Başlangıç ayarı güncellenemedi", "Could not update startup setting");
            if (enable)
            {
                string? command = CommandLine();
                if (command == null) return Tr("Uygulama yolu bulunamadı", "App path not found");
                key.SetValue(ValueName, command, RegistryValueKind.String);
            }
            else key.DeleteValue(ValueName, false);
            return null;
        }
        catch (Exception) { return Tr("Başlangıç ayarı güncellenemedi", "Could not update startup setting"); }
    }

    public static string? RegisterHotKeys(IntPtr hwnd)
    {
        UnregisterHotKeys(hwnd);
        if (hwnd == 0) return null;
        uint mods = ModControl | ModAlt | ModNoRepeat;
        var taken = new[] { (PanelHotKey, VkK), (IslandHotKey, VkA), (MicrophoneHotKey, VkM) }
            .Where(k => !RegisterHotKey(hwnd, k.Item1, mods, k.Item2)).Select(k => "Ctrl+Alt+" + (char)k.Item2).ToArray();
        if (taken.Length == 0) return null;
        if (taken.Length > 1)
            return Tr("Klavye kısayolları kaydedilemedi", "Could not register keyboard shortcuts");
        return Tr(taken[0] + " başka bir uygulamada kullanımda", taken[0] + " is in use by another app");
    }

    public static void UnregisterHotKeys(IntPtr hwnd)
    {
        if (hwnd == 0) return;
        UnregisterHotKey(hwnd, PanelHotKey);
        UnregisterHotKey(hwnd, IslandHotKey);
        UnregisterHotKey(hwnd, MicrophoneHotKey);
    }

    public static void HideFromAltTab(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == 0) return;
        int ex = GetWindowLong(hwnd, -20);
        SetWindowLong(hwnd, -20, (ex | 0x00000080) & ~0x00040000);
    }
}
