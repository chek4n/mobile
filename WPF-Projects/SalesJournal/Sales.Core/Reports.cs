using static Sales.Core.Numbers;

namespace Sales.Core;

public record PointData(string Label, decimal? Plan, decimal? Fact);
public record PeriodRow(DateOnly Date, decimal? Plan, decimal? Fact, decimal? Hit, decimal? Kpc,
    decimal? Sbp, decimal? Returns, decimal? Check, string Note)
{
    public string Completion => P(Fact, Plan);
    public decimal? Difference => Fact - Plan;
}
public record Totals(decimal Planned, decimal? Sales, int Reported, decimal? Returns, decimal? Average,
    decimal? Check, int Achieved, int Comparable);
public record MonthReport(decimal? Sales, decimal? Left, decimal? Excess, decimal? Daily, decimal? Forecast, int DaysLeft,
    int Closed, decimal?[] Values, decimal? WeeklyCheck);

public static class Reports
{
    public static readonly string[] Names = ["Продажи, ₽", "Hit, %", "КПЧ", "СБП, %", "Пенетрация, %",
        "Сборка ОМНИ, %", "CCE", "Средний чек, ₽", "Возвраты, ₽"];

    public static decimal? Value(Day day, int time, Metric metric) => metric switch
    {
        Metric.Sales => day.Hours[time].Sales,
        Metric.Hit => day.Hours[time].Hit,
        Metric.Kpc => day.Hours[time].Kpc,
        Metric.Sbp => day.Hours[time].Sbp,
        Metric.Penetration => day.Penetration,
        Metric.Omni => day.Omni,
        Metric.Cce => day.Cce,
        Metric.AverageCheck => day.AverageCheck,
        _ => day.Returns
    };

    public static decimal? Target(Month month, Day day, int time, Metric metric) => metric switch
    {
        Metric.Sales => day.Hours[time].Plan,
        Metric.Hit => day.HitPlan ?? month.Targets[1],
        Metric.Kpc => day.KpcPlan ?? month.Targets[2],
        Metric.Returns => null,
        _ => month.Targets[(int)metric]
    };

    public static List<PeriodRow> Rows(Journal journal, DateOnly start, DateOnly end, int time, Metric metric = Metric.Sales)
    {
        var rows = new List<PeriodRow>();
        foreach (var (date, day) in journal.Range(start, end))
        {
            var h = day.Hours[time];
            rows.Add(new(date, Target(journal.Plan(date), day, time, metric), Value(day, time, metric), h.Hit, h.Kpc, h.Sbp, time == 4 ? day.Returns : null,
                time == 4 ? day.AverageCheck : null, day.Note));
        }
        return rows;
    }

    private static decimal? Sum(IEnumerable<decimal?> values)
    {
        var known = values.OfType<decimal>().ToArray();
        return known.Length == 0 ? null : known.Sum();
    }

    // Средний чек считаем по числу чеков, исключая дни без количества или выручки.
    public static decimal? AverageCheck(IEnumerable<Day> days)
    {
        var known = days.Where(d => d.AverageCheck != null).ToList();
        return known.Count == 0 ? null : known.Sum(d => d.Close.Sales) / known.Sum(d => d.Checks);
    }

    public static Totals Period(Journal journal, DateOnly start, DateOnly end, int time)
    {
        var rows = Rows(journal, start, end, time);
        var comparable = rows.Where(r => r.Fact.HasValue && r.Plan > 0).ToArray();
        return new(rows.Sum(r => r.Plan ?? 0), Sum(rows.Select(r => r.Fact)), rows.Count(r => r.Fact.HasValue),
            Sum(rows.Select(r => r.Returns)), rows.Average(r => r.Fact),
            time == 4 ? AverageCheck(journal.Range(start, end).Select(p => p.Value)) : null,
            comparable.Count(r => r.Fact >= r.Plan), comparable.Length);
    }

    public static (decimal? Plan, decimal? Fact, int Count) Indicator(Journal data, DateOnly first, DateOnly last, int time, Metric metric)
    {
        var rows = Rows(data, first, last, time, metric).Where(r => r.Fact.HasValue).ToArray();
        decimal? fact = metric switch
        {
            Metric.AverageCheck => AverageCheck(data.Range(first, last).Select(p => p.Value)),
            Metric.Returns => Sum(rows.Select(r => r.Fact)),
            _ => rows.Average(r => r.Fact)
        };
        return (rows.Average(r => r.Plan), fact, rows.Length);
    }

    public static MonthReport Monthly(Journal journal, DateOnly date)
    {
        Month month = journal.Plan(date);
        var days = journal.Range(Journal.First(date), date).ToList();
        var closed = days.Where(x => x.Value.Close.Sales != null).ToList();
        bool useBase = month.Actuals[0] != null && month.Through <= date;
        var included = closed.Where(x => !useBase || x.Key > month.Through).ToList();
        decimal? sales = useBase ? month.Actuals[0] + included.Sum(x => x.Value.Close.Sales)
            : Sum(included.Select(x => x.Value.Close.Sales));
        int elapsed = (useBase ? month.Through!.Value.Day : 0) + included.Count;
        int remaining = Journal.Last(date).Day - date.Day;
        decimal? gap = month.Targets[0] - (sales ?? 0);
        decimal? left = gap.HasValue ? Math.Max(0, gap.Value) : null;
        var values = new decimal?[8];
        values[0] = sales;
        for (int i = 1; i < 8; i++)
            values[i] = (i == (int)Metric.AverageCheck ? AverageCheck(closed.Select(x => x.Value)) :
                closed.Average(x => Value(x.Value, 4, (Metric)i))) ?? month.Actuals[i];
        var week = journal.Range(date.AddDays(-6), date).Select(p => p.Value);
        return new(sales, left, gap.HasValue ? Math.Max(0, -gap.Value) : null,
            remaining == 0 ? null : left / remaining, elapsed == 0 ? null : sales / elapsed * (elapsed + remaining),
            remaining, closed.Count, values, AverageCheck(week));
    }

    public static List<PointData> Chart(Journal journal, DateOnly start, DateOnly end, int time, Metric metric, bool cumulative)
    {
        var result = new List<PointData>();
        decimal plan = 0, sales = 0;
        for (int i = 0; i <= end.DayNumber - start.DayNumber; i++)
        {
            DateOnly date = start.AddDays(i);
            string label = date.ToString(start.Year == end.Year ? "dd.MM" : "dd.MM.yy");
            if (!journal.Days.TryGetValue(date, out var day)) { result.Add(new(label, null, null)); continue; }
            decimal? p = Target(journal.Plan(date), day, time, metric);
            decimal? f = Value(day, time, metric);
            if (cumulative && metric == Metric.Sales)
            {
                if (p != null) p = plan += p.Value;
                if (f != null) f = sales += f.Value;
            }
            result.Add(new(label, p, f));
        }
        return result;
    }
}
