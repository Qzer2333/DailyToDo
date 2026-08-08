using System.Text.Json.Serialization;

namespace DailyToDo.Core.Models;

public enum TaskType
{
    Daily,
    Timed,
    Scheduled
}

public class TaskItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public TaskType Type { get; set; }
    public string Title { get; set; } = "";
    public int SortOrder { get; set; }

    // Timed task: deadline
    public DateTime? DueAt { get; set; }

    // Scheduled task: start time + duration + optional advance display
    public DateTime? StartAt { get; set; }
    public int? DurationMinutes { get; set; }
    public int? ShowAheadMinutes { get; set; }

    public DateTime? CompletedAt { get; set; }
    public bool? OverdueCompleted { get; set; }

    [JsonIgnore]
    public bool IsCompleted => CompletedAt.HasValue;

    [JsonIgnore]
    public DateTime? EndAt => Type == TaskType.Scheduled && StartAt.HasValue && DurationMinutes.HasValue
        ? StartAt.Value.AddMinutes(DurationMinutes.Value)
        : null;

    /// <summary>Earliest moment the task may appear in "today" lists (scheduled tasks support advance display).</summary>
    [JsonIgnore]
    public DateTime? VisibleFrom => Type == TaskType.Scheduled && StartAt.HasValue
        ? StartAt.Value.Subtract(TimeSpan.FromMinutes(ShowAheadMinutes ?? 0))
        : null;

    public bool IsInTodayList(DateTime todayDate)
    {
        if (Type == TaskType.Daily || Type == TaskType.Timed) return true;
        var vf = VisibleFrom;
        return vf.HasValue && todayDate.Date >= vf.Value.Date;
    }

    public bool IsOverdueAt(DateTime at)
    {
        switch (Type)
        {
            case TaskType.Timed:
                return DueAt.HasValue && at > DueAt.Value;
            case TaskType.Scheduled:
                var end = EndAt;
                return end.HasValue && at > end.Value;
            default:
                return false;
        }
    }

    public (string Text, bool Overdue) StatusText(DateTime now)
    {
        if (IsCompleted) return ("已完成", false);
        switch (Type)
        {
            case TaskType.Daily:
                return ("每日任务", false);
            case TaskType.Timed:
                if (!DueAt.HasValue) return ("", false);
                var remain = DueAt.Value - now;
                return remain < TimeSpan.Zero
                    ? ("已逾期", true)
                    : ($"剩余 {FormatDuration(remain)}", false);
            case TaskType.Scheduled:
                var start = StartAt!.Value;
                var end = EndAt!.Value;
                if (now < start)
                    return ($"{start:HH:mm} 开始", false);
                var r2 = end - now;
                return r2 < TimeSpan.Zero
                    ? ("已逾期", true)
                    : ($"剩余 {FormatDuration(r2)}", false);
            default:
                return ("", false);
        }
    }

    public static string FormatDuration(TimeSpan ts)
    {
        if (ts.TotalDays >= 1) return $"{(int)ts.TotalDays}天 {ts.Hours}小时{ts.Minutes}分";
        if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours}小时{ts.Minutes}分";
        return $"{(int)ts.TotalMinutes}分{ts.Seconds}秒";
    }
}

public class DailySnapshot
{
    public string TaskId { get; set; } = "";
    public string Title { get; set; } = "";
    public bool Completed { get; set; }
}

public class DayRecord
{
    public string Date { get; set; } = "";
    public List<DailySnapshot> DailyTasks { get; set; } = new();
    public bool SignedIn { get; set; }
    public int DailyCompleted { get; set; }
    public int TimedCompleted { get; set; }
    public int ScheduledCompleted { get; set; }
    public int OverdueCompletedCount { get; set; }

    [JsonIgnore]
    public int TotalCompleted => DailyCompleted + TimedCompleted + ScheduledCompleted;
}

public class AppSettings
{
    public TimeSpan DailyResetTime { get; set; } = TimeSpan.Zero;
    public bool NotificationsEnabled { get; set; } = true;
    public int NotificationLeadMinutes { get; set; } = 10;
    public bool AutoStart { get; set; }
    public string Theme { get; set; } = "Light";
    public double? WidgetLeft { get; set; }
    public double? WidgetTop { get; set; }
}

public class AppData
{
    public int Version { get; set; } = 1;
    public AppSettings Settings { get; set; } = new();
    public List<TaskItem> Tasks { get; set; } = new();
    public List<DayRecord> DayRecords { get; set; } = new();
}
