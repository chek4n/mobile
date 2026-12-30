using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Vigman.Core;

namespace Vigman.Desktop;

public partial class MainWindow : Window
{
    private Game live = new Game();
    private Square? selected;
    private int frame = -1; // -1 — игра, 0 — начало записи, дальше номер хода.
    private int savedCount;
    private bool updating;
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VigmanCheckers", "Matches");

    public MainWindow()
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        CreateBoard();
        Closing += (_, e) => e.Cancel = !CanClose();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Left && e.Key != Key.Right) return;
            e.Handled = true;
            if (e.Key == Key.Left && Prev.IsEnabled) Navigate(Prev, e);
            if (e.Key == Key.Right && Next.IsEnabled) Navigate(Next, e);
        };
        Refresh();
    }

    private void ClickSquare(Square square)
    {
        if (frame >= 0) return;
        if (selected is Square from && live.Play(from, square))
            selected = live.ContinuingFrom;
        else if (live.ContinuingFrom == null)
            selected = selected != square && live.LegalSteps().Any(s => s.From == square) ? square : null;
        Refresh();
    }

    private void Refresh()
    {
        bool review = frame >= 0;
        Game game = review ? Replay.At(Lines().Take(frame)) : live;
        List<Step> options = review ? new List<Step>() : game.LegalSteps();
        DrawBoard(game, options);
        DarkScore.Text = Score(game, true);
        LightScore.Text = Score(game, false);
        Status.Text = game.Player == Side.White ? "Ход белых" : "Ход чёрных";
        Counter.Text = $"Ход {game.MoveNumber} из 2";
        Hint.ToolTip = null;
        Hint.Text = game.ContinuingFrom != null ? "Продолжите взятие этой же шашкой."
            : selected != null ? "Нажмите на зелёную точку, чтобы сделать ход."
            : options.All(step => step.Victim != null) ? "Обязательное взятие. Выберите шашку в зелёной рамке."
            : game.Outcome(true) != Result.Playing || game.Outcome(false) != Result.Playing ? "Одна партия завершена. Продолжайте вторую."
            : game.MoveNumber == 1 ? "Выберите шашку на светлом или тёмном поле."
            : "Можно пойти в любой из двух партий, даже той же шашкой.";

        if (game.Finished)
        {
            int white = 0, black = 0;
            foreach (bool dark in new[] { false, true })
            {
                if (game.Outcome(dark) == Result.WhiteWon) white++;
                if (game.Outcome(dark) == Result.BlackWon) black++;
            }
            Status.Text = white == black ? "Ничья" : white > black ? "Победа белых" : "Победа чёрных";
            Counter.Text = "Итог";
            Hint.Text = "Обе партии завершены. Можно сохранить запись или просмотреть ходы.";
        }
        if (review)
        {
            Status.Text = "Просмотр";
            Counter.Text = $"{frame} / {live.History.Count}";
            Hint.Text = frame == 0 ? "Начальная позиция. Листайте ходы стрелками ← и →."
                : $"Ход {frame}. {Describe(game.History.Last())}";
        }
        UpdateHistory();
    }

    private static string Score(Game game, bool dark)
    {
        int Count(Side side) => Game.Squares().Count(s => s.Dark == dark && game.At(s)?.Color == side && !game.IsTaken(s));
        return game.Outcome(dark) switch
        {
            Result.WhiteWon => "Победа белых",
            Result.BlackWon => "Победа чёрных",
            Result.Draw => "Ничья",
            _ => $"Белые {Count(Side.White)}, чёрные {Count(Side.Black)}"
        };
    }

    private static string Describe(Move move) =>
        (move.Player == Side.White ? "Белые" : "Чёрные") + "   " + move.Text + (move.Dark ? "   ·   тёмные" : "   ·   светлые");

    private void UpdateHistory()
    {
        int count = live.History.Count;
        updating = true;
        while (History.Items.Count < count)
        {
            int i = History.Items.Count;
            Move move = live.History[i];
            History.Items.Add(new { Number = (i + 1) + ".", SideName = move.Player == Side.White ? "Белые" : "Чёрные", MoveText = move.Text, Field = move.Dark ? "тёмные" : "светлые" });
        }
        History.SelectedIndex = frame > 0 ? frame - 1 : -1;
        if (count > 0) History.ScrollIntoView(History.Items[frame > 0 ? frame - 1 : frame == 0 ? 0 : count - 1]);
        updating = false;

        bool ready = live.ContinuingFrom == null && count > 0;
        History.IsEnabled = SaveButton.IsEnabled = ready;
        Resume.Visibility = frame >= 0 ? Visibility.Visible : Visibility.Collapsed;
        First.IsEnabled = Prev.IsEnabled = ready && frame != 0;
        Next.IsEnabled = Last.IsEnabled = ready && frame >= 0 && frame < count;
        Position.Text = $"{(frame < 0 ? count : frame)} / {count}";
    }

    private void ShowFrame(int index)
    {
        frame = index;
        selected = null;
        Refresh();
    }

    private void SelectMove(object sender, SelectionChangedEventArgs e)
    {
        if (!updating && History.SelectedIndex >= 0) ShowFrame(History.SelectedIndex + 1);
    }

    private void Navigate(object sender, RoutedEventArgs e)
    {
        int current = frame < 0 ? live.History.Count : frame;
        if (sender == First) ShowFrame(0);
        if (sender == Prev) ShowFrame(current - 1);
        if (sender == Next) ShowFrame(current + 1);
        if (sender == Last) ShowFrame(live.History.Count);
    }

    private void ReturnToGame(object sender, RoutedEventArgs e) => ShowFrame(-1);

    private bool CanClose() => (savedCount == live.History.Count && live.ContinuingFrom == null) ||
        MessageBox.Show(this, "Есть несохранённые ходы. Закрыть игру без сохранения?", Title,
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void NewGame(object sender, RoutedEventArgs e)
    {
        if (!CanClose()) return;
        live = new Game();
        savedCount = 0;
        History.Items.Clear();
        ShowFrame(-1);
    }

    private IEnumerable<string> Lines() => live.History.Select(move => move.Text);

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var dialog = new SaveFileDialog { Filter = "Запись игры (*.txt)|*.txt", InitialDirectory = Folder,
                FileName = $"Вигман-{DateTime.Now:yyyyMMdd-HHmmss}.txt", DefaultExt = ".txt" };
            if (dialog.ShowDialog(this) != true) return;
            Replay.Save(dialog.FileName, live);
            savedCount = live.History.Count;
            Hint.Text = "Все ходы сохранены. Наведите сюда курсор, чтобы увидеть путь.";
            Hint.ToolTip = dialog.FileName;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            MessageBox.Show(this, "Не удалось записать файл. Выберите другую папку.\n" + ex.Message, Title);
        }
    }

    private void Open(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Запись игры (*.txt)|*.txt",
            InitialDirectory = Directory.Exists(Folder) ? Folder : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..")) };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length > 1024 * 1024) throw new InvalidDataException("Слишком большой файл.");
            Game loaded = Replay.At(File.ReadLines(dialog.FileName));
            if (loaded.History.Count == 0) throw new InvalidDataException("В файле нет ходов.");
            if (!CanClose()) return;
            live = loaded;
            savedCount = live.History.Count;
            History.Items.Clear();
            ShowFrame(0);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Не удалось открыть партию.\n" + ex.Message, Title);
        }
    }

    private void Rules(object sender, RoutedEventArgs e) => MessageBox.Show(this,
        "На одной доске идут две партии. Шашки всегда остаются на полях своего цвета.\n\n" +
        "Белые начинают снизу. За очередь сделайте два хода в одной партии или по одному в каждой. Можно двигать одну шашку дважды.\n\n" +
        "Дамка отмечена буквой Д. Первый ход свободный. Если он создал новую возможность взятия, вторым ходом нужно бить. Серия взятий одной шашкой считается одним ходом.\n\n" +
        "Простая шашка ходит по диагонали вперёд и бьёт в обе стороны. На последнем ряду становится дамкой и может двигаться дальше по диагонали.\n\n" +
        "Партия проиграна, если не осталось шашек или в начале очереди нет хода на этих полях. После 30 ходов подряд только дамками без взятия — ничья. Побеждает тот, кто выиграл больше партий.",
        "Правила игры");
}
