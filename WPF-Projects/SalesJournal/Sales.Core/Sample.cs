namespace Sales.Core;

public static class Sample
{
    public static Journal Create(DateOnly today)
    {
        Journal journal = new();
        Random random = new(43);
        for (int n = 89; n >= 0; n--)
        {
            DateOnly date = today.AddDays(-n);
            DateOnly first = Journal.First(date);
            if (!journal.Months.ContainsKey(first))
                journal.Months[first] = new Month { Store = "Учебный магазин", Targets =
                    [32500000, 10.5m, 1.37m, 27, 79, 93, 5500, 9050] };
            Day d = new() { Goal = 90, HitPlan = 10.5m, KpcPlan = 1.37m, Returns = random.Next(5000, 71000),
                Checks = random.Next(90, 139), Penetration = random.Next(72, 94), Omni = random.Next(87, 100),
                Cce = random.Next(4900, 6210) };
            decimal total = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 1350000 : 960000;
            d.Spread(total);
            decimal rate = random.Next(75, 120) / 100m;
            foreach (Entry h in d.Hours)
            {
                h.Sales = Math.Round(h.Plan!.Value * rate * random.Next(95, 106) / 100);
                h.Hit = random.Next(860, 1430) / 100m;
                h.Kpc = random.Next(115, 185) / 100m;
                h.Sbp = random.Next(210, 390) / 10m;
            }
            journal.Days[date] = d;
        }
        Day last = journal.Days[today];
        last.Spread(812500);
        decimal[] sales = [103519, 321873, 490184, 718165, 885223];
        decimal[] hit = [11.31m, 12.69m, 14.62m, 14, 14.11m];
        decimal[] kpc = [1.75m, 1.80m, 1.50m, 1.57m, 1.50m];
        decimal[] sbp = [25, 19, 28, 28, 31];
        for (int i = 0; i < 5; i++)
        {
            var h = last.Hours[i];
            h.Sales = sales[i]; h.Hit = hit[i]; h.Kpc = kpc[i]; h.Sbp = sbp[i];
        }
        last.Returns = 117675;
        last.Tasks = [new Duty { Name = "Принять поставку", Owner = "Анна", Deadline = "09:30", Done = true },
            new Duty { Name = "Проверить сборку ОМНИ", Owner = "Иван", Deadline = "17:00" },
            new Duty { Name = "Подготовить зал к открытию", Owner = "Вся смена", Deadline = "Закрытие" }];
        last.Note = "Проверить остатки перед следующей сменой.";
        return journal;
    }
}
