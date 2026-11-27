using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WinRT;

namespace Hud.Windows;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ComWrappersSupport.InitializeComWrappers();
        var comServer = args.Any(arg => arg.Equals("-RegisterProcessAsComServer", StringComparison.OrdinalIgnoreCase));
        if (comServer)
        {
            var registrar = new Thread(WidgetComServer.Register)
            {
                IsBackground = true,
                Name = "Usage HUD widget COM"
            };
            registrar.SetApartmentState(ApartmentState.MTA);
            registrar.Start();
        }

        Application.Start(context =>
        {
            var queue = DispatcherQueue.GetForCurrentThread();
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(queue));
            _ = new App(comServer);
        });
    }
}
