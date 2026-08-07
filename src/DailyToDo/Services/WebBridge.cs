using System.Text.Json;
using DailyToDo.Core.Models;
using DailyToDo.Core.Services;

namespace DailyToDo.Services;

/// <summary>
/// Bridges the WebView2 UI (HTML/CSS/JS) and the C# core: JS intents mutate AppState,
/// AppState changes are pushed back to JS as a full snapshot.
/// </summary>
public class WebBridge
{
    private readonly AppState _state;
    private readonly ThemeService _theme;
    private readonly AutoStartService _autoStart;

    public event Action<string>? SendToWeb;
    public event Action? WebReady;
    public event Action? OpenDataFolderRequested;

    public WebBridge(AppState state, ThemeService theme, AutoStartService autoStart)
    {
        _state = state;
        _theme = theme;
        _autoStart = autoStart;
    }

    public void Push(string json) => SendToWeb?.Invoke(json);

    public void Handle(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
            switch (type)
            {
                case "ready":
                    WebReady?.Invoke();
                    Push(BuildSnapshot()); // ensure the page receives the initial state
                    break;
                case "addTask":
                    _state.AddTask(ParseTask(root, isNew: true));
                    break;
                case "updateTask":
                    _state.UpdateTask(ParseTask(root, isNew: false));
                    break;
                case "deleteTask":
                    _state.DeleteTask(GetStr(root, "id") ?? "");
                    break;
                case "toggleTask":
                    _state.SetTaskCompleted(GetStr(root, "id") ?? "", root.TryGetProperty("completed", out var c) && c.GetBoolean());
                    break;
                case "moveTask":
                    _state.MoveTask(GetStr(root, "id") ?? "", GetStr(root, "beforeId"));
                    break;
                case "setSettings":
                    ApplySettings(root);
                    break;
                case "openDataFolder":
                    OpenDataFolderRequested?.Invoke();
                    break;
            }
        }
        catch
        {
            // malformed messages from the web UI are ignored
        }
    }

    private TaskItem ParseTask(JsonElement root, bool isNew)
    {
        var type = (GetStr(root, "taskType") ?? "daily") switch
        {
            "timed" => TaskType.Timed,
            "scheduled" => TaskType.Scheduled,
            _ => TaskType.Daily
        };
        return new TaskItem
        {
            Id = isNew ? Guid.NewGuid().ToString("N") : GetStr(root, "id") ?? "",
            Type = type,
            Title = GetStr(root, "title") ?? "",
            DueAt = GetDate(root, "dueAt"),
            StartAt = GetDate(root, "startAt"),
            DurationMinutes = GetInt(root, "durationMinutes"),
            ShowAheadMinutes = GetInt(root, "showAheadMinutes")
        };
    }

    private void ApplySettings(JsonElement root)
    {
        var s = _state.Data.Settings;
        var reset = GetStr(root, "dailyResetTime");
        if (TimeSpan.TryParse(reset, out var ts)) s.DailyResetTime = ts;
        if (root.TryGetProperty("notificationsEnabled", out var ne)) s.NotificationsEnabled = ne.GetBoolean();
        var lead = GetInt(root, "notificationLeadMinutes");
        if (lead.HasValue && lead.Value > 0) s.NotificationLeadMinutes = lead.Value;
        if (root.TryGetProperty("autoStart", out var asr))
        {
            s.AutoStart = asr.GetBoolean();
            _autoStart.Set(s.AutoStart);
        }
        var theme = GetStr(root, "theme");
        if (theme != null)
        {
            s.Theme = theme;
            _theme.Apply(theme); // WPF widget follows the same theme
        }
        _state.Save();
    }

    private static readonly JsonSerializerOptions SnapshotOptions = new()
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public string BuildSnapshot()
    {
        var today = _state.EffectiveToday;
        var rec = _state.GetRecord(today);
        var earliest = _state.Data.DayRecords.Count > 0
            ? _state.Data.DayRecords[0].Date
            : today.ToString("yyyy-MM-dd");

        var snapshot = new
        {
            type = "state",
            now = _state.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
            effectiveToday = today.ToString("yyyy-MM-dd"),
            today = new
            {
                signedIn = rec?.SignedIn ?? false,
                dailyCompleted = rec?.DailyCompleted ?? 0,
                dailyTotal = rec?.DailyTasks.Count ?? 0,
                signInText = rec?.SignedIn == true ? "今日已签到" : "今日未签到"
            },
            settings = new
            {
                DailyResetTime = _state.Data.Settings.DailyResetTime.ToString(@"hh\:mm"),
                NotificationsEnabled = _state.Data.Settings.NotificationsEnabled,
                NotificationLeadMinutes = _state.Data.Settings.NotificationLeadMinutes,
                AutoStart = _state.Data.Settings.AutoStart,
                Theme = _state.Data.Settings.Theme
            },
            dataFilePath = _state.DataFilePath,
            earliestRecordDate = earliest,
            tasks = _state.Data.Tasks,
            dayRecords = _state.Data.DayRecords
        };
        return JsonSerializer.Serialize(snapshot, SnapshotOptions);
    }

    private static string? GetStr(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static int? GetInt(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.TryGetInt32(out var v) ? v : null;

    private static DateTime? GetDate(JsonElement el, string name)
    {
        var s = GetStr(el, name);
        return s != null && DateTime.TryParse(s, out var d) ? d : null;
    }
}




