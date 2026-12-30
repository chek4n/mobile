using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Sales.Core;
using static Sales.Core.Numbers;

namespace Sales.Desktop;

public partial class MainWindow : Window
{
    private readonly string file;
    private Journal journal;
    private DateOnly date = DateOnly.FromDateTime(DateTime.Today);
    private Day day = new();
    private Month month = new();
    private bool loading = true, dirty;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private (DateOnly Date, Day Data)? removed;
    private int previousPage;

    public MainWindow(bool demo = false, string? testPath = null)
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        file = testPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SalesJournal", demo ? "demo.json" : "journal.json");
        journal = File.Exists(file) ? Storage.Read(file) : demo ? Sample.Create(date) : new Journal();
        if (demo && !File.Exists(file)) Storage.Save(file, journal);
        Mode.Text = demo ? "Учебные данные" : "Рабочий журнал";
        Title += " — " + Mode.Text;
        CalendarBox.DisplayDateStart = new DateTime(1900, 1, 1);
        CalendarBox.DisplayDateEnd = new DateTime(2100, 12, 31);
        CalendarBox.PreviewMouseUp += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (CalendarBox.IsMouseCaptureWithin) Mouse.Capture(null);
        });
        SetupFields();
        SetupTables();
        if (journal.Days.Count > 0 && !journal.Range(Journal.First(date), Journal.Last(date)).Any())
            date = journal.Days.Keys.Last();
        if (journal.Days.Count > 0) SetRange(journal.Days.Keys.First(), journal.Days.Keys.Last());
        else SetRange(date.AddDays(-29), date);
        timer.Tick += (_, _) => { timer.Stop(); Save(false); };
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            if (e.Key == Key.S) { e.Handled = true; SaveJournal(this, e); }
            if (e.Key == Key.O) { e.Handled = true; LoadJournal(this, e); }
        };
        Closing += (_, args) =>
        {
            if (!Save(false))
                args.Cancel = MessageBox.Show(this, "Не удалось сохранить изменения. Выйти без них?\n" + Status.Text,
                    Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes;
        };
        LoadDate(date);
        Info(demo ? "Примеры за 90 дней. Изменения сохраняются отдельно от рабочего журнала."
            : "Выберите день. Изменения сохраняются автоматически.");
    }

    private void Column(DataGrid grid, string header, string path, double width, string? format = null)
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Center));
        style.Setters.Add(new Setter(TextBlock.MarginProperty, new Thickness(2, 0, 2, 0)));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        style.Setters.Add(new Setter(TextBlock.ToolTipProperty, new Binding("Text") { RelativeSource = RelativeSource.Self }));
        grid.Columns.Add(new DataGridTextColumn { Header = header, ElementStyle = style,
            MinWidth = grid == Rows ? Math.Min(width, 80) : 20,
            Width = grid == Rows ? new DataGridLength(width, DataGridLengthUnitType.Star) :
                width == 0 ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width),
            Binding = new Binding(path) { StringFormat = format, TargetNullValue = "—" } });
    }

    private void SetupTables()
    {
        Column(Dates, "День", "Label", 54);
        Column(Dates, "Факт, ₽", "Value", 0);
        Column(Dates, "Вып., %", "Rate", 75);
        Column(HourTable, "Время", "Label", 94);
        Column(HourTable, "План, ₽", "Plan", 0);
        Column(HourTable, "Факт, ₽", "Fact", 0);
        Column(HourTable, "Выполнено", "Rate", 103);
        Column(HourTable, "Разница, ₽", "Diff", 0);
        Column(HourTable, "Hit, %", "Hit", 70);
        Column(HourTable, "КПЧ", "Kpc", 64);
        Column(HourTable, "СБП, %", "Sbp", 73);
        Column(Tasks, "Статус", "State", 105);
        Column(Tasks, "Задача", "Name", 0);
        Column(Tasks, "Ответственный", "Owner", 180);
        Column(Tasks, "Срок", "Deadline", 128);
        Column(Rows, "Дата", "Date", 95, "dd.MM.yyyy");
        Column(Rows, "План, ₽", "Plan", 111, "#,0.##");
        Column(Rows, "Факт, ₽", "Fact", 111, "#,0.##");
        Column(Rows, "Выполнено", "Completion", 100);
        Column(Rows, "Разница, ₽", "Difference", 103, "#,0.##");
        Column(Rows, "Hit, %", "Hit", 56, "0.##");
        Column(Rows, "КПЧ", "Kpc", 51, "0.##");
        Column(Rows, "СБП, %", "Sbp", 62, "0.##");
        Column(Rows, "Возвраты", "Returns", 95, "#,0.##");
        Column(Rows, "Ср. чек", "Check", 98, "#,0.##");
        Column(Rows, "Заметка", "Note", 150);
        RangeTime.ItemsSource = Day.Times;
        RangeTime.SelectedIndex = 4;
        RangeMetric.ItemsSource = Reports.Names;
        DayMetric.ItemsSource = Reports.Names.Take(4);
        Filter.ItemsSource = new[] { "Все записи", "План выполнен", "Ниже плана", "Нет факта", "Есть возвраты" };
        RangeMetric.SelectedIndex = Filter.SelectedIndex = DayMetric.SelectedIndex = 0;
    }

    private void Info(string message, bool error = false)
    {
        Status.Text = message;
        Status.ToolTip = message;
        Status.Foreground = error ? Brushes.DarkRed : Brushes.Black;
    }

    private void Changed(object? sender, EventArgs e)
    {
        if (loading) return;
        dirty = true;
        timer.Stop();
        timer.Start();
        Info("Есть изменения...");
    }

    private bool Save(bool alert)
    {
        timer.Stop();
        try
        {
            if (dirty)
            {
                ReadFields();
                if (day.Empty) journal.Days.Remove(date); else journal.Days[date] = day;
                var first = Journal.First(date);
                if (month.Empty) journal.Months.Remove(first); else journal.Months[first] = month;
                Storage.Save(file, journal, true);
                dirty = false;
                RefreshData();
            }
            else if (alert && !File.Exists(file)) Storage.Save(file, journal, true);
            if (alert || Status.Text == "Есть изменения...") Info($"Сохранено в {DateTime.Now:HH:mm:ss}");
            return true;
        }
        catch (Exception ex)
        {
            Info(ex.Message, true);
            if (alert) MessageBox.Show(this, ex.Message, "Проверьте данные");
            return false;
        }
    }

    private void Run(Action operation)
    {
        try { operation(); }
        catch (Exception ex) { Info(ex.Message, true); MessageBox.Show(this, ex.Message, "Журнал продаж"); }
    }

    private void LoadDate(DateOnly chosen)
    {
        loading = true;
        date = chosen;
        day = journal.Days.GetValueOrDefault(date) ?? new Day();
        month = journal.Plan(date);
        var dt = date.ToDateTime(TimeOnly.MinValue);
        CalendarBox.SelectedDate = CalendarBox.DisplayDate = dt;
        DayTitle.Text = date.ToString("d MMMM yyyy, dddd", Ru);
        MonthTitle.Text = "Итоги на " + date.ToString("dd.MM.yyyy");
        TaskTitle.Text = "Задачи на " + date.ToString("dd.MM.yyyy");
        WriteFields();
        RefreshTasks();
        RefreshData();
        loading = false;
    }

    private void RefreshData()
    {
        bool wasLoading = loading;
        loading = true;
        var entries = journal.Range(Journal.First(date), Journal.Last(date)).Select(p => new DateLine(p.Key,
            p.Key.ToString("dd.MM"), F(p.Value.Close.Sales), P(p.Value.Close.Sales, p.Value.Close.Plan))).ToList();
        Dates.ItemsSource = entries;
        Dates.SelectedItem = entries.Find(r => r.Date == date);
        if (Dates.SelectedItem != null) Dates.ScrollIntoView(Dates.SelectedItem);
        if (previousPage != 3) DeleteDayMenu.Header = $"Удалить день {date:dd.MM.yyyy}...";
        RefreshDay();
        RefreshMonth();
        loading = wasLoading;
    }

    private record DateLine(DateOnly Date, string Label, string Value, string Rate);
    private void Go(DateOnly next)
    {
        if (loading || next == date || next.Year is < 1900 or > 2100) return;
        if (!dirty || Save(true)) LoadDate(next);
        else
        {
            loading = true;
            CalendarBox.SelectedDate = date.ToDateTime(TimeOnly.MinValue);
            Dates.SelectedItem = Dates.Items.OfType<DateLine>().FirstOrDefault(d => d.Date == date);
            loading = false;
        }
    }
    private void PreviousDay(object s, RoutedEventArgs e) => Go(date.AddDays(-1));
    private void NextDay(object s, RoutedEventArgs e) => Go(date.AddDays(1));
    private void Today(object s, RoutedEventArgs e) => Go(DateOnly.FromDateTime(DateTime.Today));
    private void Picked(object s, SelectionChangedEventArgs e)
    {
        if (CalendarBox.SelectedDate is DateTime d) Go(DateOnly.FromDateTime(d));
    }
    private void ChooseDay(object s, SelectionChangedEventArgs e)
    {
        if (Dates.SelectedItem is DateLine line) Go(line.Date);
    }
    private void ChangePage(object s, SelectionChangedEventArgs e)
    {
        if (loading || e.OriginalSource != Pages) return;
        if (dirty && !Save(true))
        {
            loading = true;
            Pages.SelectedIndex = previousPage;
            loading = false;
            return;
        }
        previousPage = Pages.SelectedIndex;
        DeleteDayMenu.IsEnabled = previousPage != 3;
        Side.Visibility = previousPage == 3 ? Visibility.Collapsed : Visibility.Visible;
        if (previousPage == 3) Run(ShowPeriod);
    }
}
