namespace Snippet2Text;

internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _show;
    private readonly RegisteredWaitHandle _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle show, RegisteredWaitHandle wait)
    {
        _mutex = mutex;
        _show = show;
        _wait = wait;
    }

    public static bool TryBecomePrimary(Action onShowRequested, out SingleInstance? instance)
    {
        instance = null;
        var mutex = new Mutex(false, @"Local\Snippet2Text");
        var ownsMutex = false;
        try
        {
            ownsMutex = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            ownsMutex = true;
        }

        if (!ownsMutex)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(@"Local\Snippet2Text.Show");
                existing.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }

            mutex.Dispose();
            return false;
        }

        var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Snippet2Text.Show");
        var wait = ThreadPool.RegisterWaitForSingleObject(
            show,
            (_, _) => onShowRequested(),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
        instance = new SingleInstance(mutex, show, wait);
        return true;
    }

    public void Dispose()
    {
        _wait.Unregister(null);
        _show.Dispose();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
        }

        _mutex.Dispose();
    }
}
