using System.Text.Json;

namespace Snippet2Text;

internal sealed class HotkeyBinding
{
    public HotkeyBinding(uint modifiers, uint virtualKey)
    {
        Modifiers = modifiers;
        VirtualKey = virtualKey;
    }

    public static HotkeyBinding Default { get; } = new(
        NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT,
        0x4F);

    public uint Modifiers { get; }

    public uint VirtualKey { get; }

    public string Display
    {
        get
        {
            var parts = new List<string>();
            if ((Modifiers & NativeMethods.MOD_WIN) != 0)
            {
                parts.Add("Win");
            }

            if ((Modifiers & NativeMethods.MOD_CONTROL) != 0)
            {
                parts.Add("Ctrl");
            }

            if ((Modifiers & NativeMethods.MOD_ALT) != 0)
            {
                parts.Add("Alt");
            }

            if ((Modifiers & NativeMethods.MOD_SHIFT) != 0)
            {
                parts.Add("Shift");
            }

            parts.Add(KeyName(VirtualKey));
            return string.Join("+", parts);
        }
    }

    public static string KeyName(uint virtualKey)
    {
        if (virtualKey is >= 0x41 and <= 0x5A)
        {
            return ((char)virtualKey).ToString();
        }

        if (virtualKey is >= 0x30 and <= 0x39)
        {
            return ((char)virtualKey).ToString();
        }

        if (virtualKey is >= 0x70 and <= 0x87)
        {
            return "F" + (virtualKey - 0x6F);
        }

        if (virtualKey is >= 0x60 and <= 0x69)
        {
            return "Num" + (virtualKey - 0x60);
        }

        return virtualKey switch
        {
            0x20 => "Space",
            0x0D => "Enter",
            0x09 => "Tab",
            0x2D => "Insert",
            0x2E => "Delete",
            0x24 => "Home",
            0x23 => "End",
            0x21 => "Page Up",
            0x22 => "Page Down",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            0xBA => ";",
            0xBB => "=",
            0xBC => ",",
            0xBD => "-",
            0xBE => ".",
            0xBF => "/",
            0xC0 => "`",
            0xDB => "[",
            0xDC => "\\",
            0xDD => "]",
            0xDE => "'",
            0x6B => "Num +",
            0x6D => "Num -",
            0x6A => "Num *",
            0x6F => "Num /",
            _ => "Key " + virtualKey
        };
    }
}

internal sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public bool CleanText { get; set; }

    public bool RunAtStartup { get; set; }

    public bool ShowOptionsOnLaunch { get; set; } = true;

    public uint HotkeyModifiers { get; set; } = HotkeyBinding.Default.Modifiers;

    public uint HotkeyVirtualKey { get; set; } = HotkeyBinding.Default.VirtualKey;

    public HotkeyBinding Hotkey => new(HotkeyModifiers, HotkeyVirtualKey);

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Snippet2Text",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings();
            }

            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions)
                ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        var directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        var json = JsonSerializer.Serialize(this, JsonOptions);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, FilePath, overwrite: true);
    }
}
