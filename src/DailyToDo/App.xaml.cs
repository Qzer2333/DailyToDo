using System.IO;
using System.Windows;
using System.Windows.Threading;
using DailyToDo.Core.Services;
using DailyToDo.Services;
using DailyToDo.ViewModels;

namespace DailyToDo;

public partial class App : Application
{
    private Mutex? _mutex;
    private AppState? _state;
    private WebBridge? _bridge;
    private MainWindow? _mainWindow;
    private WidgetWindow? _widget;
    private TodayViewModel? _widgetVm;
    private TrayIconService? _tray;
    private NotificationService? _notifications;
    private ThemeService? _theme;
    private AutoStartService? _autoStart;
    private DispatcherTimer? _tickTimer;
    private DispatcherTimer? _checkTimer;
    private readonly HashSet<string> _notified = new(StringComparer.Ordinal);
    private bool _smokeMode;

    public bool IsExiting { get; private set; }


    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Add(new BindingErrorListener());
        System.Diagnostics.PresentationTraceSources.DataBindingSource.Switch.Level = System.Diagnostics.SourceLevels.Warning;

        _smokeMode = e.Args.Contains("--smoke");
        DispatcherUnhandledException += (_, args) =>
        {
            LogError(args.Exception);
            if (_smokeMode)
            {
                args.Handled = true;
                Environment.Exit(1);
                return;
            }
            try
            {
                MessageBox.Show($"发生错误：{args.Exception.Message}\n\n详情已写入 error.log。",
                    "DailyToDo", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch { /* ignore */ }
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            LogError(args.ExceptionObject as Exception);

        _mutex = new Mutex(true, @"Local\DailyToDo.SingleInstance", out var createdNew);
        if (!createdNew)
        {
            try { MessageBox.Show("DailyToDo 已经在运行。", "DailyToDo", MessageBoxButton.OK, MessageBoxImage.Information); }
            catch { /* ignore */ }
            Shutdown();
            return;
        }

        var dataDir = _smokeMode
            ? Path.Combine(Path.GetTempPath(), "DailyToDoSmoke")
            : ResolveDataDir();
        var dataPath = Path.Combine(dataDir, "data.json");
        _state = new AppState(new SystemClock(), new JsonFileStore(dataPath));
        _state.DataFilePath = dataPath;

        _theme = new ThemeService(Resources.MergedDictionaries);
        _theme.Apply(_state.Data.Settings.Theme);

        _autoStart = new AutoStartService();
        if (_state.Data.Settings.AutoStart) _autoStart.Set(true);

        _notifications = new NotificationService();
        _notifications.Initialize();

        _bridge = new WebBridge(_state, _theme, _autoStart);
        _bridge.OpenDataFolderRequested += () =>
        {
            try
            {
                var dir = Path.GetDirectoryName(_state.DataFilePath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{dir}\"")
                    { UseShellExecute = true });
            }
            catch { /* ignore */ }
        };

        _widgetVm = new TodayViewModel(_state);
        _widget = new WidgetWindow { DataContext = _widgetVm };
        if (_state.Data.Settings.WidgetLeft is double wl && _state.Data.Settings.WidgetTop is double wt)
            _widget.SetSavedPosition(wl, wt);
        _widget.PositionChanged += () =>
        {
            _state.Data.Settings.WidgetLeft = _widget.Left;
            _state.Data.Settings.WidgetTop = _widget.Top;
            _state.Save();
        };
        _tray = new TrayIconService(ShowMainWindow, ExitApp);
        _tray.Show();

        try
        {
            _mainWindow = new MainWindow();
            _mainWindow.Show(); // create the HWND first; WebView2 init needs a loaded control
            await _mainWindow.InitializeAsync(_state, _bridge);
            _state.Changed += () =>
            {
                _widgetVm?.Refresh();
                _mainWindow?.PushSnapshot();
            };
            _mainWindow.PushSnapshot(); // initial render
        }
        catch (Exception ex)
        {
            LogError(ex);
            try
            {
                MessageBox.Show("界面初始化失败，请确认已安装 Microsoft Edge WebView2 运行时。\n\n" + ex.Message,
                    "DailyToDo", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { /* ignore */ }
            Shutdown();
            return;
        }

        if (_smokeMode)
        {
            await RunSmokeAsync();
            return;
        }

        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tickTimer.Tick += (_, _) => Tick();
        _tickTimer.Start();

        _checkTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _checkTimer.Tick += (_, _) => CheckNotifications();
        _checkTimer.Start();
    }

    private void Tick()
    {
        try
        {
            _state?.RolloverIfNeeded(); // raises Changed (refresh) when the day flips
            _widgetVm?.RefreshStatuses();
        }
        catch { /* never crash on a tick */ }
    }

    private void CheckNotifications()
    {
        try
        {
            if (_state == null || !_state.Data.Settings.NotificationsEnabled) return;
            var lead = _state.Data.Settings.NotificationLeadMinutes;
            foreach (var n in _state.GetDueNotifications(_state.Now, lead))
            {
                var key = $"{n.Task.Id}:{n.Kind}";
                if (!_notified.Add(key)) continue;
                var (title, msg) = n.Kind == NotificationKind.Started
                    ? ($"任务开始：{n.Task.Title}", $"预定任务「{n.Task.Title}」已到开始时间")
                    : ($"任务即将截止：{n.Task.Title}", $"距离截止时间不足 {lead} 分钟");
                _notifications?.Show(title, msg, key);
            }
        }
        catch { /* notifications are best-effort */ }
    }

    private async Task RunSmokeAsync()
    {
        var exitCode = 0;
        try
        {
            // Wait for the web UI to report ready (bounded).
            if (_bridge != null)
            {
                var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _bridge.WebReady += () => tcs.TrySetResult(true);
                var done = await Task.WhenAny(tcs.Task, Task.Delay(15000));
                if (done != tcs.Task)
                    throw new InvalidOperationException("Web UI did not report ready within 15s.");
            }

            if (_state == null || _widgetVm == null) throw new InvalidOperationException("state missing");

            var a = _state.AddTask(new Core.Models.TaskItem { Type = Core.Models.TaskType.Daily, Title = "冒烟-每日" });
            var b = _state.AddTask(new Core.Models.TaskItem { Type = Core.Models.TaskType.Timed, Title = "冒烟-限时", DueAt = _state.Now.AddHours(2) });
            _widgetVm.Refresh();
            if (_widgetVm.IncompleteTasks.Count != 2)
                throw new InvalidOperationException("Widget list did not populate: " + _widgetVm.IncompleteTasks.Count);

            _state.SetTaskCompleted(a.Id, true);
            _widgetVm.Refresh();
            if (_widgetVm.Tasks.Count != 2 || _widgetVm.Tasks[^1].Id != a.Id)
                throw new InvalidOperationException("Completed task did not sort to the end");
            _state.SetTaskCompleted(a.Id, false);
            _widgetVm.Refresh();

            _state.DeleteTask(a.Id);
            _state.DeleteTask(b.Id);
        }
        catch (Exception ex)
        {
            LogError(ex);
            exitCode = 1;
        }
        IsExiting = true;
        Shutdown(exitCode);
    }

    public void ShowWidget()
    {
        if (_widget == null) return;
        _widget.Show();
        _widget.Activate();
    }

    public void ShowMainWindow()
    {
        if (_mainWindow == null) return;
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
        _widget?.Hide();
    }

    private void ExitApp()
    {
        IsExiting = true;
        _tray?.Dispose();
        Shutdown();
    }

    private static string ResolveDataDir()
    {
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DailyToDo");
        if (IsWritable(appData)) return appData;
        var local = Path.Combine(AppContext.BaseDirectory, "data");
        try { Directory.CreateDirectory(local); } catch { /* keep as-is */ }
        return local;
    }

    private static bool IsWritable(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, ".write-probe");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }

    private static void LogError(Exception? ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DailyToDo");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}");
        }
        catch { /* logging must never crash the app */ }
    }

    private sealed class BindingErrorListener : System.Diagnostics.TraceListener
    {
        public override void Write(string? message) { }
        public override void WriteLine(string? message) { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        IsExiting = true;
        _tickTimer?.Stop();
        _checkTimer?.Stop();
        _tray?.Dispose();
        try { _mutex?.ReleaseMutex(); } catch { /* ignore */ }
        base.OnExit(e);
    }
}




