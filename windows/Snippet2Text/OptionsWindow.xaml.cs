using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.System;

namespace Snippet2Text;

public sealed partial class OptionsWindow : Window
{
    private readonly Brush? _normalBorder;
    private bool _ready;
    private bool _capturing;
    private bool _allowExit;
    private DateTime _shownAt;
    private DateTime _dismissedAt;

    public OptionsWindow()
    {
        InitializeComponent();

        var presenter = OverlappedPresenter.Create();
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsResizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        ColorTitleBar();
        AppWindow.Resize(ScaledSize());
        AppWindow.Closing += OnClosing;
        Activated += OnActivated;

        _normalBorder = ShortcutCard.BorderBrush;
        Root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: true);

        var iconPng = Path.Combine(AppContext.BaseDirectory, "Assets", "Icon32.png");
        if (File.Exists(iconPng))
        {
            HeaderIcon.Source = new BitmapImage(new Uri(iconPng));
        }

        var iconFile = Path.Combine(AppContext.BaseDirectory, "Assets", "Snippet2Text.ico");
        if (File.Exists(iconFile))
        {
            AppWindow.SetIcon(iconFile);
        }
    }

    internal event EventHandler? ReadRequested;

    internal event EventHandler<HotkeyBinding>? HotkeyChosen;

    internal event EventHandler<bool>? ModeChanged;

    internal event EventHandler<bool>? StartupChanged;

    internal event EventHandler? QuitRequested;

    internal void Bind(AppSettings settings)
    {
        _ready = false;
        AsCopiedRadio.IsChecked = !settings.CleanText;
        CleanRadio.IsChecked = settings.CleanText;
        ShowHotkey(settings.Hotkey, null);
        _ready = true;
    }

    internal void SetStartup(bool enabled)
    {
        var wasReady = _ready;
        _ready = false;
        StartupCheck.IsChecked = enabled;
        _ready = wasReady;
    }

    internal void SetEngine(string description) => EngineText.Text = description;

    internal void SetStatus(string status) => StatusText.Text = status;

    internal void ShowPreview(string text)
    {
        PreviewText.Text = text;
        PreviewScroller.Visibility = Visibility.Visible;
    }

    internal void SetBusy(bool busy)
    {
        ReadButton.IsEnabled = !busy;
        ReadButton.Content = busy ? "Reading…" : "Read clipboard image";
    }

    internal void ShowHotkey(HotkeyBinding binding, string? error)
    {
        _capturing = false;
        ChangeShortcutButton.Content = "Change shortcut";
        ShortcutLabel.Text = binding.Display;
        ShortcutHint.Text = error ?? "Copy an image with Win+Shift+S, press this shortcut, then paste.";
        ShortcutCard.BorderBrush = error is null
            ? _normalBorder
            : BrushOr("SystemFillColorCriticalBrush", _normalBorder);
    }

    internal void ShowCentered()
    {
        var area = NativeMethods.WorkArea();
        var size = WindowSize();
        var x = area.Left + Math.Max(0, (area.Right - area.Left - size.Width) / 2);
        var y = area.Top + Math.Max(0, (area.Bottom - area.Top - size.Height) / 2);
        MoveAndShow(x, y);
    }

    // Tray left-click: open above the icon, or close if it is already open.
    internal void ToggleNearCursor()
    {
        // Clicking the icon deactivates an open window, which hides it just before
        // the click arrives. Don't reopen it in that case.
        if (AppWindow.IsVisible || (DateTime.UtcNow - _dismissedAt).TotalMilliseconds < 300)
        {
            CancelCapture();
            AppWindow.Hide();
            return;
        }

        NativeMethods.GetCursorPos(out var point);
        var size = WindowSize();
        var area = NativeMethods.WorkArea();
        var x = Math.Clamp(point.X - size.Width / 2, area.Left, Math.Max(area.Left, area.Right - size.Width));
        var y = Math.Clamp(point.Y - size.Height - 12, area.Top, Math.Max(area.Top, area.Bottom - size.Height));
        MoveAndShow(x, y);
    }

    internal void PrepareForExit() => _allowExit = true;

    private void MoveAndShow(int x, int y)
    {
        _shownAt = DateTime.UtcNow;
        AppWindow.Move(new PointInt32(x, y));
        AppWindow.Show();
        Activate();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        NativeMethods.SetForegroundWindow(hwnd);
        Root.Focus(FocusState.Programmatic);
    }

    private SizeInt32 WindowSize()
    {
        var size = AppWindow.Size;
        if (size.Width < 200 || size.Height < 200)
        {
            size = ScaledSize();
            AppWindow.Resize(size);
        }

        return size;
    }

    // Carbon grey-black title bar, the same shade as the dark window body.
    private void ColorTitleBar()
    {
        var carbon = Windows.UI.Color.FromArgb(255, 0x20, 0x20, 0x20);
        var hover = Windows.UI.Color.FromArgb(255, 0x38, 0x38, 0x38);
        var text = Windows.UI.Color.FromArgb(255, 0xF2, 0xF2, 0xF2);
        var dimmed = Windows.UI.Color.FromArgb(255, 0x8A, 0x8A, 0x8A);

        var bar = AppWindow.TitleBar;
        bar.BackgroundColor = carbon;
        bar.ForegroundColor = text;
        bar.InactiveBackgroundColor = carbon;
        bar.InactiveForegroundColor = dimmed;
        bar.ButtonBackgroundColor = carbon;
        bar.ButtonForegroundColor = text;
        bar.ButtonInactiveBackgroundColor = carbon;
        bar.ButtonInactiveForegroundColor = dimmed;
        bar.ButtonHoverBackgroundColor = hover;
        bar.ButtonHoverForegroundColor = text;
        bar.ButtonPressedBackgroundColor = hover;
        bar.ButtonPressedForegroundColor = text;
    }

    // AppWindow sizes are physical pixels, so scale for the display.
    private SizeInt32 ScaledSize()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = NativeMethods.GetDpiForWindow(hwnd) / 96d;
        var area = NativeMethods.WorkArea();
        return new SizeInt32(
            (int)(460 * scale),
            Math.Min((int)(760 * scale), area.Bottom - area.Top));
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowExit)
        {
            return;
        }

        args.Cancel = true;
        CancelCapture();
        sender.Hide();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated)
        {
            return;
        }

        if ((DateTime.UtcNow - _shownAt).TotalMilliseconds < 500)
        {
            return;
        }

        CancelCapture();
        if (AppWindow.IsVisible)
        {
            _dismissedAt = DateTime.UtcNow;
            AppWindow.Hide();
        }
    }

    private void Read_Click(object sender, RoutedEventArgs e) =>
        ReadRequested?.Invoke(this, EventArgs.Empty);

    private void Quit_Click(object sender, RoutedEventArgs e) =>
        QuitRequested?.Invoke(this, EventArgs.Empty);

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready)
        {
            return;
        }

        ModeChanged?.Invoke(this, CleanRadio.IsChecked == true);
    }

    private void Startup_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready)
        {
            return;
        }

        StartupChanged?.Invoke(this, StartupCheck.IsChecked == true);
    }

    private void ChangeShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (_capturing)
        {
            CancelCapture();
            return;
        }

        _capturing = true;
        ShortcutLabel.Text = "Press a shortcut";
        ShortcutHint.Text = "Hold Ctrl, Alt, Shift, or Win, then press a key. Esc cancels.";
        ChangeShortcutButton.Content = "Cancel";
        ShortcutCard.BorderBrush = BrushOr("AccentFillColorDefaultBrush", _normalBorder);
        Root.Focus(FocusState.Programmatic);
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_capturing)
        {
            return;
        }

        e.Handled = true;
        if (e.Key == VirtualKey.Escape)
        {
            CancelCapture();
            return;
        }

        if (IsModifier(e.Key))
        {
            return;
        }

        var modifiers = CurrentModifiers();
        if (modifiers == 0)
        {
            ShortcutHint.Text = "Add Ctrl, Alt, Shift, or the Windows key.";
            return;
        }

        _capturing = false;
        HotkeyChosen?.Invoke(this, new HotkeyBinding(modifiers, (uint)e.Key));
    }

    private void CancelCapture()
    {
        if (!_capturing)
        {
            return;
        }

        _capturing = false;
        ChangeShortcutButton.Content = "Change shortcut";
        ShortcutCard.BorderBrush = _normalBorder;
        ShortcutHint.Text = "Copy an image with Win+Shift+S, press this shortcut, then paste.";
    }

    private static bool IsModifier(VirtualKey key)
    {
        var virtualKey = (int)key;
        return virtualKey is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C
            or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5;
    }

    private static uint CurrentModifiers()
    {
        uint modifiers = 0;
        if (IsDown(0x11) || IsDown(0xA2) || IsDown(0xA3))
        {
            modifiers |= NativeMethods.MOD_CONTROL;
        }

        if (IsDown(0x12) || IsDown(0xA4) || IsDown(0xA5))
        {
            modifiers |= NativeMethods.MOD_ALT;
        }

        if (IsDown(0x10) || IsDown(0xA0) || IsDown(0xA1))
        {
            modifiers |= NativeMethods.MOD_SHIFT;
        }

        if (IsDown(0x5B) || IsDown(0x5C))
        {
            modifiers |= NativeMethods.MOD_WIN;
        }

        return modifiers;
    }

    private static bool IsDown(int virtualKey) => (NativeMethods.GetKeyState(virtualKey) & 0x8000) != 0;

    private static Brush? BrushOr(string key, Brush? fallback)
    {
        return Application.Current.Resources.TryGetValue(key, out var value) && value is Brush brush
            ? brush
            : fallback;
    }
}
