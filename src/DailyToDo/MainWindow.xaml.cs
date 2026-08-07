using System.IO;
using System.ComponentModel;
using System.Windows;
using DailyToDo.Core.Models;
using DailyToDo.Core.Services;
using DailyToDo.Services;

namespace DailyToDo;

public partial class MainWindow : Window
{
    private AppState? _state;
    private WebBridge? _bridge;

    public MainWindow()
    {
        InitializeComponent();
    }

    public async Task InitializeAsync(AppState state, WebBridge bridge)
    {
        _state = state;
        _bridge = bridge;

        // Fit the window to the screen working area (covers small displays and
        // 125%/150% Windows display scaling where the fixed size would clip).
        var wa = SystemParameters.WorkArea;
        var maxW = Math.Max(560, wa.Width - 40);
        var maxH = Math.Max(360, wa.Height - 40);
        Width = Math.Min(Width, maxW);
        Height = Math.Min(Height, maxH);
        MinWidth = Math.Min(MinWidth, maxW);
        MinHeight = Math.Min(MinHeight, maxH);

        var webDir = WebAssetExtractor.EnsureExtracted();
        var userData = Path.Combine(Path.GetTempPath(), "DailyToDoWebView2");
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DAILY_TODO_CDP")))
        {
            Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS", "--remote-debugging-port=9222");
        }
        var env = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(userDataFolder: userData);
        await Web.EnsureCoreWebView2Async(env);

        Web.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "dailytodo.app", webDir, Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.DenyCors);
        Web.CoreWebView2.WebMessageReceived += (_, e) =>
        {
            var msg = e.TryGetWebMessageAsString() ?? e.WebMessageAsJson;
            bridge.Handle(msg);
        };
        bridge.SendToWeb += json =>
        {
            if (Web.CoreWebView2 != null) Web.CoreWebView2.PostWebMessageAsJson(json);
        };
        state.Changed += () => Dispatcher.Invoke(() => bridge.Push(bridge.BuildSnapshot()));

        Web.Source = new Uri("https://dailytodo.app/index.html");
    }

    public void PushSnapshot() => _bridge?.Push(_bridge.BuildSnapshot());

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if ((Application.Current as App)?.IsExiting == true) return;
        e.Cancel = true;
        Hide();
        (Application.Current as App)?.ShowWidget();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            Hide();
            (Application.Current as App)?.ShowWidget();
        }
    }
}







