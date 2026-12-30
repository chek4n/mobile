using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Sales.Core;

namespace Sales.Desktop;

public partial class MainWindow
{
    private string Folder => Path.GetDirectoryName(file)!;
    private void Exit(object s, RoutedEventArgs e) => Close();
    private void OpenFolder(object s, RoutedEventArgs e) => Run(() =>
    {
        Directory.CreateDirectory(Folder);
        Process.Start(new ProcessStartInfo(Folder) { UseShellExecute = true });
    });

    private string? Destination(string name)
    {
        var dialog = new SaveFileDialog { FileName = name, Title = "Сохранить журнал", Filter = "Журнал JSON|*.json", DefaultExt = ".json",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if (dialog.ShowDialog(this) != true) return null;
        if (!dialog.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Выберите расширение .json.");
        if (string.Equals(Path.GetDirectoryName(dialog.FileName), Folder, StringComparison.OrdinalIgnoreCase) &&
            new[] { "journal.json", "demo.json", "journal.json.bak", "demo.json.bak" }.Contains(Path.GetFileName(dialog.FileName), StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Выберите отдельный файл для копии.");
        return dialog.FileName;
    }

    private void SaveJournal(object s, RoutedEventArgs e) => Run(() =>
    {
        if (!Save(true)) return;
        var path = Destination($"Журнал-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        if (path == null) return;
        Storage.Save(path, journal);
        Info("Журнал сохранён в " + path);
    });

    private void ReplaceJournal(Journal next, bool openReport = false)
    {
        // Отдельная страховочная копия не перезаписывается очередным автосохранением.
        Storage.Save(Path.Combine(Folder, $"До-замены-{DateTime.Now:yyyyMMdd-HHmmssfff}.json"), journal);
        Storage.Save(file, next, true);
        journal = next;
        removed = null;
        UndoItem.IsEnabled = false;
        if (!openReport) { LoadDate(date); return; }

        var last = next.Days.Count > 0 ? next.Days.Keys.Last() : next.Months.Keys.DefaultIfEmpty(date).Max();
        var first = next.Days.Count > 0 ? next.Days.Keys.First() : last;
        LoadDate(last);
        SetRange(first, last);
        rangeChanging = true;
        Filter.SelectedIndex = RangeMetric.SelectedIndex = 0;
        RangeTime.SelectedIndex = 4;
        rangeChanging = false;
        if (next.Days.Count == 0) Pages.SelectedIndex = next.Months.Count > 0 ? 1 : 0;
        else if (Pages.SelectedIndex == 3) ShowPeriod();
        else Pages.SelectedIndex = 3;
    }

    private void LoadJournal(object s, RoutedEventArgs e) => Run(() =>
    {
        if (!Save(true)) return;
        var dialog = new OpenFileDialog { Title = "Загрузить журнал",
            Filter = "Журнал JSON|*.json|Таблица CSV|*.csv|Резервная копия|*.bak" };
        if (dialog.ShowDialog(this) != true) return;
        if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            ReadTable(dialog.FileName);
            return;
        }
        Journal next = Storage.Read(dialog.FileName);
        if (!Confirm($"Загрузить журнал? Дней — {next.Days.Count}, месяцев — {next.Months.Count}. Текущий журнал будет заменён. Копия останется в папке данных.")) return;
        ReplaceJournal(next, true);
        Info($"Журнал загружен. Дней — {next.Days.Count}.");
    });

    private void ReadTable(string path)
    {
        var incoming = Storage.Import(path, new(1900, 1, 1), new(2100, 12, 31));
        if (incoming.Days.Count == 0) { Info("В таблице нет дней.", true); return; }
        var start = incoming.Days.Keys.First();
        var end = incoming.Days.Keys.Last();
        int matches = 0;
        foreach (var (key, value) in incoming.Days)
        {
            if (!journal.Days.TryGetValue(key, out var existing)) continue;
            matches++;
            value.Note = existing.Note;
            value.Tasks = existing.Tasks;
        }
        var result = MessageBox.Show(this, $"Дней в CSV — {incoming.Days.Count}, совпадений — {matches}.\n" +
            "Да — заменить показатели совпадающих дней. Нет — добавить только новые дни. Задачи и заметки сохранятся. Заполнятся пустые планы месяца.",
            "Загрузка CSV", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
        if (result == MessageBoxResult.Cancel) return;
        var next = Storage.Merge(journal, incoming, start, end, result == MessageBoxResult.Yes);
        Storage.FillTargets(next, incoming);
        ReplaceJournal(next, true);
        LoadDate(end);
        SetRange(start, end);
        ShowPeriod();
        Info($"Показаны даты таблицы с {start:dd.MM.yyyy} по {end:dd.MM.yyyy}.");
    }

    private void DeleteDay(object s, RoutedEventArgs e) => Run(() =>
    {
        if (!Save(true) || !journal.Days.ContainsKey(date)) { if (!dirty) Info("На выбранную дату нет записей."); return; }
        if (!Confirm($"Удалить отчёт, заметку и задачи за {date:dd.MM.yyyy}?")) return;
        Journal next = new() { Days = new(journal.Days), Months = journal.Months };
        next.Days.Remove(date);
        Storage.Save(file, next, true);
        removed = (date, day);
        UndoItem.IsEnabled = true;
        journal = next;
        LoadDate(date);
        if (Pages.SelectedIndex == 3) ShowPeriod();
        Info("День удалён. Отмена доступна в меню «Данные».");
    });

    private void Undo(object s, RoutedEventArgs e) => Run(() =>
    {
        if (!Save(true) || removed == null) return;
        var (key, data) = removed.Value;
        if (journal.Days.ContainsKey(key) && !Confirm($"Заменить новые записи за {key:dd.MM.yyyy} удалёнными?")) return;
        Journal next = new() { Days = new(journal.Days), Months = journal.Months };
        next.Days[key] = data;
        Storage.Save(file, next, true);
        journal = next;
        removed = null;
        UndoItem.IsEnabled = false;
        LoadDate(key);
        if (Pages.SelectedIndex == 3) ShowPeriod();
        Info("День восстановлен.");
    });

    private void DeleteJournal(object s, RoutedEventArgs e) => Run(() =>
    {
        if (dirty && !Save(true)) return;
        if (journal.Days.Count == 0 && journal.Months.Count == 0)
        {
            Info("Журнал уже пуст.");
            return;
        }
        if (!Confirm($"Удалить все данные из журнала «{Mode.Text}»?\n" +
            $"Дней — {journal.Days.Count}, месяцев с настройками — {journal.Months.Count}.\n" +
            "Будут удалены записи, планы, задачи и заметки.\n\n" +
            "В папке данных останется резервная копия. Отдельно сохранённые файлы JSON сохранятся.")) return;
        ReplaceJournal(new Journal(), true);
        Info("Журнал удалён. Резервная копия «До-замены» находится в папке данных.");
    });

    private void Help(object s, RoutedEventArgs e) => MessageBox.Show(this,
        "Выберите день в календаре. Введите план и при желании распределите его по часам в долях 10, 30, 50, 80 и 100%. Все суммы накопительные.\n\n" +
        "Факт закрытия — итоговая выручка. Возвраты учитываются справочно. Пустое поле и ноль различаются. Для ввода подходят запятая и точка.\n\n" +
        "Месяц считается по выбранную дату включительно. Для начальной сводки укажите сумму и дату. План дня и часы можно менять вручную.\n\n" +
        "В отчёте задайте обе даты и нажмите «Показать». График и таблица используют записи отдельных дней без начальной сводки. Наведите мышь на график для точных значений.\n\n" +
        "В меню «Файл» выберите «Сохранить журнал» (Ctrl+S) или «Загрузить журнал» (Ctrl+O). Журнал JSON содержит дни, задачи и планы. После загрузки отчёт показывает все даты файла.\n\n" +
        "Автосохранение включено. Рабочие данные — Start.cmd, примеры — Demo.cmd.", "Как пользоваться журналом");
}
