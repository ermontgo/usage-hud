using System.Diagnostics;
using System.Runtime.InteropServices;
using Hud.Core;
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
        if (args.Any(arg => string.Equals(arg, "-RegisterProcessAsComServer", StringComparison.OrdinalIgnoreCase)))
        {
            RunWidgetServer();
            return;
        }

        RunSettings();
    }

    private static void RunWidgetServer()
    {
        try
        {
            ComWrappersSupport.InitializeComWrappers();
            AppHost.EnsureSession();
            AppHost.ShowSettings = SignalSettings;
            var server = new Thread(() =>
            {
                try
                {
                    WidgetComServer.Register();
                    StartupLog.Write("widget class registered");
                    var provider = new WidgetProvider();
                    while (true)
                    {
                        Thread.Sleep(PollSchedule.AgentsActive);
                        try
                        {
                            provider.PushAll();
                        }
                        catch (Exception exception)
                        {
                            StartupLog.Write(exception.ToString());
                        }
                    }
                }
                catch (Exception exception)
                {
                    StartupLog.Write(exception.ToString());
                }
            })
            {
                IsBackground = false,
                Name = "Usage HUD widget COM"
            };
            server.SetApartmentState(ApartmentState.MTA);
            server.Start();
            server.Join();
        }
        catch (Exception exception)
        {
            StartupLog.Write(exception.ToString());
        }
    }

    private static void SignalSettings()
    {
        try
        {
            using var show = EventWaitHandle.OpenExisting(ShowEventName);
            show.Set();
            return;
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The settings process is not running yet.
        }

        if (!string.IsNullOrWhiteSpace(Environment.ProcessPath))
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = true });
        }
    }

    private static void RunSettings()
    {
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
