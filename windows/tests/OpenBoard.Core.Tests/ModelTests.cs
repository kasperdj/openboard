using OpenBoard.Core;
using Xunit;

namespace OpenBoard.Core.Tests;

public class ModelTests
{
    [Fact]
    public void OpensTheLastProjectOnLaunch()
    {
        using var temp = new TempStore(seeded: true);
        var settings = AppSettings.InMemory();
        var read = temp.Store.Projects(false)[1];
        settings.Set(SettingKey.LastProjectId, read.Id);
        Assert.Equal(read.Id, temp.Model(settings).Destination.ProjectId);
        settings.Set(SettingKey.LaunchPage, LaunchPage.Home);
        Assert.True(temp.Model(settings).Destination.IsHome);
    }

    [Fact]
    public void HomeLoadsEveryProjectsTasks()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Home;
        Assert.Equal(18, model.Tasks.Count);
        Assert.Empty(model.Lanes);
    }

    [Fact]
    public void OnlyOnePresentationIsOpen()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.IsSearching = true;
        model.BeginNewTask();
        Assert.False(model.IsSearching);
        Assert.NotNull(model.TaskDraft);
        model.IsManagingProjects = true;
        Assert.Null(model.TaskDraft);
        Assert.Equal(Presentation.ManageProjects, model.OpenPresentation);
        model.CloseAll();
        Assert.Null(model.OpenPresentation);
    }

    [Fact]
    public void FiltersNarrowTheBoard()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        var web = model.Projects[0];
        model.Destination = Destination.Project(web.Id);
        var todo = model.BoardLanes.First(lane => lane.Status == TaskStatus.Todo);
        Assert.Equal(3, model.VisibleTasks(todo).Count);
        model.PriorityFilter = new() { Priority.Urgent };
        Assert.Single(model.VisibleTasks(todo));
        Assert.True(model.HasActiveFilters);
        model.ClearFilters();
        model.KindFilter = new() { TaskKind.Improvement };
        Assert.Equal("Compress hero images", model.VisibleTasks(todo).Single().Title);
        var bug = model.Labels.First(label => label.Name == "Bug");
        model.ShowWorkItems(label: bug);
        Assert.Single(model.VisibleTasks(todo));
        model.Destination = Destination.Home;
        Assert.False(model.HasActiveFilters);
    }

    [Fact]
    public void CreatesAndEditsWorkItemsFromDrafts()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Project(model.Projects[0].Id);
        model.BeginNewTask();
        var draft = model.TaskDraft!;
        Assert.Equal(TaskStatus.Backlog, model.Lanes.First(lane => lane.Id == draft.LaneId).Status);
        draft.Title = "Add a sitemap";
        draft.Priority = Priority.High;
        draft.LabelIds = new() { model.Labels[0].Id };
        Assert.True(model.Create(draft));
        var task = model.Tasks.Single(item => item.Title == "Add a sitemap");
        Assert.Equal(Priority.High, task.Priority);
        Assert.Single(task.LabelIds);

        var edit = TaskDraft.Editing(task);
        edit.Title = "  Add a sitemap.xml ";
        edit.LaneId = model.BoardLanes.First(lane => lane.Status == TaskStatus.Done).Id;
        Assert.True(model.Apply(edit));
        task = model.Tasks.Single(item => item.Id == task.Id);
        Assert.Equal("Add a sitemap.xml", task.Title);
        Assert.Equal(TaskStatus.Done, task.Status);
        edit.Title = " ";
        Assert.False(model.Apply(edit));
    }

    [Fact]
    public void LaneTaskRoutingOpensInlineOrFullSheetWithContext()
    {
        using var temp = new TempStore(seeded: true);
        var settings = AppSettings.InMemory();
        var model = temp.Model(settings);
        var web = model.Projects[0];
        model.Destination = Destination.Project(web.Id);
        var backlog = model.Lanes.First(lane => lane.Status == TaskStatus.Backlog);
        var todo = model.Lanes.First(lane => lane.Status == TaskStatus.Todo);
        var review = model.Lanes.First(lane => lane.Name == "Review");
        var done = model.Lanes.First(lane => lane.Status == TaskStatus.Done);
        var launch = model.Modules.First(module => module.Name == "Launch");

        model.BeginTaskFromLane(todo, openDetails: false);
        Assert.Equal(todo.Id, model.AddingTaskInLaneId);
        Assert.Null(model.TaskDraft);

        model.ModuleFilter = launch.Id;
        model.PriorityFilter = new() { Priority.Urgent };
        model.LabelFilter = new() { model.Labels[0].Id };
        model.BeginTaskFromLane(review, openDetails: true);
        Assert.Null(model.AddingTaskInLaneId);
        var firstDraft = model.TaskDraft!;
        Assert.Equal(web.Id, firstDraft.ProjectId);
        Assert.Equal(review.Id, firstDraft.LaneId);
        Assert.Equal(launch.Id, firstDraft.ModuleId);
        Assert.Equal(Priority.None, firstDraft.Priority);
        Assert.Empty(firstDraft.LabelIds);
        Assert.Equal(TaskKind.Task, firstDraft.Kind);

        model.BeginTaskFromLane(review, openDetails: true);
        Assert.Same(firstDraft, model.TaskDraft);

        var countBeforeCancel = model.Tasks.Count;
        model.TaskDraft = null;
        Assert.Equal(countBeforeCancel, model.Tasks.Count);

        model.ModuleFilter = "missing-module-id";
        model.BeginTaskFromLane(backlog, openDetails: true);
        Assert.Equal(backlog.Id, model.TaskDraft!.LaneId);
        Assert.Null(model.TaskDraft.ModuleId);

        model.ModuleFilter = null;
        model.BeginTaskFromLane(done, openDetails: true);
        var doneDraft = model.TaskDraft!;
        Assert.Equal(done.Id, doneDraft.LaneId);
        Assert.Null(doneDraft.ModuleId);
        doneDraft.Title = "Created at bottom";
        Assert.True(model.Create(doneDraft));
        Assert.Equal(countBeforeCancel + 1, model.Tasks.Count);
        Assert.Equal("Created at bottom", model.TasksIn(done)[^1].Title);

        settings.Set(SettingKey.NewTaskPosition, NewTaskPosition.Top);
        model.TaskDraft = null;
        model.BeginTaskFromLane(done, openDetails: true);
        var topDraft = model.TaskDraft!;
        topDraft.Title = "Created at top";
        Assert.True(model.Create(topDraft));
        Assert.Equal("Created at top", model.TasksIn(done)[0].Title);

        // A lane that is gone falls back to the Backlog, like a new work item with no lane given.
        var staleLane = todo with { Id = "deleted-lane-id" };
        model.BeginNewTask(staleLane);
        Assert.Equal(TaskStatus.Backlog, model.Lanes.First(lane => lane.Id == model.TaskDraft!.LaneId).Status);
    }

    [Fact]
    public void NewTasksGoWhereTheSettingSays()
    {
        using var temp = new TempStore(seeded: true);
        var settings = AppSettings.InMemory();
        var model = temp.Model(settings);
        model.Destination = Destination.Project(model.Projects[0].Id);
        var todo = model.BoardLanes.First(lane => lane.Status == TaskStatus.Todo);
        model.AddTask("Last", todo);
        Assert.Equal("Last", model.TasksIn(todo)[^1].Title);
        settings.Set(SettingKey.NewTaskPosition, NewTaskPosition.Top);
        model.AddTask("First", todo);
        Assert.Equal("First", model.TasksIn(todo)[0].Title);
    }

    [Fact]
    public void MovesTasksBetweenLanes()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Project(model.Projects[0].Id);
        var task = model.Tasks.First(item => item.Title == "Compress hero images");
        Assert.True(model.CanMoveTask(task, 1));
        model.MoveTaskByLanes(task, 1);
        Assert.Equal(TaskStatus.Doing, model.Tasks.First(item => item.Id == task.Id).Status);
        var review = model.Lanes.First(lane => lane.Name == "Review");
        model.MoveTask(task.Id, review, 0);
        Assert.Equal(review.Id, model.TasksIn(review)[0].LaneId);
        Assert.Equal(task.Id, model.TasksIn(review)[0].Id);
    }

    [Fact]
    public void LocalTaskPatchesMatchStoreAfterReload()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Project(model.Projects[0].Id);
        var todo = model.BoardLanes.First(lane => lane.Status == TaskStatus.Todo);
        var done = model.BoardLanes.First(lane => lane.Status == TaskStatus.Done);
        var bug = model.Labels.First(label => label.Name == "Bug");

        Assert.True(model.AddTask("Blocker", todo));
        Assert.True(model.AddTask("Dependent", todo));
        var blocker = model.TasksIn(todo).Single(t => t.Title == "Blocker");
        var dependent = model.TasksIn(todo).Single(t => t.Title == "Dependent");
        Assert.True(model.CreateItemLink(blocker.Id, LinkKind.Blocks, dependent.Id, null));
        Assert.True(model.IsBlocked(dependent.Id));

        model.ToggleLabel(bug, dependent);
        Assert.Contains(bug.Id, model.Tasks.Single(t => t.Id == dependent.Id).LabelIds);

        model.MoveTask(blocker.Id, done, 0);
        Assert.False(model.IsBlocked(dependent.Id));
        var beforeReloadOrder = model.TasksIn(done).Select(t => t.Id).ToList();
        model.ReloadTasks();
        Assert.Equal(beforeReloadOrder, model.TasksIn(done).Select(t => t.Id).ToList());
    }

    [Fact]
    public void DeletingALaneMovesItsTasksLeft()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Project(model.Projects[0].Id);
        var review = model.Lanes.First(lane => lane.Name == "Review");
        var receiving = model.LaneReceivingTasks(review)!;
        Assert.Equal(TaskStatus.Doing, receiving.Status);
        model.DeleteLane(review);
        Assert.DoesNotContain(model.Lanes, lane => lane.Id == review.Id);
        Assert.Contains(model.TasksIn(receiving), task => task.Title == "Contact page copy");
    }

    [Fact]
    public void ArchiveRestoreAndDelete()
    {
        using var temp = new TempStore(seeded: true);
        var settings = AppSettings.InMemory();
        var model = temp.Model(settings);
        var web = model.Projects[0];
        model.Destination = Destination.Project(web.Id);
        var contact = model.Tasks.First(task => task.Title == "Contact page copy");
        model.SelectedTaskId = contact.Id;
        model.ArchiveTask(contact);
        Assert.Null(model.SelectedTaskId);
        Assert.Single(model.ArchivedTasks(web.Id));
        Assert.False(model.IsPinned(PinKind.Task, contact.Id, web.Id));
        model.RestoreTask(contact);
        Assert.Contains(model.Tasks, task => task.Id == contact.Id);

        model.RequestDelete(contact);
        Assert.Equal(contact.Id, model.TaskPendingDeletion?.Id);
        settings.Set(SettingKey.ConfirmDeletes, false);
        model.RequestDelete(contact);
        Assert.DoesNotContain(model.Tasks, task => task.Id == contact.Id);
    }

    [Fact]
    public void AnIssueKeyReplacesTheWorkItemsOwnId()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Project(model.Projects[0].Id);
        model.BeginNewTask();
        var draft = model.TaskDraft!;
        draft.IssueKey = "  EL-995 ";
        draft.Title = "Send the invoice";
        Assert.True(model.Create(draft));
        var made = model.Tasks.Single(task => task.Title == "Send the invoice");
        Assert.Equal("EL-995", made.IssueKey);
        Assert.Equal("EL-995", model.Identifier(made));

        var edit = TaskDraft.Editing(made);
        Assert.Equal("EL-995", edit.IssueKey);
        edit.IssueKey = "";
        Assert.True(model.Apply(edit));
        var cleared = model.Tasks.Single(task => task.Id == made.Id);
        Assert.Equal("", cleared.IssueKey);
        Assert.Equal($"{model.SelectedProject!.Key}-{cleared.Number}", model.Identifier(cleared));
    }

    [Fact]
    public void AProjectMadeInTheAppHasAPlannedLaneAfterTheBacklog()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.BeginNewProject();
        model.EditDraft(draft => draft with { Name = "Garden" });
        Assert.True(model.CreateDraftProject());
        Assert.Equal(new[] { "Backlog", "Planned", "In Progress", "Done" }, model.Lanes.Select(lane => lane.Name));
        Assert.Equal(new[] { TaskStatus.Backlog, TaskStatus.Todo, TaskStatus.Doing, TaskStatus.Done }, model.Lanes.Select(lane => lane.Status));
        model.BeginNewTask();
        Assert.Equal(TaskStatus.Backlog, model.Lanes.First(lane => lane.Id == model.TaskDraft!.LaneId).Status);
    }

    [Fact]
    public void LabelsAreSavedAsTheyAreAddedAndPickedByName()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        var project = model.Projects[0];
        model.Destination = Destination.Project(project.Id);
        var before = temp.Store.Labels(project.Id).Count;
        Assert.True(model.CreateLabel("zebra", "blue", project));
        Assert.True(model.CreateLabel("Alpha", "blue", project));
        Assert.Equal(before + 2, temp.Store.Labels(project.Id).Count);
        Assert.False(model.CreateLabel("   ", "blue", project));

        var names = model.LabelsByName(project.Id).Select(label => label.Name).ToList();
        Assert.Equal(names.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase), names);
        Assert.True(names.IndexOf("Alpha") < names.IndexOf("zebra"));
        Assert.Equal(model.Labels.Count, names.Count);
        // The project's own order, used by the Labels page and Project Settings, is as it was.
        Assert.Equal("Alpha", model.Labels[^1].Name);
    }

    [Fact]
    public void OverdueAndDueTodayAreCountedForEveryOpenItem()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        var project = model.Projects[0];
        model.Destination = Destination.Project(project.Id);
        // Start from no due dates at all, in every project.
        foreach (var other in model.Projects)
        {
            foreach (var task in temp.Store.Tasks(other.Id).Where(task => task.DueDate is not null)) temp.Store.UpdateTask(task with { DueDate = null });
        }
        model.ReloadTasks();
        Assert.Equal(0, model.DueNowCount());

        var backlog = model.Lanes.First(lane => lane.Status == TaskStatus.Backlog);
        var doing = model.Lanes.First(lane => lane.Status == TaskStatus.Doing);
        var done = model.Lanes.First(lane => lane.Status == TaskStatus.Done);
        TaskItem Make(string title, Lane lane, string? due)
        {
            var made = temp.Store.CreateTask(lane.Id, title, false);
            return temp.Store.UpdateTask(made with { DueDate = due });
        }
        var late = Make("Late in the backlog", backlog, Day.DaysFromToday(-3));
        Make("Later still, in progress", doing, Day.DaysFromToday(-10));
        var today = Make("Due today", doing, Day.Today);
        Make("Due tomorrow", backlog, Day.DaysFromToday(1));
        Make("Late but done", done, Day.DaysFromToday(-2));
        Make("No date", backlog, null);
        // An overdue item in another project counts too.
        var elsewhere = model.Projects[1];
        var otherLane = temp.Store.Lanes(elsewhere.Id).First(lane => lane.Status == TaskStatus.Backlog);
        temp.Store.UpdateTask(temp.Store.CreateTask(otherLane.Id, "Late elsewhere", false) with { DueDate = Day.DaysFromToday(-1) });
        model.ReloadTasks();

        Assert.Equal(new[] { "Later still, in progress", "Late in the backlog" }, DueWork.Overdue(model.Tasks).Select(task => task.Title));
        Assert.Equal(new[] { "Due today", "Due tomorrow" }, DueWork.Upcoming(model.Tasks, 7).Select(task => task.Title));
        Assert.Equal(3, DueWork.DueNowCount(model.Tasks));
        Assert.Equal(4, model.DueNowCount());

        // Finishing, archiving, or moving the date takes an item out of the count; the count is the
        // same from Home, where every project is loaded.
        model.SetTaskStatus(TaskStatus.Done, model.Tasks.First(task => task.Id == today.Id));
        Assert.Equal(3, model.DueNowCount());
        model.ArchiveTask(model.Tasks.First(task => task.Id == late.Id));
        Assert.Equal(2, model.DueNowCount());
        model.Destination = Destination.Home;
        Assert.Equal(2, model.DueNowCount());
    }

    [Fact]
    public void TheBadgeReadsTheCountAndIsADiscWithANumber()
    {
        Assert.Equal("3", BadgeArt.Text(3));
        Assert.Equal("9", BadgeArt.Text(9));
        Assert.Equal("9+", BadgeArt.Text(10));
        Assert.Equal("1 work item is overdue or due today", BadgeArt.Description(1));
        foreach (var size in new[] { 16, 24, 32 })
        {
            var pixels = BadgeArt.Render(8, size);
            Assert.Equal(size * size * 4, pixels.Length);
            byte Alpha(int x, int y) => pixels[(y * size + x) * 4 + 3];
            Assert.Equal(0, Alpha(0, 0));
            Assert.Equal(255, Alpha(size / 2, size / 2));
            // Red disc, white strokes: an eight has both. A stroke is under two pixels wide at
            // the smallest size, so its pixels count from half white up.
            var white = 0;
            var red = 0;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] < 255) continue;
                if (pixels[i] > 150 && pixels[i + 1] > 150) white++;
                else if (pixels[i + 2] > 200 && pixels[i] < 90) red++;
            }
            Assert.True(white > size && red > size * 2, $"size {size}: {white} white, {red} red");
        }
        Assert.NotEqual(BadgeArt.Render(1, 16), BadgeArt.Render(7, 16));
    }

    [Fact]
    public void NewProjectDraftSavesOnlyOnCreate()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.BeginNewProject();
        Assert.NotNull(model.ProjectDraft);
        model.EditDraft(draft => draft with { Name = "Garden" });
        Assert.Equal("GAR", model.DraftKey);
        Assert.Equal(3, temp.Store.Projects(false).Count);
        model.CancelNewProject();
        Assert.Null(model.ProjectDraft);

        model.BeginNewProject();
        model.EditDraft(draft => draft with { Name = "Garden", Key = "gdn", ThemeColors = new() { "#46A758" } });
        model.DraftKeyEdited = true;
        Assert.True(model.CreateDraftProject());
        Assert.Null(model.ProjectDraft);
        var garden = model.SelectedProject!;
        Assert.Equal("GDN", garden.Key);
        Assert.Equal(new[] { "#46A758" }, garden.ThemeColors);
        Assert.Equal(ProjectTab.Overview, model.ProjectTab);
    }

    [Fact]
    public void PinsResolveToTheirItems()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        var web = model.Projects[0];
        var items = model.PinnedItems(web.Id);
        Assert.Equal("Contact page copy", items[0].Task?.Title);
        Assert.Equal("Launch", items[1].Module?.Name);
        model.MovePin(items[1].Pin.Id, 0);
        Assert.Equal("Launch", model.PinnedItems(web.Id)[0].Module?.Name);
    }

    [Fact]
    public void PicksUpOutsideChanges()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Project(model.Projects[0].Id);
        Assert.False(model.PollOutsideChanges());
        using (var agent = ProjectStore.Open(temp.Path))
        {
            agent.CreateTask(model.Lanes[1].Id, "Written by an agent", false);
        }
        model.IsDragging = true;
        Assert.False(model.PollOutsideChanges());
        model.IsDragging = false;
        Assert.True(model.PollOutsideChanges());
        Assert.Contains(model.Tasks, task => task.Title == "Written by an agent");
    }

    [Fact]
    public void ErrorsShowAsMessages()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        var web = model.Projects[0];
        Assert.False(model.UpdateProject(web with { Key = "READ" }));
        Assert.False(string.IsNullOrEmpty(model.ErrorMessage));
    }

    [Fact]
    public void PaletteCommandsMatchWordPrefixes()
    {
        using var temp = new TempStore(seeded: true);
        var model = temp.Model();
        model.Destination = Destination.Project(model.Projects[0].Id);
        Assert.Contains(PaletteCommand.Matching(model, "new work"), command => command.Id == "new-task");
        Assert.Contains(PaletteCommand.Matching(model, "swi read"), command => command.Title == "Switch to Reading List");
        Assert.Empty(PaletteCommand.Matching(model, "ork"));
        model.SelectedTaskId = model.Tasks[0].Id;
        var done = PaletteCommand.Available(model).Single(command => command.Id == "task-done");
        done.Run(model);
        Assert.Equal(TaskStatus.Done, model.Tasks.First(task => task.Id == model.SelectedTaskId || task.Title == "Dark mode for the blog").Status);
        PaletteCommand.Available(model).Single(command => command.Id == "tab-Modules").Run(model);
        Assert.Equal(ProjectTab.Modules, model.ProjectTab);
    }

    [Fact]
    public void SwitchingProjectsKeepsBoardLayoutAndBacklogColumn()
    {
        using var temp = new TempStore(seeded: true);
        var settingsPath = Path.Combine(temp.Folder, "settings.json");
        var settings = AppSettings.Load(settingsPath);
        var model = temp.Model(settings);
        var school = model.Projects[0];
        var main = model.Projects[1];

        model.Destination = Destination.Project(school.Id);
        Assert.Equal(school.Id, model.Settings.BoardProjectId);
        model.Settings.Set(SettingKey.WorkLayout, WorkLayout.List);
        model.Settings.Set(SettingKey.ShowBacklogColumn, false);

        model.Destination = Destination.Project(main.Id);
        Assert.Equal(main.Id, model.Settings.BoardProjectId);
        Assert.Equal(WorkLayout.Kanban, model.Settings.Choice(SettingKey.WorkLayout, WorkLayout.List));
        Assert.True(model.Settings.Bool(SettingKey.ShowBacklogColumn));
        model.Settings.Set(SettingKey.WorkLayout, WorkLayout.Kanban);
        model.Settings.Set(SettingKey.ShowBacklogColumn, true);

        model.Destination = Destination.Project(school.Id);
        Assert.Equal(WorkLayout.List, model.Settings.Choice(SettingKey.WorkLayout, WorkLayout.Kanban));
        Assert.False(model.Settings.Bool(SettingKey.ShowBacklogColumn));

        PaletteCommand.Available(model).Single(command => command.Id == "layout-kanban").Run(model);
        Assert.Equal(WorkLayout.Kanban, model.Settings.Choice(SettingKey.WorkLayout, WorkLayout.List));
        model.Destination = Destination.Project(main.Id);
        Assert.Equal(WorkLayout.Kanban, model.Settings.Choice(SettingKey.WorkLayout, WorkLayout.List));
        model.Destination = Destination.Project(school.Id);
        Assert.Equal(WorkLayout.Kanban, model.Settings.Choice(SettingKey.WorkLayout, WorkLayout.List));

        var reloaded = AppSettings.Load(settingsPath);
        var again = temp.Model(reloaded);
        again.Destination = Destination.Project(school.Id);
        Assert.Equal(WorkLayout.Kanban, again.Settings.Choice(SettingKey.WorkLayout, WorkLayout.List));
        Assert.False(again.Settings.Bool(SettingKey.ShowBacklogColumn));
        again.Destination = Destination.Project(main.Id);
        Assert.Equal(WorkLayout.Kanban, again.Settings.Choice(SettingKey.WorkLayout, WorkLayout.List));
        Assert.True(again.Settings.Bool(SettingKey.ShowBacklogColumn));
    }

    [Fact]
    public void BackupsKeepTheNewestFourteen()
    {
        using var temp = new TempStore(seeded: true);
        var settings = AppSettings.InMemory();
        var model = temp.Model(settings);
        var start = new DateTime(2026, 1, 1, 9, 0, 0);
        try
        {
            for (var day = 0; day < 16; day++)
            {
                Day.Now = () => start.AddDays(day);
                Assert.True(Backups.RunIfDue(model));
                Assert.False(Backups.RunIfDue(model));
            }
            var files = Directory.GetFiles(Backups.Folder(temp.Path), "*.json");
            Assert.Equal(Backups.Kept, files.Length);
            Assert.Contains(files, file => file.EndsWith("OpenBoard 2026-01-16T09-00-00.json"));
            settings.Set(SettingKey.AutomaticBackups, false);
            Day.Now = () => start.AddDays(40);
            Assert.False(Backups.RunIfDue(model));
        }
        finally
        {
            Day.Now = () => DateTime.Now;
        }
    }

    [Fact]
    public async Task BackgroundBackupWritesFileAndRespectsSchedule()
    {
        using var temp = new TempStore(seeded: true);
        var settings = AppSettings.InMemory();
        var now = new DateTime(2026, 2, 1, 10, 0, 0);
        try
        {
            Day.Now = () => now;
            string? error = null;
            Assert.True(await Backups.RunIfDueAsync(temp.Path, settings, msg => error = msg));
            Assert.Null(error);
            Assert.Single(Directory.GetFiles(Backups.Folder(temp.Path), "*.json"));
            Assert.False(await Backups.RunIfDueAsync(temp.Path, settings, msg => error = msg));
        }
        finally
        {
            Day.Now = () => DateTime.Now;
        }
    }
}
