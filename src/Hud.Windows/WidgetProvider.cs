using System.Runtime.InteropServices;
using Hud.Core;
using Microsoft.Windows.Widgets.Providers;
using WinRT;

namespace Hud.Windows;

[ComVisible(true)]
[Guid("B7C2A1E4-5F30-4C1A-9D2E-8A6F0C3B71D4")]
[ComDefaultInterface(typeof(IWidgetProvider))]
public sealed class WidgetProvider : IWidgetProvider
{
    public const string Clsid = "B7C2A1E4-5F30-4C1A-9D2E-8A6F0C3B71D4";
    private readonly Dictionary<string, string> _sizes = new(StringComparer.Ordinal);
    private readonly string _template = AdaptiveCardBuilder.Template();

    public WidgetProvider()
    {
        TryRecover();
    }

    public void CreateWidget(WidgetContext widgetContext)
    {
        _sizes[widgetContext.Id] = "small";
        Push(widgetContext.Id);
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        _sizes.Remove(widgetId);
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs)
    {
        var verb = actionInvokedArgs.Verb;
        if (string.Equals(verb, "openSettings", StringComparison.Ordinal))
        {
            AppHost.ShowSettings?.Invoke();
        }
    }

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
    {
        var size = contextChangedArgs.WidgetContext.Size.ToString();
        _sizes[contextChangedArgs.WidgetContext.Id] = size;
        Push(contextChangedArgs.WidgetContext.Id);
    }

    public void Activate(WidgetContext widgetContext)
    {
        _sizes.TryAdd(widgetContext.Id, widgetContext.Size.ToString());
        Push(widgetContext.Id);
    }

    public void Deactivate(string widgetId)
    {
    }

    public void PushAll()
    {
        TryRecover();
        foreach (var id in _sizes.Keys.ToArray())
        {
            Push(id);
        }
    }

    private void Push(string widgetId)
    {
        var session = AppHost.Session;
        if (session is null)
        {
            return;
        }

        var options = new WidgetUpdateRequestOptions(widgetId)
        {
            Template = _template,
            Data = AdaptiveCardBuilder.Data(session.Current, DateTimeOffset.UtcNow)
        };
        WidgetManager.GetDefault().UpdateWidget(options);
    }

    private void TryRecover()
    {
        try
        {
            foreach (var info in WidgetManager.GetDefault().GetWidgetInfos())
            {
                if (string.Equals(info.WidgetContext.DefinitionId, AdaptiveCardBuilder.DefinitionId, StringComparison.Ordinal))
                {
                    _sizes[info.WidgetContext.Id] = info.WidgetContext.Size.ToString();
                }
            }
        }
        catch (Exception)
        {
            // The host has not pinned a widget yet.
        }
    }
}

internal static class WidgetComServer
{
    private static uint _cookie;
    private static WidgetProviderFactory? _factory;

    public static void Register()
    {
        var clsid = new Guid(WidgetProvider.Clsid);
        _factory = new WidgetProviderFactory();
        var hr = Native.CoRegisterClassObject(ref clsid, _factory, 4, 1, out _cookie);
        if (hr < 0)
        {
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    private static class Native
    {
        [DllImport("ole32.dll")]
        public static extern int CoRegisterClassObject(
            ref Guid rclsid,
            [MarshalAs(UnmanagedType.IUnknown)] object factory,
            uint classContext,
            uint flags,
            out uint register);
    }
}

[ComVisible(true)]
[ClassInterface(ClassInterfaceType.None)]
internal sealed class WidgetProviderFactory : IClassFactory
{
    public int CreateInstance(IntPtr outer, ref Guid riid, out IntPtr instance)
    {
        instance = IntPtr.Zero;
        if (outer != IntPtr.Zero)
        {
            return unchecked((int)0x80040110);
        }

        var unknown = new Guid("00000000-0000-0000-C000-000000000046");
        var widgetProvider = new Guid("5C5774CC-72A0-452D-B9ED-075C0DD25EED");
        if (riid != unknown && riid != widgetProvider && riid != typeof(WidgetProvider).GUID)
        {
            return unchecked((int)0x80004002);
        }

        instance = MarshalInspectable<IWidgetProvider>.FromManaged(new WidgetProvider());
        return 0;
    }

    public int LockServer(bool lockServer) => 0;
}

[ComImport]
[Guid("00000001-0000-0000-C000-000000000046")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(IntPtr outer, ref Guid riid, out IntPtr instance);

    [PreserveSig]
    int LockServer([MarshalAs(UnmanagedType.Bool)] bool lockServer);
}
