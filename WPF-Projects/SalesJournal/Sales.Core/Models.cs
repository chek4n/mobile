using System.Globalization;
using System.Text.Json.Serialization;

namespace Sales.Core;

// Продажи в контрольных точках — суммы с начала дня. null означает отсутствие значения.
public class Entry
{
    public decimal? Plan { get; set; }
    public decimal? Sales { get; set; }
    public decimal? Hit { get; set; }
    public decimal? Kpc { get; set; }
    public decimal? Sbp { get; set; }
    [JsonIgnore] public bool Empty => Plan == null && Sales == null && Hit == null && Kpc == null && Sbp == null;
}

public class Duty
{
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Deadline { get; set; } = "";
    public bool Done { get; set; }
}

public class Day
{
    public static readonly string[] Times = ["13:00", "15:00", "17:00", "20:00", "Закрытие"];
    public Entry[] Hours { get; set; } = [new(), new(), new(), new(), new()];
    [JsonIgnore] public Entry Close => Hours[4];
    public decimal? Returns { get; set; }
    public decimal? Checks { get; set; }
    public decimal? Goal { get; set; }
    public decimal? HitPlan { get; set; }
    public decimal? KpcPlan { get; set; }
    public decimal? Penetration { get; set; }
    public decimal? Omni { get; set; }
    public decimal? Cce { get; set; }
    public string Note { get; set; } = "";
    public List<Duty> Tasks { get; set; } = new();
    [JsonIgnore] public decimal? AverageCheck => Checks > 0 ? Close.Sales / Checks : null;
    [JsonIgnore] public bool Empty => Hours.All(h => h.Empty) && Tasks.Count == 0 && Note == "" &&
        new[] { Returns, Checks, Goal, HitPlan, KpcPlan, Penetration, Omni, Cce }.All(x => x == null);

    public void Spread(decimal total)
    {
        decimal[] weights = [0.10m, 0.30m, 0.50m, 0.80m, 1m];
        for (int i = 0; i < 5; i++) Hours[i].Plan = Math.Round(total * weights[i], 2, MidpointRounding.AwayFromZero);
    }
}

public enum Metric { Sales, Hit, Kpc, Sbp, Penetration, Omni, Cce, AverageCheck, Returns }
public class Month
{
    public decimal?[] Targets { get; set; } = new decimal?[8];
    public decimal?[] Actuals { get; set; } = new decimal?[8];
    public DateOnly? Through { get; set; }
    public string Store { get; set; } = "";
    [JsonIgnore] public bool Empty => Targets.All(v => v == null) && Actuals.All(v => v == null) && Through == null && Store == "";
}

public class Journal
{
    public int Version { get; set; } = 1;
    public SortedDictionary<DateOnly, Day> Days { get; set; } = new();
    public Dictionary<DateOnly, Month> Months { get; set; } = new();
    public static DateOnly First(DateOnly date) => new(date.Year, date.Month, 1);
    public static DateOnly Last(DateOnly date) => new(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month));
    public Month Plan(DateOnly date) => Months.GetValueOrDefault(First(date)) ?? new Month();
    public IEnumerable<KeyValuePair<DateOnly, Day>> Range(DateOnly start, DateOnly end) =>
        Days.Where(p => p.Key >= start && p.Key <= end);
}

public static class Numbers
{
    public static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    public static string F(decimal? n) => n?.ToString("#,0.##", Ru) ?? "—";
    public static string Edit(decimal? n) => n?.ToString("0.####", Ru) ?? "";
    public static decimal? Percent(decimal? fact, decimal? target) => target > 0 ? fact / target * 100 : null;
    public static string P(decimal? fact, decimal? target) => Percent(fact, target) is decimal n ? F(n) + "%" : "—";

    public static decimal? Read(string? input, string label, decimal max = 999999999999m, bool negative = false)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        string raw = input.Trim().Replace(" ", "").Replace("\u00a0", "").Replace(',', '.');
        if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out decimal amount) || amount > max || amount < (negative ? -max : 0)
            || amount != decimal.Round(amount, 4))
            throw new InvalidDataException($"Поле «{label}». Укажите число от {(negative ? -max : 0)} до {max}, не более 4 знаков после запятой.");
        return amount;
    }
}
