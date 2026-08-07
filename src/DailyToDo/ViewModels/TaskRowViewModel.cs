using CommunityToolkit.Mvvm.ComponentModel;
using DailyToDo.Core.Models;
using DailyToDo.Core.Services;

namespace DailyToDo.ViewModels;

/// <summary>A task row shown in the floating widget.</summary>
public partial class TaskRowViewModel : ObservableObject
{
    private readonly AppState _state;

    public TaskItem Task { get; }

    public TaskRowViewModel(TaskItem task, AppState state)
    {
        Task = task;
        _state = state;
        RefreshStatus(state.Now);
    }

    public string Id => Task.Id;
    public string Title => Task.Title;
    public string TypeName => Task.Type.ToString();
    public string TypeBadge => Task.Type switch
    {
        TaskType.Daily => "每日",
        TaskType.Timed => "限时",
        _ => "预定"
    };

    public bool IsCompleted
    {
        get => Task.IsCompleted;
        set
        {
            if (value != Task.IsCompleted)
            {
                _state.SetTaskCompleted(Task.Id, value);
                RefreshStatus(_state.Now);
                OnPropertyChanged();
            }
        }
    }

    public bool IsOverdue { get; private set; }
    public string StatusText { get; private set; } = "";

    public void RefreshStatus(DateTime now)
    {
        var (text, overdue) = Task.StatusText(now);
        if (StatusText != text) { StatusText = text; OnPropertyChanged(nameof(StatusText)); }
        if (IsOverdue != overdue) { IsOverdue = overdue; OnPropertyChanged(nameof(IsOverdue)); }
        if (Title != Task.Title) OnPropertyChanged(nameof(Title));
        if (IsCompleted != Task.IsCompleted) OnPropertyChanged(nameof(IsCompleted));
    }
}
