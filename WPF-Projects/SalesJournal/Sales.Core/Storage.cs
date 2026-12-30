using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;
using static Sales.Core.Numbers;

namespace Sales.Core;

public static class Storage
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static void ValidateDay(Day d)
    {
        if (d == null || d.Hours?.Length != 5 || d.Tasks == null || d.Note == null ||
            d.Tasks.Any(t => t == null || t.Name == null || t.Owner == null || t.Deadline == null))
            throw new InvalidDataException("Повреждена запись дня.");
        foreach (Entry h in d.Hours)
        {
            if (h == null) throw new InvalidDataException("Пустая контрольная точка.");
            Check(h.Plan); Check(h.Sales); Check(h.Hit, 100); Check(h.Kpc); Check(h.Sbp, 100);
        }
        Check(d.Returns); Check(d.Goal, 1000); Check(d.Checks); Check(d.HitPlan, 100);
        Check(d.KpcPlan); Check(d.Penetration, 100); Check(d.Omni, 100); Check(d.Cce);

        if (d.Checks.HasValue && d.Checks % 1 != 0) throw new InvalidDataException("Количество чеков должно быть целым.");
    }

    private static void Check(decimal? value, decimal max = 999999999999m, bool signed = false)
    {
        if (value == null) return;
        if (value > max || value < (signed ? -max : 0) || value != decimal.Round(value.Value, 4))
            throw new InvalidDataException("Проверьте диапазон показателя и число знаков после запятой.");
    }

    public static void ValidateMonth(DateOnly first, Month m)
    {
        // В прежнем формате средний чек занимал последнюю позицию из десяти.
        if (m?.Targets?.Length == 10 && m.Actuals?.Length == 10)
        {
            m.Targets = [..m.Targets.Take(7), m.Targets[9]];
            m.Actuals = [..m.Actuals.Take(7), m.Actuals[9]];
        }
        if (first.Day != 1 || m == null || m.Targets?.Length != 8 || m.Actuals?.Length != 8 || m.Store == null)
            throw new InvalidDataException("Неверная запись месяца.");
        if (m.Through != null && Journal.First(m.Through.Value) != first)
            throw new InvalidDataException("Дата сводки должна быть в выбранном месяце.");
        if (m.Actuals[0].HasValue != m.Through.HasValue)
            throw new InvalidDataException("Укажите сумму и дату начальной сводки вместе или очистите оба поля.");
        for (int i = 0; i < 8; i++)
        {
            decimal max = i is 1 or 3 or 4 or 5 ? 100 : 999999999999m;
            Check(m.Targets[i], max);
            Check(m.Actuals[i], max);
        }
    }

    public static Journal Read(string file)
    {
        if (new FileInfo(file).Length > 100_000_000) throw new InvalidDataException("Файл больше 100 МБ.");
        string text = File.ReadAllText(file);
        using var root = JsonDocument.Parse(text);
        if (root.RootElement.ValueKind != JsonValueKind.Object || !root.RootElement.TryGetProperty("Days", out _) ||
            !root.RootElement.TryGetProperty("Months", out _) || !root.RootElement.TryGetProperty("Version", out _))
            throw new InvalidDataException("Файл не соответствует формату журнала.");
        Journal? journal = JsonSerializer.Deserialize<Journal>(text, Options);
        if (journal?.Version != 1 || journal.Days == null || journal.Months == null)
            throw new InvalidDataException("Неверная версия или структура журнала.");
        foreach (var (date, day) in journal.Days) { ValidateDate(date); ValidateDay(day); }
        foreach (var (date, month) in journal.Months) { ValidateDate(date); ValidateMonth(date, month); }
        return journal;
    }

    public static void ValidateDate(DateOnly date)
    {
        if (date.Year is < 1900 or > 2100) throw new InvalidDataException("Выберите дату в пределах 1900–2100 годов.");
    }

    public static void Save(string path, Journal journal, bool backup = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(journal, Options));
            if (backup && File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    // При частичной загрузке заменяются целые дни. Месячные настройки остаются локальными.
    public static Journal Merge(Journal local, Journal incoming, DateOnly start, DateOnly end, bool overwrite)
    {
        Journal result = new() { Days = new(local.Days), Months = new(local.Months) };
        foreach (var (date, day) in incoming.Range(start, end))
            if (overwrite || !result.Days.ContainsKey(date)) result.Days[date] = day;
        return result;
    }

    // При повторном импорте не затрагиваем уже заданные планы и ручные факты.
    public static int FillTargets(Journal result, Journal incoming)
    {
        int added = 0;
        foreach (var (key, source) in incoming.Months)
        {
            Month current = result.Plan(key);
            var targets = current.Targets.ToArray();
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] == null && source.Targets[i] != null)
                {
                    targets[i] = source.Targets[i];
                    added++;
                }
            result.Months[key] = new Month { Targets = targets, Store = current.Store,
                Actuals = current.Actuals, Through = current.Through };
        }
        return added;
    }

    private const string Plans = ";Месяц продажи;Месяц Hit;Месяц КПЧ;Месяц СБП;Месяц пенетрация;Месяц ОМНИ;Месяц CCE;Месяц средний чек";
    public const string Header = "Дата;Время;План;Факт;Hit;КПЧ;СБП;Возвраты;Чеки;Цель;План Hit;План КПЧ;Пенетрация;ОМНИ;CCE";
    public static Journal Import(string file, DateOnly start, DateOnly end)
    {
        Journal journal = new();
        var seen = new HashSet<(DateOnly, int)>();
        using var reader = File.OpenText(file);
        string? columns = reader.ReadLine();
        bool legacy = columns == Header + ";SWING;LFL";
        bool hasPlans = columns == Header + Plans;
        if (!legacy && !hasPlans && columns != Header) throw new InvalidDataException("Нужен CSV по образцу Example.csv, с разделителем «;».");
        int number = 1;
        while (reader.ReadLine() is string line)
        {
            number++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] s = line.Split(';').Select(x => x.Trim().Trim('"')).ToArray();
            if (legacy && s.Length == 17) s = s[..15];
            if (s.Length != (hasPlans ? 23 : 15) || !DateOnly.TryParseExact(s[0], "dd.MM.yyyy", Ru, System.Globalization.DateTimeStyles.None, out DateOnly date))
                throw new InvalidDataException($"Строка {number}. Проверьте дату и количество столбцов.");
            if (date < start || date > end) continue;
            ValidateDate(date);
            int i = Array.IndexOf(Day.Times, s[1]);
            if (i < 0 || !seen.Add((date, i)) || i < 4 && s.Skip(7).Any(x => x.Length > 0))
                throw new InvalidDataException($"Строка {number}. Проверьте время, повторяющиеся записи и поля закрытия.");
            if (!journal.Days.TryGetValue(date, out var day)) journal.Days[date] = day = new Day();
            decimal? N(int c) => Numbers.Read(s[c], $"строка {number}, столбец {c + 1}");
            day.Hours[i] = new Entry { Plan = N(2), Sales = N(3), Hit = N(4), Kpc = N(5), Sbp = N(6) };
            if (i == 4)
            {
                if (hasPlans)
                {
                    var first = Journal.First(date);
                    var settings = journal.Plan(date);
                    for (int j = 0; j < 8; j++)
                    {
                        var amount = N(15 + j);
                        if (!amount.HasValue) continue;
                        if (settings.Targets[j] != null && settings.Targets[j] != amount)
                            throw new InvalidDataException($"Разные месячные планы в строке {number} для {Reports.Names[j]}.");
                        settings.Targets[j] = amount;
                    }
                    ValidateMonth(first, settings);
                    if (!settings.Empty) journal.Months[first] = settings;
                }
                day.Returns = N(7); day.Checks = N(8); day.Goal = N(9); day.HitPlan = N(10); day.KpcPlan = N(11);
                day.Penetration = N(12); day.Omni = N(13); day.Cce = N(14);
            }
            ValidateDay(day);
        }
        return journal;
    }
}
