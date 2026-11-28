using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WinRT;

namespace Hud.Windows;

public static class Program
{
    private const string MutexName = @"Local\UsageHUD";
    private const string ShowEventName = @"Local\UsageHUD.Show";

    [STAThread]
    public static void Main(string[] args)
    {
        StartupLog.Write("launch " + string.Join(' ', args));
        using var show = new EventWaitHandle(false, EventResetMode.ManualReset, ShowEventName);
        using var mutex = new Mutex(false, MutexName);
        try
        {
            if (!mutex.WaitOne(0))
            {
                show.Set();
                return;
            }
        }
        catch (AbandonedMutexException)
        {
            // The previous process exited while it held the mutex. This launch owns it now.
        }

        try
        {
            ComWrappersSupport.InitializeComWrappers();
            var registrar = new Thread(() =>
            {
                try
                {
                    WidgetComServer.Register();
                    StartupLog.Write("widget class registered");
                }
                catch (Exception exception)
                {
                    StartupLog.Write(exception.ToString());
                }

                Thread.Sleep(Timeout.Infinite);
            })
            {
                IsBackground = false,
                Name = "Usage HUD widget COM"
            };
            registrar.SetApartmentState(ApartmentState.MTA);
            registrar.Start();

            Application.Start(context =>
            {
                var queue = DispatcherQueue.GetForCurrentThread();
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(queue));
                var app = new App();
                var watcher = new Thread(() =>
                {
                    while (show.WaitOne())
                    {
                        show.Reset();
                        app.ShowSettings();
                    }
                })
                {
                    IsBackground = true,
                    Name = "Usage HUD show"
                };
                watcher.Start();
            });
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
            _ = Native.MessageBoxW(IntPtr.Zero, exception.Message, "Usage HUD", 0x10);
        }
    }

    private static class Native
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
    }
}

public static class StartupLog
{
    public static void Write(string message)
    {
        try
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UsageHUD");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "startup.log"), $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // A log failure should not stop the window from opening.
        }
    }
}
