using System.Windows;
using Sales.Core;

namespace Sales.Desktop;

public partial class App : Application
{
    private Mutex? mutex;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Thread.CurrentThread.CurrentCulture = Numbers.Ru;
        Thread.CurrentThread.CurrentUICulture = Numbers.Ru;
        bool demo = e.Args.Contains("--demo");
        mutex = new Mutex(true, "Local\\SalesJournalWpf" + (demo ? "Demo" : "Work"), out bool first);
        if (!first)
        {
            MessageBox.Show("Этот журнал уже открыт.", "Журнал продаж");
            Shutdown();
            return;
        }
        try { new MainWindow(demo).Show(); }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось открыть журнал. Данные не перезаписаны.\n" + ex.Message +
                "\nПроверьте файлы в %LOCALAPPDATA%\\SalesJournal. Предыдущая версия имеет расширение .bak.", "Журнал продаж");
            Shutdown();
        }
    }
}
