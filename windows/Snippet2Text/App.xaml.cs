using Microsoft.UI.Xaml;

namespace Snippet2Text;

public partial class App : Application
{
    private SingleInstance? _instance;
    private OptionsWindow? _window;
    private MessageWindow? _messages;
    private TrayIcon? _tray;
    private GlobalHotkey? _hotkey;
    private AppSettings _settings = new();
    private int _busy;

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (LaunchOptions.Once)
        {
            await RunOnceAsync();
            return;
        }

        OptionsWindow? window = null;
        if (!SingleInstance.TryBecomePrimary(
                () => window?.DispatcherQueue.TryEnqueue(() => window.ShowCentered()),
                out var instance))
        {
            Exit();
            return;
        }

        _instance = instance;
        _settings = AppSettings.Load();
        window = new OptionsWindow();
        _window = window;
        window.Bind(_settings);
        window.ReadRequested += (_, _) => _ = ReadAsync();
        window.HotkeyChosen += (_, binding) => ApplyHotkey(binding, persist: true);
        window.ModeChanged += (_, clean) =>
        {
            _settings.CleanText = clean;
            SaveSettings();
        };
        window.StartupChanged += async (_, enabled) => await SetStartupAsync(enabled);
        window.QuitRequested += (_, _) => Quit();

        try
        {
            _messages = new MessageWindow();
            _messages.HotkeyPressed += (_, _) => _ = ReadAsync();
            _messages.TrayClicked += (_, _) => window.DispatcherQueue.TryEnqueue(window.ToggleNearCursor);
            _messages.MenuRequested += (_, _) => _ = ShowTrayMenuAsync();
            _tray = new TrayIcon(_messages.Handle);
            _tray.Add(ToolTip());
            _hotkey = new GlobalHotkey(_messages.Handle);
        }
        catch (Exception ex)
        {
            window.SetStatus(ex.Message);
            window.ShowCentered();
            return;
        }

        window.SetEngine(SafeEngineDescription());
        var registered = ApplyHotkey(_settings.Hotkey, persist: false);
        window.SetStartup(await StartupRegistration.IsEnabledAsync());

        if (_settings.ShowOptionsOnLaunch || !registered)
        {
            _settings.ShowOptionsOnLaunch = false;
            SaveSettings();
            window.ShowCentered();
        }
    }

    private async Task RunOnceAsync()
    {
        try
        {
            var text = await ClipboardOcr.ExtractAsync(LaunchOptions.Clean);
            ClipboardOcr.SetText(text);
            Console.WriteLine(text);
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            Environment.Exit(1);
        }
    }

    private async Task ShowTrayMenuAsync()
    {
        // Re-read every time: startup can be changed in Windows Settings.
        var startup = await StartupRegistration.IsEnabledAsync();
        switch (_messages?.ShowMenu(_settings.CleanText, startup))
        {
            case TrayCommand.Read:
                await ReadAsync();
                break;
            case TrayCommand.CleanText:
                _settings.CleanText = !_settings.CleanText;
                SaveSettings();
                _window?.Bind(_settings);
                break;
            case TrayCommand.Options:
                _window?.ShowCentered();
                break;
            case TrayCommand.Startup:
                await SetStartupAsync(!startup);
                break;
            case TrayCommand.Quit:
                Quit();
                break;
        }
    }

    private async Task ReadAsync()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            _window?.SetBusy(true);
            _window?.SetStatus("Reading the clipboard image…");
            var text = await ClipboardOcr.ExtractAsync(_settings.CleanText);
            ClipboardOcr.SetText(text);
            var preview = text.Length > 240 ? text[..240] + "…" : text;
            var title = _settings.CleanText ? "Copied letters and numbers" : "Copied to clipboard";
            _tray?.Notify(title, preview, error: false);
            _window?.ShowPreview(text);
            _window?.SetStatus(title + ". Paste it anywhere.");
        }
        catch (Exception ex)
        {
            var message = ex is OcrException ? ex.Message : "Couldn't read that image. " + ex.Message;
            _tray?.Notify("Couldn't read that image", message, error: true);
            _window?.SetStatus(message);
        }
        finally
        {
            _window?.SetBusy(false);
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private bool ApplyHotkey(HotkeyBinding binding, bool persist)
    {
        _settings.HotkeyModifiers = binding.Modifiers;
        _settings.HotkeyVirtualKey = binding.VirtualKey;
        if (persist)
        {
            SaveSettings();
        }

        var registered = _hotkey?.TryRegister(binding) ?? false;
        _window?.ShowHotkey(
            binding,
            registered ? null : "That shortcut is already used by another app.");
        _tray?.SetToolTip(ToolTip());
        return registered;
    }

    private async Task SetStartupAsync(bool enabled)
    {
        var error = await StartupRegistration.SetEnabledAsync(enabled);
        if (error is not null)
        {
            _window?.SetStartup(false);
            _window?.SetStatus(error);
            _tray?.Notify("Couldn't change Run at startup", error, error: true);
            _settings.RunAtStartup = false;
        }
        else
        {
            _settings.RunAtStartup = enabled;
            _window?.SetStartup(enabled);
        }

        SaveSettings();
    }

    private void SaveSettings()
    {
        try
        {
            _settings.Save();
        }
        catch (Exception ex)
        {
            _window?.SetStatus("Couldn't save settings. " + ex.Message);
        }
    }

    private string ToolTip() => "Snippet2Text · " + _settings.Hotkey.Display;

    private static string SafeEngineDescription()
    {
        try
        {
            return ClipboardOcr.EngineDescription();
        }
        catch (Exception)
        {
            return "Windows OCR";
        }
    }

    private void Quit()
    {
        _hotkey?.Dispose();
        _tray?.Dispose();
        _messages?.Dispose();
        _window?.PrepareForExit();
        _window?.Close();
        _instance?.Dispose();
        Exit();
    }
}
