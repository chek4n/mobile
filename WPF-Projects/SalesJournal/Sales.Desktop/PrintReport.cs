using System.Windows;
using Sales.Core;
using static Sales.Core.Numbers;

namespace Sales.Desktop;

public partial class MainWindow
{
    private void FillMonth(object s, RoutedEventArgs e) => Run(() =>
    {
        if (!Save(true)) return;
        var plan = Planning.Suggest(journal, date);
        if (plan.Remaining <= 0) { Info("Закрытия и введённые планы уже покрывают месячный план."); return; }
        if (plan.Days.Count == 0) { Info("До конца месяца нет свободных дней для распределения."); return; }
        if (!Confirm($"С {date:dd.MM} до конца месяца можно заполнить дней — {plan.Days.Count}.\n" +
            $"Остаток после закрытий и занятых планов — {F(plan.Remaining)} ₽. Это примерно {F(plan.Days[0].Total)} ₽ в день.\n\n" +
            "Распределить поровну, включая выходные? Дни с любыми часовыми показателями останутся без изменений.")) return;
        ReplaceJournal(Planning.Apply(journal, plan));
        Info($"Заполнено дней — {plan.Days.Count}. Копия прежнего журнала находится в папке данных.");
    });

}
