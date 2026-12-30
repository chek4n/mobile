using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Sales.Core;
using static Sales.Core.Numbers;

namespace Sales.Desktop;

public partial class MainWindow
{
    private readonly TextBox[,] inputs = new TextBox[5, 5];
    private readonly TextBox[] extra = new TextBox[8];
    private readonly TextBox[] plans = new TextBox[8];
    private readonly TextBlock[] facts = new TextBlock[8], rates = new TextBlock[8];
    private static readonly string[] labels = ["План, ₽", "Факт, ₽", "Hit, %", "КПЧ", "СБП, %"];
    private static readonly string[] more = ["Возвраты, ₽", "Чеки, шт.", "Цель, %", "План Hit, %", "План КПЧ",
        "Пенетрация, %", "Сборка ОМНИ, %", "CCE"];

    private TextBox Field(Panel panel, string name)
    {
        var box = new TextBox { ToolTip = name };
        box.TextChanged += Changed;
        var item = new StackPanel();
        item.Children.Add(new TextBlock { Text = name, Foreground = Brushes.DarkSlateGray, Margin = new Thickness(4, 2, 0, 0), FontSize = 13 });
        item.Children.Add(box);
        panel.Children.Add(item);
        return box;
    }

    private void SetupFields()
    {
        for (int i = 0; i < 5; i++)
        {
            var panel = new UniformGrid { Columns = 5 };
            for (int j = 0; j < 5; j++)
                inputs[i, j] = i == 4 && j == 0 ? DayPlan : Field(panel, labels[j]);
            if (i == 4)
            {
                panel.Children.Insert(0, new TextBlock { Text = "Дневной план\nуказан выше", Margin = new Thickness(4), FontSize = 13 });
                for (int j = 0; j < 8; j++) extra[j] = Field(panel, more[j]);
            }
            Times.Items.Add(new TabItem { Header = Day.Times[i], Content = panel });
        }
        Times.SelectedIndex = 0;
        foreach (var box in new[] { DayPlan, Opening, StoreName, Note }) box.TextChanged += Changed;
        Cutoff.SelectedDateChanged += Changed;
        CreateKpiGrid();
    }

    private void CreateKpiGrid()
    {
        foreach (int width in new[] { 20, 17, 16, 14 })
            KpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
        var line = new SolidColorBrush(Color.FromRgb(184, 203, 199));
        var header = new SolidColorBrush(Color.FromRgb(232, 239, 238));
        void Add(FrameworkElement element, int row, int col)
        {
            if (element is TextBlock text)
            {
                text.TextAlignment = TextAlignment.Center;
                text.VerticalAlignment = VerticalAlignment.Center;
            }
            var cell = new Border
            {
                Child = element, Background = row == 0 ? header : Brushes.White,
                BorderBrush = line, BorderThickness = new Thickness(col == 0 ? 1 : 0, row == 0 ? 1 : 0, 1, 1)
            };
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            KpiGrid.Children.Add(cell);
        }
        string[] heads = ["Показатель", "План", "Факт", "К плану"];
        KpiGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });
        for (int c = 0; c < heads.Length; c++)
            Add(new TextBlock { Text = heads[c], 
                FontWeight = FontWeights.SemiBold }, 0, c);
        for (int i = 0; i < 8; i++)
        {
            KpiGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(33) });
            Add(new TextBlock { Text = Reports.Names[i], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3) }, i + 1, 0);
            plans[i] = new TextBox { TextAlignment = TextAlignment.Center, BorderThickness = new Thickness(0), Margin = new Thickness(0) };
            plans[i].TextChanged += Changed;
            Add(plans[i], i + 1, 1);
            facts[i] = new TextBlock();
            rates[i] = new TextBlock();
            Add(facts[i], i + 1, 2);
            Add(rates[i], i + 1, 3);
        }
    }

    private void WriteFields()
    {
        for (int i = 0; i < 5; i++)
        {
            Entry h = day.Hours[i];
            decimal?[] values = [h.Plan, h.Sales, h.Hit, h.Kpc, h.Sbp];
            for (int j = 0; j < 5; j++) inputs[i, j].Text = Edit(values[j]);
        }
        decimal?[] close = [day.Returns, day.Checks, day.Goal, day.HitPlan, day.KpcPlan,
            day.Penetration, day.Omni, day.Cce];
        for (int i = 0; i < 8; i++)
        {
            extra[i].Text = Edit(close[i]);
            plans[i].Text = Edit(month.Targets[i]);
        }
        Opening.Text = Edit(month.Actuals[0]);
        Cutoff.SelectedDate = month.Through?.ToDateTime(TimeOnly.MinValue);
        StoreName.Text = month.Store;
        Note.Text = day.Note;
    }

    // Введённые значения сначала проверяем в отдельном объекте.
    private void ReadFields()
    {
        var fresh = new Day { Note = Note.Text, Tasks = day.Tasks };
        for (int i = 0; i < 5; i++)
        {
            decimal? N(int c) => Read(inputs[i, c].Text, Day.Times[i] + " " + labels[c], c is 2 or 4 ? 100 : 999999999999m);
            fresh.Hours[i] = new Entry { Plan = N(0), Sales = N(1), Hit = N(2), Kpc = N(3), Sbp = N(4) };
        }
        decimal? V(int i) => Read(extra[i].Text, more[i], i is 3 or 5 or 6 ? 100 : 999999999999m);
        fresh.Returns = V(0); fresh.Checks = V(1); fresh.Goal = V(2); fresh.HitPlan = V(3);
        fresh.KpcPlan = V(4); fresh.Penetration = V(5); fresh.Omni = V(6); fresh.Cce = V(7);

        Storage.ValidateDay(fresh);
        var settings = new Month { Store = StoreName.Text, Through = Cutoff.SelectedDate is DateTime d ? DateOnly.FromDateTime(d) : null };
        for (int i = 0; i < 8; i++)
        {
            decimal max = i is 1 or 3 or 4 or 5 ? 100 : 999999999999m;
            settings.Targets[i] = Read(plans[i].Text, Reports.Names[i], max);
            settings.Actuals[i] = i == 0 ? Read(Opening.Text, Reports.Names[i], max) : month.Actuals[i];
        }
        Storage.ValidateMonth(Journal.First(date), settings);
        day = fresh;
        month = settings;
    }

    private void RefreshDay()
    {
        HourTable.ItemsSource = day.Hours.Select((h, i) => new { Label = Day.Times[i], Plan = F(h.Plan),
            Fact = F(h.Sales), Rate = P(h.Sales, h.Plan), Diff = F(h.Sales - h.Plan),
            Hit = F(h.Hit), Kpc = F(h.Kpc), Sbp = F(h.Sbp) }).ToList();
        HourTable.SelectedIndex = Times.SelectedIndex;
        ShowSlot();
        var m = Reports.Monthly(journal, date);
        var c = day.Close;
        string goal = day.Goal > 0 && c.Plan > 0 ? $"    Цель {F(day.Goal)}% = {F(c.Plan * day.Goal / 100)} ₽" : "";
        DayResult.Text = $"День    {F(c.Sales)} из {F(c.Plan)} ₽    Выполнение {P(c.Sales, c.Plan)}{goal}    Средний чек {F(day.AverageCheck)} ₽";
        MonthResult.Text = $"Месяц по {date:dd.MM}    {F(m.Sales)} из {F(month.Targets[0])} ₽    {P(m.Sales, month.Targets[0])}    " +
            (m.Excess > 0 ? $"Сверх плана {F(m.Excess)} ₽" : $"Осталось {F(m.Left)} ₽");
        DrawDay();
    }

    private void ShowSlot()
    {
        int i = Times.SelectedIndex;
        if (i < 0) return;
        Entry h = day.Hours[i];
        decimal? diff = h.Sales - h.Plan;
        SlotResult.Foreground = diff == null || h.Plan == 0 ? Brushes.Black : diff < 0 ? new SolidColorBrush(Color.FromRgb(166, 65, 38)) : new SolidColorBrush(Color.FromRgb(20, 107, 86));
        SlotResult.Text = Day.Times[i] + "    " + (h.Sales == null ? "Факт ещё не указан" : h.Plan is null or 0
            ? "Укажите план больше нуля для расчёта процента" : $"Выполнено {P(h.Sales, h.Plan)}    " +
            (diff < 0 ? $"До плана {F(-diff)} ₽" : $"Сверх плана {F(diff)} ₽"));
        if (i == 4 && h.Sales.HasValue && h.Plan > 0 && day.Goal > 0)
        {
            decimal needed = day.Goal.Value * h.Plan.Value / 100 - h.Sales.Value;
            SlotResult.Text += needed > 0 ? $"    До цели {F(needed)} ₽" : "    Цель достигнута";
        }
        if (day.Hours.Take(i).Any(x => x.Sales > h.Sales || x.Plan > h.Plan))
            SlotResult.Text += "    Проверьте уменьшение накопительной суммы.";
    }

    private void TimeChanged(object s, SelectionChangedEventArgs e)
    {
        if (loading || e.OriginalSource != Times) return;
        HourTable.SelectedIndex = Times.SelectedIndex;
        ShowSlot();
    }
    private void ChooseHour(object s, SelectionChangedEventArgs e)
    {
        if (!loading && HourTable.SelectedIndex >= 0) Times.SelectedIndex = HourTable.SelectedIndex;
    }
    private void DrawDay()
    {
        var metric = (Metric)DayMetric.SelectedIndex;
        var values = Enumerable.Range(0, 5).Select(i => new PointData(Day.Times[i],
            Reports.Target(month, day, i, metric), Reports.Value(day, i, metric))).ToList();
        DayChart.Show(values, Reports.Names[(int)metric]);
    }
    private void MetricChanged(object s, SelectionChangedEventArgs e) { if (!loading) DrawDay(); }

    private void RefreshMonth()
    {
        var report = Reports.Monthly(journal, date);
        for (int i = 0; i < 8; i++)
        {
            decimal? value = report.Values[i], target = month.Targets[i];
            facts[i].Text = F(value);
            rates[i].Text = P(value, target);
            rates[i].Foreground = target is null or <= 0 || value == null ? Brushes.Black :
                value >= target ? new SolidColorBrush(Color.FromRgb(20, 107, 86)) : new SolidColorBrush(Color.FromRgb(166, 65, 38));
        }
        Forecast.Text = $"Закрыто дней в журнале {report.Closed}. " +
            (report.Excess > 0 ? $"Сверх плана {F(report.Excess)} ₽." : $"До плана {F(report.Left)} ₽.") +
            (report.DaysLeft == 0 ? " Конец месяца." : $" Осталось дней {report.DaysLeft}. В день нужно {F(report.Daily)} ₽.");
        Pace.Text = $"Прогноз по текущему темпу {F(report.Forecast)} ₽. Средний чек за последние 7 дней {F(report.WeeklyCheck)} ₽.";
    }

    private bool Confirm(string message) => MessageBox.Show(this, message, Title, MessageBoxButton.YesNo,
        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Distribute(object s, RoutedEventArgs e)
    {
        if (!Save(true)) return;
        if (day.Close.Plan is null or <= 0) { Info("Сначала укажите дневной план.", true); DayPlan.Focus(); return; }
        if (day.Hours.Take(4).Any(h => h.Plan.HasValue) && !Confirm("Заменить планы на 13, 15, 17 и 20 часов? Факты сохранятся.")) return;
        var d = new Day();
        d.Spread(day.Close.Plan.Value);
        for (int i = 0; i < 4; i++) inputs[i, 0].Text = Edit(d.Hours[i].Plan);
        Save(true);
    }

    private void Yesterday(object s, RoutedEventArgs e)
    {
        if (!Save(true)) return;
        if (!journal.Days.TryGetValue(date.AddDays(-1), out var old) || old.Hours.All(h => h.Plan == null))
        { Info("За вчера планы не найдены.", true); return; }
        if (day.Hours.Any(h => h.Plan.HasValue) && !Confirm("Заменить планы продаж на вчерашние?")) return;
        for (int i = 0; i < 5; i++) inputs[i, 0].Text = Edit(old.Hours[i].Plan);
        Save(true);
    }

    private void PreviousMonth(object s, RoutedEventArgs e)
    {
        var old = journal.Plan(date.AddMonths(-1));
        if (old.Empty) { Info("За прошлый месяц нет планов.", true); return; }
        if (!Save(true) || !Confirm("Скопировать плановые показатели прошлого месяца?")) return;
        for (int i = 0; i < 8; i++) plans[i].Text = Edit(old.Targets[i]);
        if (StoreName.Text.Length == 0) StoreName.Text = old.Store;
        Save(true);
    }
}
