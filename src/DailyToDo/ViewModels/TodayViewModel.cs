using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using DailyToDo.Core.Models;
using DailyToDo.Core.Services;

namespace DailyToDo.ViewModels;

/// <summary>Feeds the floating widget: today's incomplete tasks + sign-in status.</summary>
public partial class TodayViewModel : ObservableObject
{
    private readonly AppState _state;

    /// <summary>Ordered list: incomplete (by sort order) then completed (by completion time).</summary>
    public ObservableCollection<TaskRowViewModel> Tasks { get; } = new();

    /// <summary>Widget list: incomplete tasks only.</summary>
    public ObservableCollection<TaskRowViewModel> IncompleteTasks { get; } = new();

    public TodayViewModel(AppState state)
    {
        _state = state;
    }

    public int IncompleteCount => IncompleteTasks.Count;
    public bool HasIncomplete => IncompleteCount > 0;

    public string DateHeader
    {
        get
        {
            var today = _state.EffectiveToday;
            var ci = CultureInfo.GetCultureInfo("zh-CN");
            return today.ToString("yyyy年M月d日 dddd", ci);
        }
    }

    public bool SignedIn => _state.TodayRecord.SignedIn;
    public string SignInText => SignedIn ? "今日已签到 ✓" : "今日未签到";


    public string ProgressText
    {
        get
        {
            var rec = _state.TodayRecord;
            return $"{rec.DailyCompleted}/{rec.DailyTasks.Count}";
        }
    }

    public void Refresh()
    {
        var today = _state.EffectiveToday;
        var tasks = _state.Data.Tasks.Where(t => t.IsInTodayList(today)).ToList();

        var ordered = tasks.Where(t => !t.IsCompleted).OrderBy(t => t.SortOrder)
            .Concat(tasks.Where(t => t.IsCompleted).OrderBy(t => t.CompletedAt))
            .ToList();
        UpdateList(Tasks, ordered);
        UpdateList(IncompleteTasks, tasks.Where(t => !t.IsCompleted).OrderBy(t => t.SortOrder));

        OnPropertyChanged(nameof(IncompleteCount));
        OnPropertyChanged(nameof(HasIncomplete));
        OnPropertyChanged(nameof(DateHeader));
        OnPropertyChanged(nameof(SignedIn));
        OnPropertyChanged(nameof(SignInText));
        OnPropertyChanged(nameof(ProgressText));
    }

    public void RefreshStatuses()
    {
        var now = _state.Now;
        foreach (var r in Tasks) r.RefreshStatus(now);
        if (SignedIn != _state.TodayRecord.SignedIn)
        {
            OnPropertyChanged(nameof(SignedIn));
            OnPropertyChanged(nameof(SignInText));
            OnPropertyChanged(nameof(ProgressText));
        }
    }

    private void UpdateList(ObservableCollection<TaskRowViewModel> list, IEnumerable<TaskItem> items)
    {
        var existing = list.ToDictionary(r => r.Id);
        var next = new List<TaskRowViewModel>();
        foreach (var t in items)
        {
            if (existing.TryGetValue(t.Id, out var row))
            {
                row.RefreshStatus(_state.Now);
                next.Add(row);
            }
            else
            {
                next.Add(new TaskRowViewModel(t, _state));
            }
        }
        list.Clear();
        foreach (var r in next) list.Add(r);
    }
}


