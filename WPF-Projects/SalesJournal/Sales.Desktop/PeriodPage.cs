using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Sales.Core;
using static Sales.Core.Numbers;

namespace Sales.Desktop;

public partial class MainWindow
{
    private bool rangeChanging;
    private void SetRange(DateOnly a, DateOnly b)
    {
        rangeChanging = true;
        From.SelectedDate = a.ToDateTime(TimeOnly.MinValue);
        To.SelectedDate = b.ToDateTime(TimeOnly.MinValue);
        rangeChanging = false;
    }

    private (DateOnly Start, DateOnly End) Range()
    {
        if (From.SelectedDate == null || To.SelectedDate == null) throw new InvalidDataException("Выберите обе даты.");
        var start = DateOnly.FromDateTime(From.SelectedDate.Value);
        var end = DateOnly.FromDateTime(To.SelectedDate.Value);
        Storage.ValidateDate(start);
        Storage.ValidateDate(end);
        if (end < start) throw new InvalidDataException("Начало периода не может быть позже конца.");
        return (start, end);
    }

    private void ShowPeriod()
    {
        if (loading || rangeChanging) return;
        var (start, end) = Range();
        rangeChanging = true;
        try
        {
            var metric = (Metric)RangeMetric.SelectedIndex;
            RangeTime.IsEnabled = metric <= Metric.Sbp;
            if (!RangeTime.IsEnabled) RangeTime.SelectedIndex = 4;
            int time = RangeTime.SelectedIndex;
            var summary = Reports.Period(journal, start, end, time);
            int length = end.DayNumber - start.DayNumber + 1;
            var prior = Reports.Period(journal, start.AddDays(-length), start.AddDays(-1), time);
            decimal? difference = summary.Sales - prior.Sales;
            TotalsText.Text = $"{start:dd.MM.yyyy} – {end:dd.MM.yyyy}    {Day.Times[time]}    План {F(summary.Planned)} ₽     Продажи {F(summary.Sales)} ₽     Выполнение {P(summary.Sales, summary.Planned)}";
            MoreText.Text = $"Дней с фактом {summary.Reported} из {length}. План выполнен {summary.Achieved} из {summary.Comparable} раз. Среднее за день {F(summary.Average)} ₽." +
                (time == 4 ? $" Возвраты {F(summary.Returns)} ₽. Средний чек {F(summary.Check)} ₽." : "");
            CompareText.Text = $"За предыдущий период {start.AddDays(-length):dd.MM.yyyy} – {start.AddDays(-1):dd.MM.yyyy} продажи {F(prior.Sales)} ₽ ({prior.Reported} дн.). " +
                $"Изменение {F(difference)} ₽ ({P(difference, prior.Sales)}).";
            PeriodChart.Show(Reports.Chart(journal, start, end, time, metric, false),
                Reports.Names[(int)metric]);
            bool sales = metric == Metric.Sales;
            string name = Reports.Names[(int)metric];
            if (!sales)
            {
                var current = Reports.Indicator(journal, start, end, time, metric);
                var priorMetric = Reports.Indicator(journal, start.AddDays(-length), start.AddDays(-1), time, metric);
                string target = current.Plan == null ? "" : $"    План {F(current.Plan)}    Выполнение {P(current.Fact, current.Plan)}";
                TotalsText.Text = $"{start:dd.MM.yyyy} – {end:dd.MM.yyyy}    {Day.Times[time]}    {name}    Факт {F(current.Fact)}{target}";
                string method = metric switch { Metric.Returns => "Сумма возвратов", Metric.AverageCheck => "Выручка за дни с чеками / число чеков", _ => "Среднее по дням с данными" };
                MoreText.Text = $"{method}. Дней с данными {current.Count} из {length}.";
                CompareText.Text = $"За предыдущий период {start.AddDays(-length):dd.MM.yyyy} – {start.AddDays(-1):dd.MM.yyyy}    {F(priorMetric.Fact)}    Изменение {F(current.Fact - priorMetric.Fact)}";
            }
            Rows.Columns[1].Header = sales ? "План, ₽" : "План";
            Rows.Columns[2].Header = sales ? "Факт, ₽" : name;
            Rows.Columns[2].MinWidth = sales ? 88 : 150;
            Rows.Columns[4].Header = sales ? "Разница, ₽" : "Разница";
            for (int i = 5; i <= 9; i++) Rows.Columns[i].Visibility = sales ? Visibility.Visible : Visibility.Collapsed;
            foreach (int i in new[] { 1, 3, 4 }) Rows.Columns[i].Visibility = metric == Metric.Returns ? Visibility.Collapsed : Visibility.Visible;
            var all = Reports.Rows(journal, start, end, time, metric);
            var view = all.Where(r => Filter.SelectedIndex switch
            {
                1 => r.Plan > 0 && r.Fact >= r.Plan, 2 => r.Plan > 0 && r.Fact < r.Plan,
                3 => r.Fact == null, 4 => journal.Days[r.Date].Returns > 0, _ => true
            }).ToArray();
            RowsTitle.Text = $"Записи за период    {view.Length} из {all.Count}    (фильтр только для таблицы)";
            Rows.ItemsSource = view;
        }
        finally { rangeChanging = false; }
    }

    private void RangeOption(object s, SelectionChangedEventArgs e)
    {
        if (!loading && !rangeChanging && Pages.SelectedIndex == 3) Run(ShowPeriod);
    }
    private void ApplyRange(object s, RoutedEventArgs e) => Run(ShowPeriod);
    private void QuickRange(object s, RoutedEventArgs e)
    {
        string tag = (string)((Button)s).Tag;
        var end = date;
        DateOnly start;
        if (tag == "Y") { start = new(date.Year, 1, 1); end = new(date.Year, 12, 31); }
        else start = date.AddDays(1 - int.Parse(tag));
        SetRange(start.Year < 1900 ? new DateOnly(1900, 1, 1) : start, end);
        Run(ShowPeriod);
    }

    private void MonthChart(object s, RoutedEventArgs e)
    {
        if (!Save(true)) return;
        SetRange(Journal.First(date), Journal.Last(date));
        RangeTime.SelectedIndex = 4;
        RangeMetric.SelectedIndex = 0;
        Pages.SelectedIndex = 3;
    }
    private void OpenRow(object s, RoutedEventArgs e)
    {
        if (Rows.SelectedItem is not PeriodRow row) { Info("Выберите строку в таблице.", true); return; }
        Pages.SelectedIndex = 0;
        Go(row.Date);
        Times.SelectedIndex = RangeTime.SelectedIndex;
    }
    private void DoubleClickRow(object s, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Rows, e.OriginalSource as DependencyObject) is DataGridRow) OpenRow(s, e);
    }

    private void Copy(string text)
    {
        Clipboard.SetText(text);
        Info("Отчёт скопирован в буфер обмена.");
    }
    private void CopyPeriod(object s, RoutedEventArgs e) => Run(() =>
    {
        ShowPeriod();
        Copy(TotalsText.Text + "\n" + MoreText.Text + "\n" + CompareText.Text);
    });
    private void CopyDay(object s, RoutedEventArgs e) => Run(() =>
    {
        if (!Save(true)) return;
        int i = Times.SelectedIndex;
        Entry h = day.Hours[i];
        var text = $"{month.Store}  {date:dd.MM.yyyy}  {Day.Times[i]}\nПлан продаж {F(h.Plan)} ₽\nФакт продаж {F(h.Sales)} ₽ ({P(h.Sales, h.Plan)})\n" +
            $"Hit {F(h.Hit)}%    КПЧ {F(h.Kpc)}    СБП {F(h.Sbp)}%";
        if (i == 4) text += $"\nЦель {F(day.Goal)}%    План Hit {F(day.HitPlan ?? month.Targets[1])}%    План КПЧ {F(day.KpcPlan ?? month.Targets[2])}\n" +
            $"Возвраты {F(day.Returns)} ₽    Средний чек {F(day.AverageCheck)} ₽    Пенетрация {F(day.Penetration)}%\n{MonthResult.Text}\n{day.Note}";
        Copy(text.Trim());
    });
    private void CopyMonth(object s, RoutedEventArgs e) => Run(() =>
    {
        if (!Save(true)) return;
        var lines = Enumerable.Range(0, 8).Select(i =>
            $"{Reports.Names[i]}\t{F(month.Targets[i])}\t{facts[i].Text}\t{rates[i].Text}");
        Copy($"{month.Store}  {MonthTitle.Text}\nПоказатель\tПлан\tФакт\tВыполнение\n" +
            string.Join("\n", lines) + "\n" + Forecast.Text + "\n" + Pace.Text);
    });
}
