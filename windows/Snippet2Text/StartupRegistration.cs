using Microsoft.Win32;

namespace Snippet2Text;

internal static class StartupRegistration
{
    private const string TaskId = "Snippet2TextStartup";
    private const string RunValueName = "Snippet2Text";

    public static async Task<bool> IsEnabledAsync()
    {
        try
        {
            var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
            return task.State == Windows.ApplicationModel.StartupTaskState.Enabled
                || task.State == Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
        }
        catch (Exception)
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
            return key?.GetValue(RunValueName) is string;
        }
    }

    public static async Task<string?> SetEnabledAsync(bool enabled)
    {
        try
        {
            var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
            if (!enabled)
            {
                if (task.State == Windows.ApplicationModel.StartupTaskState.Enabled)
                {
                    task.Disable();
                }

                return null;
            }

            if (task.State is Windows.ApplicationModel.StartupTaskState.Enabled
                or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy)
            {
                return null;
            }

            var result = await task.RequestEnableAsync();
            return result switch
            {
                Windows.ApplicationModel.StartupTaskState.Enabled => null,
                Windows.ApplicationModel.StartupTaskState.DisabledByUser =>
                    "Windows is blocking startup. Turn on Snippet2Text in Settings, Apps, Startup.",
                Windows.ApplicationModel.StartupTaskState.DisabledByPolicy =>
                    "Startup is turned off by a policy on this PC.",
                _ => "Windows did not allow Snippet2Text to start with the PC."
            };
        }
        catch (Exception)
        {
            return SetRunKey(enabled);
        }
    }

    private static string? SetRunKey(bool enabled)
    {
        var path = Environment.ProcessPath;
        if (string.IsNullOrEmpty(path))
        {
            return "Couldn't find this app's location to start it with Windows.";
        }

        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (key is null)
        {
            return "Couldn't save the startup setting.";
        }

        if (enabled)
        {
            key.SetValue(RunValueName, $"\"{path}\"");
        }
        else
        {
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
        }

        return null;
    }
}
