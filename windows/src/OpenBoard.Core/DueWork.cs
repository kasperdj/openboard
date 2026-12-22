namespace OpenBoard.Core;

/// Which open work items need attention by their due date. Open means not in a Done lane and not
/// archived, whatever lane it is in: a backlog item past its date counts like one in progress.
public static class DueWork
{
    public static bool IsOpen(TaskItem task) => task.Status != TaskStatus.Done && task.ArchivedAt is null;

    /// Open items whose due date has passed, the longest overdue first.
    public static List<TaskItem> Overdue(IEnumerable<TaskItem> tasks) =>
        tasks.Where(task => IsOpen(task) && task.DueDate is { } due && Day.IsOverdue(due))
            .OrderBy(task => task.DueDate, StringComparer.Ordinal)
            .ToList();

    /// Open items due from today through `days` days from now, the soonest first.
    public static List<TaskItem> Upcoming(IEnumerable<TaskItem> tasks, int days)
    {
        var horizon = Day.DaysFromToday(days);
        return tasks
            .Where(task => IsOpen(task) && task.DueDate is { } due && !Day.IsOverdue(due) && string.CompareOrdinal(due, horizon) <= 0)
            .OrderBy(task => task.DueDate, StringComparer.Ordinal)
            .ToList();
    }

    /// How many open items are overdue or due today: the number on the app's taskbar button.
    public static int DueNowCount(IEnumerable<TaskItem> tasks)
    {
        var today = Day.Today;
        return tasks.Count(task => IsOpen(task) && task.DueDate is { } due && string.CompareOrdinal(due, today) <= 0);
    }
}
