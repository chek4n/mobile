namespace Sales.Core;

public record Distribution(decimal Remaining, List<(DateOnly Date, decimal Total)> Days);

public static class Planning
{
    // Учитываем готовые закрытия, затем резервы по дням с планом, но без факта.
    public static Distribution Suggest(Journal journal, DateOnly start)
    {
        Month settings = journal.Plan(start);
        if (settings.Targets[0] is null or <= 0) throw new InvalidDataException("Сначала укажите месячный план продаж.");
        decimal free = settings.Targets[0]!.Value - (settings.Actuals[0] ?? 0);
        List<DateOnly> dates = new();
        for (var date = Journal.First(start); date <= Journal.Last(start); date = date.AddDays(1))
        {
            if (date <= settings.Through) continue;
            if (journal.Days.TryGetValue(date, out var day))
            {
                if (day.Close.Sales != null) { free -= day.Close.Sales.Value; continue; }
                if (day.Close.Plan != null) { free -= day.Close.Plan.Value; continue; }
                if (day.Hours.Any(h => !h.Empty)) continue;
            }
            if (date >= start) dates.Add(date);
        }
        free = Math.Round(free, 2);
        var result = new Distribution(free, new());
        if (free <= 0 || dates.Count == 0) return result;
        decimal value = Math.Floor(free * 100 / dates.Count) / 100;
        int cents = (int)((free - value * dates.Count) * 100);
        for (int i = 0; i < dates.Count; i++)
            result.Days.Add((dates[i], value + (i < cents ? .01m : 0)));
        return result;
    }

    public static Journal Apply(Journal journal, Distribution plan)
    {
        Journal result = new() { Days = new(journal.Days), Months = journal.Months };
        foreach (var (date, amount) in plan.Days)
        {
            var day = new Day();
            if (journal.Days.TryGetValue(date, out var old))
                day = System.Text.Json.JsonSerializer.Deserialize<Day>(System.Text.Json.JsonSerializer.Serialize(old))!;
            day.Spread(amount);
            result.Days[date] = day;
        }
        return result;
    }
}
