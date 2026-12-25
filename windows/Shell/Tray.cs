using System.Runtime.InteropServices;

namespace Isoletta;

internal sealed class TrayIcon : IDisposable
{
    const uint NimAdd = 0x00000000, NimModify = 0x00000001, NimDelete = 0x00000002;
    const uint NifMessage = 0x00000001, NifIcon = 0x00000002, NifTip = 0x00000004;
    const uint WmTray = 0x8001;
    const int WmLButtonUp = 0x0202, WmRButtonUp = 0x0205, WmContextMenu = 0x007B;
    const uint MfString = 0x0000, MfSeparator = 0x0800, MfChecked = 0x0008;
    const uint TpmReturnCmd = 0x0100, TpmRightButton = 0x0002;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NotifyIconData
    {
        public uint Size;
        public IntPtr Window;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public uint InfoFlags;
        public Guid GuidItem;
        public IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativePoint { public int X, Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern uint ExtractIconEx(string file, int index, IntPtr large, out IntPtr small, uint count);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern uint ExtractIconEx(string file, int index, out IntPtr large, IntPtr small, uint count);
    [DllImport("user32.dll")] static extern IntPtr LoadIcon(IntPtr instance, IntPtr id);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(IntPtr menu, uint flags, nuint id, string? text);
    [DllImport("user32.dll")] static extern uint TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out NativePoint point);

    readonly IntPtr hwnd;
    readonly Sidebar host;
    readonly uint taskbarCreated;
    IntPtr icon;
    bool ownsIcon, added, disposed;

    public TrayIcon(IntPtr hwnd, Sidebar host)
    {
        this.hwnd = hwnd;
        this.host = host;
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        icon = LoadAppIcon(out ownsIcon);
        Add();
    }

    static IntPtr LoadAppIcon(out bool owned)
    {
        owned = false;
        string? exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            if (ExtractIconEx(exe, 0, IntPtr.Zero, out IntPtr small, 1) > 0 && small != 0)
            {
                owned = true;
                return small;
            }
            if (ExtractIconEx(exe, 0, out IntPtr large, IntPtr.Zero, 1) > 0 && large != 0)
            {
                owned = true;
                return large;
            }
        }
        return LoadIcon(IntPtr.Zero, (IntPtr)32512);
    }

    NotifyIconData MakeData(uint flags) => new()
    {
        Size = (uint)Marshal.SizeOf<NotifyIconData>(),
        Window = hwnd,
        Id = 1,
        Flags = flags,
        CallbackMessage = WmTray,
        Icon = icon,
        Tip = "Isoletta",
        Info = "",
        InfoTitle = ""
    };

    void Add()
    {
        if (disposed || hwnd == 0) return;
        var data = MakeData(NifMessage | NifIcon | NifTip);
        added = Shell_NotifyIcon(NimAdd, ref data);
    }

    public void RefreshLocale()
    {
        if (disposed || !added) return;
        var data = MakeData(NifTip);
        Shell_NotifyIcon(NimModify, ref data);
    }

    public void HandleMessage(int msg, IntPtr lParam, ref bool handled)
    {
        if (disposed) return;
        if (taskbarCreated != 0 && unchecked((uint)msg) == taskbarCreated)
        {
            Add();
            return;
        }
        if (msg != WmTray) return;
        int evt = unchecked((int)(lParam.ToInt64() & 0xFFFF));
        if (evt == WmLButtonUp)
        {
            handled = true;
            host.OpenPanel();
        }
        else if (evt is WmRButtonUp or WmContextMenu)
        {
            handled = true;
            ShowMenu();
        }
    }

    void ShowMenu()
    {
        IntPtr menu = CreatePopupMenu();
        if (menu == 0) return;
        uint command;
        try
        {
            AppendMenu(menu, MfString, 1, Tr("Paneli aç", "Open panel"));
            AppendMenu(menu, MfString, 2, host.IsIslandVisible
                ? Tr("Adayı gizle", "Hide Island")
                : Tr("Adayı göster", "Show Island"));
            AppendMenu(menu, MfString, 3, !host.IsFocusing
                ? Tr("Odağı başlat", "Start focus")
                : host.IsFocusPaused
                    ? Tr("Odağı sürdür", "Resume focus")
                    : Tr("Odağı duraklat", "Pause focus"));
            AppendMenu(menu, MfString | (host.IsAwake ? MfChecked : 0), 6, Tr("Ekranı açık tut", "Keep screen on"));
            AppendMenu(menu, MfString, 4, Tr("Panel ayarları", "Panel settings"));
            AppendMenu(menu, MfSeparator, 0, null);
            AppendMenu(menu, MfString, 5, Tr("Isoletta'yı kapat", "Quit Isoletta"));
            GetCursorPos(out var pt);
            SetForegroundWindow(hwnd);
            command = TrackPopupMenuEx(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, hwnd, IntPtr.Zero);
            PostMessage(hwnd, 0, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            DestroyMenu(menu);
        }

        switch (command)
        {
            case 1: host.OpenPanel(); break;
            case 2: host.ToggleIslandFromTray(); break;
            case 3: host.ToggleOrPauseFocus(); break;
            case 4: host.OpenSettings(); break;
            case 5: host.Close(); break;
            case 6: host.KeepAwake(!host.IsAwake); break;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (added)
        {
            var data = MakeData(0);
            Shell_NotifyIcon(NimDelete, ref data);
            added = false;
        }
        if (ownsIcon && icon != 0)
        {
            DestroyIcon(icon);
            icon = 0;
        }
    }
}
