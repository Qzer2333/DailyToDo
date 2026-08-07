using System.Globalization;
using DailyToDo.Core.Models;

namespace DailyToDo.Core.Services;

public enum NotificationKind
{
    Started,     // scheduled task just began
    AlmostDue    // timed/scheduled task is about to expire
}

public record DueNotification(TaskItem Task, NotificationKind Kind);

/// <summary>
/// The single in-memory source of truth. All mutations persist through the store
/// and raise <see cref="Changed"/> so UI can refresh.
/// </summary>
public class AppState
{
    private readonly IClock _clock;
    private readonly IAppDataStore _store;

    public AppData Data { get; private set; }

    public event Action? Changed;

    public AppState(IClock clock, IAppDataStore store)
    {
        _clock = clock;
        _store = store;
        Data = store.Load();
        Normalize();
        RolloverIfNeeded();
    }

    public DateTime Now => _clock.Now;

    /// <summary>Absolute path of the JSON data file (set by the host app).</summary>
    public string DataFilePath { get; set; } = "";

    /// <summary>Effective "today" for the configured daily reset time (e.g. reset 04:00 => before 04:00 it is still yesterday).</summary>
    public DateTime EffectiveToday
    {
        get
        {
            var now = _clock.Now;
            return now.TimeOfDay < Data.Settings.DailyResetTime ? now.Date.AddDays(-1) : now.Date;
        }
    }

    public string EffectiveTodayKey => EffectiveToday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public DayRecord TodayRecord => GetOrCreateRecord(EffectiveTodayKey);

    public DayRecord? GetRecord(DateTime date) =>
        GetRecord(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public DayRecord? GetRecord(string dateKey) =>
        Data.DayRecords.FirstOrDefault(r => r.Date == dateKey);

    public DayRecord GetOrCreateRecord(string dateKey)
    {
        var rec = GetRecord(dateKey);
        if (rec == null)
        {
            rec = new DayRecord { Date = dateKey, DailyTasks = SnapshotDailyTasks(), SignedIn = false };
            Data.DayRecords.Add(rec);
            Data.DayRecords.Sort((a, b) => string.CompareOrdinal(a.Date, b.Date));
        }
        return rec;
    }

    /// <summary>
    /// Creates day records for any gap between the last recorded day and today,
    /// and ensures today's record exists. Returns true when a rollover happened.
    /// </summary>
    public bool RolloverIfNeeded()
    {
        var today = EffectiveToday;
        var todayKey = EffectiveTodayKey;
        if (GetRecord(todayKey) != null) return false;

        var lastDate = Data.DayRecords.Count > 0
            ? DateTime.ParseExact(Data.DayRecords[^1].Date, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : today.AddDays(-1);

        var cursor = lastDate.AddDays(1);
        while (cursor < today)
        {
            var key = cursor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (GetRecord(key) == null)
                Data.DayRecords.Add(new DayRecord { Date = key, DailyTasks = SnapshotDailyTasks(), SignedIn = false });
            cursor = cursor.AddDays(1);
        }
        GetOrCreateRecord(todayKey);
        Data.DayRecords.Sort((a, b) => string.CompareOrdinal(a.Date, b.Date));

        // A new effective day begins: daily tasks reset to incomplete.
        foreach (var t in Data.Tasks.Where(t => t.Type == TaskType.Daily))
        {
            t.CompletedAt = null;
            t.OverdueCompleted = null;
        }

        Save();
        return true;
    }

    // ---------- task CRUD ----------

    public TaskItem AddTask(TaskItem task)
    {
        if (string.IsNullOrEmpty(task.Id)) task.Id = Guid.NewGuid().ToString("N");
        task.SortOrder = Data.Tasks.Count > 0 ? Data.Tasks.Max(t => t.SortOrder) + 1 : 0;
        if (task.Type == TaskType.Scheduled && task.ShowAheadMinutes is null) task.ShowAheadMinutes = 0;
        Data.Tasks.Add(task);
        if (task.Type == TaskType.Daily) RefreshTodayDailySnapshots();
        Save();
        return task;
    }

    public void UpdateTask(TaskItem edited)
    {
        var existing = Data.Tasks.FirstOrDefault(t => t.Id == edited.Id);
        if (existing == null) return;

        // Past-day completions are locked history: keep them and don't touch today's counters.
        var completedToday = existing.CompletedAt.HasValue && existing.CompletedAt.Value >= EffectiveToday;
        if (completedToday)
        {
            RevertCompletionAccounting(existing);
            existing.CompletedAt = null;
            existing.OverdueCompleted = null;
        }

        existing.Type = edited.Type;
        existing.Title = edited.Title ?? "";
        existing.DueAt = edited.DueAt;
        existing.StartAt = edited.StartAt;
        existing.DurationMinutes = edited.DurationMinutes;
        existing.ShowAheadMinutes = edited.Type == TaskType.Scheduled ? (edited.ShowAheadMinutes ?? 0) : null;

        RefreshTodayDailySnapshots();
        Save();
    }

    public void DeleteTask(string id)
    {
        var task = Data.Tasks.FirstOrDefault(t => t.Id == id);
        if (task == null) return;
        if (task.CompletedAt.HasValue && task.CompletedAt.Value >= EffectiveToday) RevertCompletionAccounting(task);
        Data.Tasks.Remove(task);
        RefreshTodayDailySnapshots();
        Reindex();
        Save();
    }

    public void MoveTask(string id, string? beforeId)
    {
        var tasks = Data.Tasks.OrderBy(t => t.SortOrder).ToList();
        var item = tasks.FirstOrDefault(t => t.Id == id);
        if (item == null) return;
        tasks.Remove(item);
        if (beforeId == null) tasks.Add(item);
        else
        {
            var idx = tasks.FindIndex(t => t.Id == beforeId);
            tasks.Insert(idx < 0 ? tasks.Count : idx, item);
        }
        for (int i = 0; i < tasks.Count; i++) tasks[i].SortOrder = i;
        RefreshTodayDailySnapshots();
        Save();
    }

    private void Reindex()
    {
        var ordered = Data.Tasks.OrderBy(t => t.SortOrder).ToList();
        for (int i = 0; i < ordered.Count; i++) ordered[i].SortOrder = i;
    }

    // ---------- completion ----------

    public void SetTaskCompleted(string id, bool completed)
    {
        var task = Data.Tasks.FirstOrDefault(t => t.Id == id);
        if (task == null || task.IsCompleted == completed) return;

        if (completed)
        {
            task.CompletedAt = _clock.Now;
            task.OverdueCompleted = task.IsOverdueAt(task.CompletedAt.Value);
            if (task.Type == TaskType.Daily)
            {
                RefreshTodayDailySnapshots();
                var snap = TodayRecord.DailyTasks.FirstOrDefault(s => s.TaskId == task.Id);
                if (snap != null) snap.Completed = true;
                RecomputeDailyStats(TodayRecord);
            }
            else
            {
                if (task.OverdueCompleted == true) TodayRecord.OverdueCompletedCount++;
                else if (task.Type == TaskType.Timed) TodayRecord.TimedCompleted++;
                else TodayRecord.ScheduledCompleted++;
            }
        }
        else
        {
            RevertCompletionAccounting(task);
            task.CompletedAt = null;
            task.OverdueCompleted = null;
        }
        Save();
    }

    private void RevertCompletionAccounting(TaskItem task)
    {
        if (!task.CompletedAt.HasValue) return;
        if (task.Type == TaskType.Daily)
        {
            var snap = TodayRecord.DailyTasks.FirstOrDefault(s => s.TaskId == task.Id);
            if (snap != null) snap.Completed = false;
            RecomputeDailyStats(TodayRecord);
        }
        else
        {
            if (task.OverdueCompleted == true)
                TodayRecord.OverdueCompletedCount = Math.Max(0, TodayRecord.OverdueCompletedCount - 1);
            else if (task.Type == TaskType.Timed)
                TodayRecord.TimedCompleted = Math.Max(0, TodayRecord.TimedCompleted - 1);
            else
                TodayRecord.ScheduledCompleted = Math.Max(0, TodayRecord.ScheduledCompleted - 1);
        }
    }

    private void RefreshTodayDailySnapshots()
    {
        var rec = TodayRecord;
        var byId = rec.DailyTasks.ToDictionary(s => s.TaskId, StringComparer.Ordinal);
        rec.DailyTasks = Data.Tasks
            .Where(t => t.Type == TaskType.Daily)
            .OrderBy(t => t.SortOrder)
            .Select(t => byId.TryGetValue(t.Id, out var s)
                ? new DailySnapshot { TaskId = t.Id, Title = t.Title, Completed = s.Completed }
                : new DailySnapshot { TaskId = t.Id, Title = t.Title, Completed = false })
            .ToList();
        RecomputeDailyStats(rec);
    }

    private static void RecomputeDailyStats(DayRecord rec)
    {
        rec.DailyCompleted = rec.DailyTasks.Count(s => s.Completed);
        rec.SignedIn = rec.DailyTasks.Count > 0 && rec.DailyTasks.All(s => s.Completed);
    }

    private List<DailySnapshot> SnapshotDailyTasks() => Data.Tasks
        .Where(t => t.Type == TaskType.Daily)
        .OrderBy(t => t.SortOrder)
        .Select(t => new DailySnapshot { TaskId = t.Id, Title = t.Title, Completed = false })
        .ToList();

    // ---------- queries ----------

    public IEnumerable<(DateTime Date, int Total, int DailyOnly)> GetCompletionSeries(int days, DateTime? endDate = null)
    {
        var end = (endDate ?? EffectiveToday).Date;
        var start = end.AddDays(-(days - 1));
        var byKey = Data.DayRecords.ToDictionary(r => r.Date, StringComparer.Ordinal);
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            var key = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (byKey.TryGetValue(key, out var rec))
                yield return (d, rec.TotalCompleted, rec.DailyCompleted);
            else
                yield return (d, 0, 0);
        }
    }

    public IEnumerable<DayRecord> GetMonthRecords(int year, int month)
    {
        var prefix = $"{year:D4}-{month:D2}-";
        return Data.DayRecords.Where(r => r.Date.StartsWith(prefix, StringComparison.Ordinal));
    }

    /// <summary>Returns due notification candidates; caller deduplicates per (task, kind).</summary>
    public IEnumerable<DueNotification> GetDueNotifications(DateTime now, int leadMinutes)
    {
        foreach (var t in Data.Tasks.Where(t => !t.IsCompleted))
        {
            switch (t.Type)
            {
                case TaskType.Timed:
                    if (t.DueAt.HasValue)
                    {
                        var due = t.DueAt.Value;
                        if (now >= due.Subtract(TimeSpan.FromMinutes(leadMinutes)) && now < due)
                            yield return new DueNotification(t, NotificationKind.AlmostDue);
                    }
                    break;
                case TaskType.Scheduled:
                    if (t.StartAt.HasValue && t.EndAt.HasValue)
                    {
                        var start = t.StartAt.Value;
                        var end = t.EndAt.Value;
                        if (now >= start && now < end)
                        {
                            yield return new DueNotification(t, NotificationKind.Started);
                            if (now >= end.Subtract(TimeSpan.FromMinutes(leadMinutes)))
                                yield return new DueNotification(t, NotificationKind.AlmostDue);
                        }
                    }
                    break;
            }
        }
    }

    // ---------- persistence ----------

    public void Save()
    {
        _store.Save(Data);
        Changed?.Invoke();
    }

    private void Normalize()
    {
        Data.Settings ??= new AppSettings();
        Data.Tasks ??= new List<TaskItem>();
        Data.DayRecords ??= new List<DayRecord>();

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in Data.Tasks)
        {
            if (string.IsNullOrEmpty(t.Id) || !seen.Add(t.Id)) t.Id = Guid.NewGuid().ToString("N");
            t.Title ??= "";
            if (t.Type == TaskType.Scheduled && t.ShowAheadMinutes is null) t.ShowAheadMinutes = 0;
            if (t.Type == TaskType.Daily)
            {
                t.DueAt = null; t.StartAt = null; t.DurationMinutes = null; t.ShowAheadMinutes = null;
            }
        }
        Data.DayRecords.Sort((a, b) => string.CompareOrdinal(a.Date, b.Date));
    }
}




