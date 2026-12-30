using System.Windows;
using System.Windows.Controls;
using Sales.Core;

namespace Sales.Desktop;

public partial class MainWindow
{
    private record TaskRow(Duty Item)
    {
        public string Name => Item.Name;
        public string Owner => Item.Owner;
        public string Deadline => Item.Deadline;
        public string State => Item.Done ? "Готово" : "В работе";
    }

    private void RefreshTasks()
    {
        Tasks.ItemsSource = day.Tasks.Where(t => Pending.IsChecked != true || !t.Done).Select(t => new TaskRow(t)).ToList();
        TaskCount.Text = $"Выполнено {day.Tasks.Count(t => t.Done)} из {day.Tasks.Count}";
        TaskName.Clear(); TaskOwner.Clear(); Deadline.Clear();
    }
    private void ChooseTask(object s, SelectionChangedEventArgs e)
    {
        if (Tasks.SelectedItem is not TaskRow row) return;
        TaskName.Text = row.Name;
        TaskOwner.Text = row.Owner;
        Deadline.Text = row.Deadline;
    }
    private void UpdateTask(string action)
    {
        if (!Save(true)) return;
        var item = (Tasks.SelectedItem as TaskRow)?.Item;
        if (item == null && action != "add") { Info("Выберите задачу в списке.", true); return; }
        if (action is "add" or "edit")
        {
            if (string.IsNullOrWhiteSpace(TaskName.Text)) { Info("Введите название задачи.", true); return; }
            if (action == "add") { item = new Duty(); day.Tasks.Add(item); }
            item!.Name = TaskName.Text.Trim();
            item.Owner = TaskOwner.Text.Trim();
            item.Deadline = Deadline.Text.Trim();
        }
        else if (action == "toggle") item!.Done = !item.Done;
        else if (Confirm("Удалить задачу «" + item!.Name + "»?")) day.Tasks.Remove(item);
        SaveTasks();
    }
    private void SaveTasks()
    {
        dirty = true;
        Save(true);
        RefreshTasks();
    }
    private void AddTask(object s, RoutedEventArgs e) => UpdateTask("add");
    private void EditTask(object s, RoutedEventArgs e) => UpdateTask("edit");
    private void Toggle(object s, RoutedEventArgs e) => UpdateTask("toggle");
    private void RemoveTask(object s, RoutedEventArgs e) => UpdateTask("remove");
    private void FilterTasks(object s, RoutedEventArgs e) => RefreshTasks();
    private void Carry(object s, RoutedEventArgs e)
    {
        if (!Save(true)) return;
        int count = 0;
        if (journal.Days.TryGetValue(date.AddDays(-1), out var old))
            foreach (var t in old.Tasks.Where(t => !t.Done))
                if (!day.Tasks.Any(task => task.Name == t.Name && task.Owner == t.Owner && task.Deadline == t.Deadline))
                {
                    day.Tasks.Add(new Duty { Name = t.Name, Owner = t.Owner, Deadline = t.Deadline });
                    count++;
                }
        if (count > 0) SaveTasks();
        if (!dirty) Info($"Добавлено задач со вчерашнего дня — {count}.");
    }
}
