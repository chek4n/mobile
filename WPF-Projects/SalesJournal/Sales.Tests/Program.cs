using Sales.Core;
using static Sales.Core.Numbers;

int tests = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    Console.WriteLine("OK " + description);
    tests++;
}
void Reject(Action action, string description)
{
    bool rejected = false;
    try { action(); } catch (InvalidDataException) { rejected = true; }
    Check(rejected, description);
}

DateOnly start = new(2024, 2, 1);
var journal = new Journal();
var settings = new Month();
settings.Targets[0] = 32500000;
settings.Targets[1] = 10.5m;
journal.Months[start] = settings;
var a = new Day { Checks = 100, Returns = 117675, Note = "Проверка; смена\n№ 1" };
a.Tasks.Add(new Duty { Name = "Поставка", Done = true });
a.Spread(812500);
a.Hours[0].Sales = 103519;
a.Hours[1].Sales = 321873;
a.Close.Sales = 885223;
a.Close.Hit = 14.11m;
a.Cce = 6115;
journal.Days[start] = a;
Check(a.Hours.Select(h => h.Plan).SequenceEqual(new decimal?[] {81250, 243750, 406250, 650000, 812500}), "Доли из таблицы ТЗ");
Check(Math.Round(Percent(885223, 812500)!.Value, 2) == 108.95m, "План перевыполнен");
Check(Percent(1, 0) == null && Percent(null, 10) == null && Percent(0, 10) == 0, "Ноль и пустой факт различаются");
Check(Read("12 345,6", "") == Read("12345.60", ""), "Числа с точкой или запятой");
Reject(() => Read("-10", ""), "Отрицательная выручка");
Reject(() => Storage.ValidateDay(new Day { Checks = 5.3m }), "Дробное количество чеков");
Reject(() => Storage.ValidateDay(new Day { Omni = 101 }), "Процент больше 100");
Check(Reports.Monthly(journal, start).Sales == 885223, "Часы не суммируются, возвраты не вычитаются повторно");
Check(Reports.Monthly(journal, start).DaysLeft == 28, "Високосный февраль");
var b = new Day { Checks = 50 };
b.Close.Sales = 100000;
b.Close.Plan = 120000;
b.Close.Hit = 10;
journal.Days[start.AddDays(1)] = b;
var c = new Day();
c.Hours[0].Sales = 50;
journal.Days[start.AddDays(2)] = c;
var period = Reports.Period(journal, start, start.AddDays(2), 4);
Check(period.Sales == 985223 && period.Reported == 2 && period.Average == 985223m / 2, "Среднее только по закрытиям");
Check(period.Comparable == 2 && period.Achieved == 1, "Дни с выполненным планом");
Check(period.Check == 985223m / 150, "Средний чек взвешен по чекам");
Check(Reports.Period(journal, start, start.AddDays(2), 0).Sales == 103569, "Срез 13 часов");
Check(Reports.Period(journal, start.AddDays(8), start.AddDays(10), 4).Sales == null, "Пустой период");
Check(Reports.Monthly(journal, start).Sales == 885223, "Будущие даты исключены");
Check(Reports.Monthly(journal, start.AddDays(2)).Values[1] == 12.055m, "Средний Hit по закрытиям");
settings.Through = start;
settings.Actuals[0] = 12696762;
settings.Actuals[1] = 9.67m;
var m = Reports.Monthly(journal, start.AddDays(1));
Check(m.Sales == 12796762 && m.Values[1] == 12.055m, "Данные закрытий важнее старого ручного значения");
Check(Reports.Monthly(journal, start).Left == 19803238, "Остаток из ТЗ");
Check(Reports.Monthly(journal, Journal.Last(start)).Daily == null, "Последний день месяца");
settings.Through = start.AddMonths(1);
Reject(() => Storage.ValidateMonth(start, settings), "Сводка с чужой датой");
settings.Through = start;
var points = Reports.Chart(journal, start, start.AddDays(3), 4, Metric.Sales, true);
Check(points.Count == 4 && points[1].Fact == 985223 && points[3].Fact == null, "Нарастающий график с пропуском");
var split = Planning.Suggest(journal, start);
Check(split.Days.Count == 26 && split.Days.Sum(i => i.Total) == 32500000 - 12796762, "Распределение с точностью до копейки");
var filled = Planning.Apply(journal, split);
Check(filled.Days.Count == 29 && c.Close.Plan == null && filled.Days[start].Close.Sales == 885223, "Защита введённых часов");
Check(Planning.Suggest(filled, start).Days.Count == 0, "Повтор не создаёт дубликатов");
var demo = Sample.Create(start);
Check(demo.Days.Count == 90 && demo.Days[start].Tasks.Count == 3, "Учебный журнал");

string folder = Directory.CreateTempSubdirectory("SalesTests-").FullName;
string file = Path.Combine(folder, "data.json");
string csv = Path.Combine(folder, "report.csv");
try
{
    Storage.Save(file, journal, true);
    var copy = Storage.Read(file);
    Check(copy.Days[start].Note == a.Note && copy.Days[start].Tasks[0].Done, "Сохранение заметок и задач");
    Storage.Save(file, demo, true);
    Check(Storage.Read(file + ".bak").Days.Count == 3, "Предыдущая копия");
    File.WriteAllLines(csv, [Storage.Header, "01.02.2024;Закрытие;812500;885223;;;;;;;;;;;6115", "02.02.2024;Закрытие;120000;100000;;;;;;;;;;;"]);
    var part = Storage.Import(csv, start, start.AddDays(1));
    Check(part.Days.Count == 2 && part.Days[start].Close.Sales == 885223 && part.Days[start].Cce == 6115,
        "Чтение CSV и обе границы периода");
    part.Days[start].Close.Sales = 0;
    Check(Storage.Merge(journal, part, start, start, false).Days[start].Close.Sales == 885223, "Пропуск совпадений");
    Check(Storage.Merge(journal, part, start, start, true).Days[start].Close.Sales == 0, "Замена совпадений");
    File.AppendAllText(csv, File.ReadLines(csv).Skip(1).First() + Environment.NewLine);
    Reject(() => Storage.Import(csv, start, start), "Дубликаты CSV");
    File.WriteAllText(file, "{}");
    Reject(() => Storage.Read(file), "Чужой JSON");
}
finally
{
    File.Delete(file); File.Delete(file + ".bak"); File.Delete(csv); Directory.Delete(folder);
}
var legacy = new Month { Targets = new decimal?[10], Actuals = new decimal?[10] };
legacy.Targets[9] = 9050;
legacy.Actuals[9] = 9100;
Storage.ValidateMonth(start, legacy);
Check(legacy.Targets[7] == 9050 && legacy.Actuals[7] == 9100, "Средний чек перенесён из прежнего формата");
var example = Path.Combine(AppContext.BaseDirectory, "../../../../Examples/Example.csv");
var sample = Storage.Import(example, new(2026, 12, 17), new(2026, 12, 23));
Check(sample.Days.Count == 7 && sample.Days.Values.All(d => d.Hours.All(h => h.Sales.HasValue)), "В примере 35 заполненных отчётов");
Check(Storage.Import(example, new(2026, 12, 21), new(2026, 12, 22)).Days.Count == 2, "Импорт двух дней из примера");
var last = new DateOnly(2026, 12, 23);
var first = last.AddDays(-6);
var local = new Journal { Days = new(sample.Days) };
var merged = Storage.Merge(local, sample, first, last, false);
Check(Storage.FillTargets(merged, sample) == 8 && merged.Plan(last).Targets[0] == 32500000, "Добавление планов при пропуске совпадений");
merged.Plan(last).Targets[0] = 100;
Check(Storage.FillTargets(merged, sample) == 0 && merged.Plan(last).Targets[0] == 100, "Свой план не меняется");
Check(Reports.Monthly(sample, last).Sales == 6834247 && Reports.Monthly(sample, first).Sales == 773568, "Даты сводки примера");
Check(Reports.Indicator(sample, first, last, 4, Metric.Sbp).Plan == 27, "План СБП");
Check(Reports.Indicator(sample, first, last, 4, Metric.AverageCheck).Fact == Reports.Period(sample, first, last, 4).Check, "Средний чек за период");
Check(Reports.Indicator(sample, first, last, 4, Metric.Returns).Fact == Reports.Period(sample, first, last, 4).Returns, "Сумма возвратов");
Console.WriteLine($"Проверок пройдено: {tests}");
