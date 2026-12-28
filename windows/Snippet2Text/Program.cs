using System.Text;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Win32.SafeHandles;

namespace Snippet2Text;

internal static class LaunchOptions
{
    public static bool Once { get; set; }

    public static bool Clean { get; set; }
}

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        if (Has(args, "--self-test"))
        {
            AttachConsole();
            try
            {
                TextCleaner.Verify();
                Console.WriteLine("self-test ok");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                Environment.ExitCode = 1;
            }

            return;
        }

        LaunchOptions.Once = Has(args, "--once");
        LaunchOptions.Clean = Has(args, "--clean");
        if (LaunchOptions.Once)
        {
            AttachConsole();
        }

        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }

    private static bool Has(string[] args, string flag) =>
        args.Any(arg => arg.Equals(flag, StringComparison.OrdinalIgnoreCase));

    private static void AttachConsole()
    {
        if (!NativeMethods.AttachConsole(-1))
        {
            NativeMethods.AllocConsole();
        }

        Console.SetOut(Writer(NativeMethods.STD_OUTPUT_HANDLE));
        Console.SetError(Writer(NativeMethods.STD_ERROR_HANDLE));
        Console.OutputEncoding = Encoding.UTF8;
    }

    private static StreamWriter Writer(int standardHandle)
    {
        var handle = new SafeFileHandle(NativeMethods.GetStdHandle(standardHandle), ownsHandle: false);
        return new StreamWriter(new FileStream(handle, FileAccess.Write)) { AutoFlush = true };
    }
}
