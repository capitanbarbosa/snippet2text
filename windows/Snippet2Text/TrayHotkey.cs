using System.Runtime.InteropServices;

namespace Snippet2Text;

internal enum TrayCommand
{
    None,
    Read,
    CleanText,
    Options,
    Startup,
    Quit
}

internal sealed class MessageWindow : IDisposable
{
    private readonly WndProc _wndProc;

    public MessageWindow()
    {
        _wndProc = WindowProc;
        var instance = NativeMethods.GetModuleHandle(null);
        var windowClass = new NativeMethods.WndClass
        {
            WndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            Instance = instance,
            ClassName = "Snippet2Text.MessageWindow"
        };

        NativeMethods.RegisterClass(ref windowClass);

        // Hidden top-level window (not message-only) so it can own the tray menu.
        Handle = NativeMethods.CreateWindowEx(
            0,
            windowClass.ClassName,
            "Snippet2Text",
            0,
            0,
            0,
            0,
            0,
            IntPtr.Zero,
            IntPtr.Zero,
            instance,
            IntPtr.Zero);

        if (Handle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Couldn't create the shortcut window. " + Marshal.GetLastWin32Error());
        }
    }

    private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    public IntPtr Handle { get; }

    public event EventHandler? HotkeyPressed;

    public event EventHandler? TrayClicked;

    public event EventHandler? MenuRequested;

    public TrayCommand ShowMenu(bool cleanText, bool runAtStartup)
    {
        var menu = NativeMethods.CreatePopupMenu();
        try
        {
            Add(menu, TrayCommand.Options, "Open Snippet2Text");
            Add(menu, TrayCommand.Read, "Extract text from clipboard");
            Add(menu, TrayCommand.CleanText, "Letters and numbers only", cleanText);
            NativeMethods.AppendMenu(menu, NativeMethods.MF_SEPARATOR, 0, null);
            Add(menu, TrayCommand.Startup, "Run at startup", runAtStartup);
            Add(menu, TrayCommand.Quit, "Quit Snippet2Text");
            NativeMethods.SetMenuDefaultItem(menu, (uint)TrayCommand.Options, 0);

            NativeMethods.GetCursorPos(out var point);
            NativeMethods.SetForegroundWindow(Handle);
            var command = NativeMethods.TrackPopupMenuEx(
                menu,
                NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_NONOTIFY | NativeMethods.TPM_RETURNCMD,
                point.X,
                point.Y,
                Handle,
                IntPtr.Zero);
            NativeMethods.PostMessage(Handle, NativeMethods.WM_NULL, IntPtr.Zero, IntPtr.Zero);
            return (TrayCommand)command;
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }

    private static void Add(IntPtr menu, TrayCommand command, string text, bool isChecked = false)
    {
        var flags = NativeMethods.MF_STRING | (isChecked ? NativeMethods.MF_CHECKED : 0);
        NativeMethods.AppendMenu(menu, flags, (nuint)(uint)command, text);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(Handle);
        }
    }

    private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
            return IntPtr.Zero;
        }

        if (msg == NativeMethods.TrayCallbackMessage)
        {
            var mouse = (int)lParam & 0xFFFF;
            // Version 4 icons get NIN_SELECT for a left-click and WM_CONTEXTMENU for a right-click.
            // The raw button messages arrive too and are ignored, so one click acts once.
            if (mouse is NativeMethods.NIN_SELECT or NativeMethods.NIN_KEYSELECT)
            {
                TrayClicked?.Invoke(this, EventArgs.Empty);
            }
            else if (mouse == NativeMethods.WM_CONTEXTMENU)
            {
                MenuRequested?.Invoke(this, EventArgs.Empty);
            }

            return IntPtr.Zero;
        }

        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }
}

internal sealed class TrayIcon : IDisposable
{
    private readonly IntPtr _window;
    private IntPtr _icon;
    private bool _ownsIcon;
    private bool _added;

    public TrayIcon(IntPtr window)
    {
        _window = window;
        (_icon, _ownsIcon) = LoadIcon();
    }

    public void Add(string toolTip)
    {
        var data = CreateData(toolTip);
        if (!NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref data))
        {
            throw new InvalidOperationException("Couldn't add the taskbar icon.");
        }

        data.uTimeoutOrVersion = NativeMethods.NOTIFYICON_VERSION_4;
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_SETVERSION, ref data);
        _added = true;
    }

    public void SetToolTip(string toolTip)
    {
        if (!_added)
        {
            return;
        }

        var data = CreateData(toolTip);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
    }

    public void Notify(string title, string body, bool error)
    {
        if (!_added)
        {
            return;
        }

        var data = CreateData("Snippet2Text");
        data.uFlags |= NativeMethods.NIF_INFO;
        data.szInfoTitle = Trim(title, 63);
        data.szInfo = Trim(string.IsNullOrWhiteSpace(body) ? " " : body, 255);
        data.dwInfoFlags = NativeMethods.NIIF_NOSOUND | (error ? NativeMethods.NIIF_ERROR : NativeMethods.NIIF_INFO);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = CreateData("Snippet2Text");
            NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
            _added = false;
        }

        if (_ownsIcon && _icon != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }
    }

    private NativeMethods.NotifyIconData CreateData(string toolTip)
    {
        return new NativeMethods.NotifyIconData
        {
            cbSize = Marshal.SizeOf<NativeMethods.NotifyIconData>(),
            hWnd = _window,
            uID = 1,
            uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP | NativeMethods.NIF_SHOWTIP,
            uCallbackMessage = NativeMethods.TrayCallbackMessage,
            hIcon = _icon,
            szTip = Trim(toolTip, 127),
            szInfo = string.Empty,
            szInfoTitle = string.Empty
        };
    }

    private static (IntPtr Handle, bool Owned) LoadIcon()
    {
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            var extracted = NativeMethods.ExtractIconEx(exe, 0, out var large, out var small, 1);
            if (extracted > 0 && small != IntPtr.Zero)
            {
                if (large != IntPtr.Zero)
                {
                    NativeMethods.DestroyIcon(large);
                }

                return (small, true);
            }

            if (large != IntPtr.Zero)
            {
                return (large, true);
            }
        }

        var file = Path.Combine(AppContext.BaseDirectory, "Assets", "Snippet2Text.ico");
        if (File.Exists(file))
        {
            var loaded = NativeMethods.LoadImage(IntPtr.Zero, file, NativeMethods.IMAGE_ICON, 32, 32, NativeMethods.LR_LOADFROMFILE);
            if (loaded != IntPtr.Zero)
            {
                return (loaded, true);
            }
        }

        return (NativeMethods.LoadIcon(IntPtr.Zero, (IntPtr)32512), false);
    }

    private static string Trim(string value, int max)
    {
        var flat = value.Replace("\r", " ").Replace("\n", " ");
        return flat.Length <= max ? flat : flat[..max];
    }
}

internal sealed class GlobalHotkey : IDisposable
{
    private readonly IntPtr _window;
    private readonly int _id;
    private bool _registered;

    public GlobalHotkey(IntPtr window, int id = 1)
    {
        _window = window;
        _id = id;
    }

    public bool TryRegister(HotkeyBinding binding)
    {
        Unregister();
        var modifiers = binding.Modifiers | NativeMethods.MOD_NOREPEAT;
        _registered = NativeMethods.RegisterHotKey(_window, _id, modifiers, binding.VirtualKey);
        return _registered;
    }

    public void Dispose() => Unregister();

    private void Unregister()
    {
        if (_registered)
        {
            NativeMethods.UnregisterHotKey(_window, _id);
            _registered = false;
        }
    }
}
