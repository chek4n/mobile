using Vigman.Core;

int passed = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    Console.WriteLine("OK  " + description);
    passed++;
}

Game game = new Game();
Check(Game.Squares().Count(s => game.At(s)?.Color == Side.White) == 24, "24 белые шашки");
Check(Game.Squares().Count(s => game.At(s)?.Color == Side.Black) == 24, "24 чёрные шашки");
Check(game.LegalSteps().Count == 14, "14 начальных ходов");
Check(!game.Play(new Square(5, 2), new Square(4, 2)), "Нельзя ходить прямо");
Check(!game.Play(new Square(2, 1), new Square(3, 0)), "Нельзя ходить за соперника");
game = Replay.At(new[] { "c3-d4" });
Check(game.Player == Side.White && game.MoveNumber == 2, "После первого хода цвет не изменился");
game = Replay.At(new[] { "c3-d4", "d4-e5" });
Check(game.Player == Side.Black && game.MoveNumber == 1, "Два хода одной шашкой");
game = Replay.At(new[] { "c3-d4", "g3-h4" });
Check(game.History.All(m => m.Dark), "Две разные шашки одной партии");

string demo = Path.Combine(AppContext.BaseDirectory, "../../../../Demo.txt");
string[] lines = File.ReadAllLines(demo);
game = Replay.At(lines.Take(2));
Check(game.History[0].Dark != game.History[1].Dark, "По одному ходу в каждой партии");
game = Replay.At(lines.Take(3));
Check(game.LegalSteps().Count > 0 && game.LegalSteps().All(s => s.Victim != null), "Второй ход с обязательным боем");
game = Replay.At(lines);
Check(game.History.Select(m => m.Text).SequenceEqual(lines), "Загрузка демонстрационной записи");
foreach (string bad in new[] { "a1-a8", "a3:b4", "c3-d4-e5", "мусор" })
{
    bool rejected = false;
    try { Replay.At(new[] { bad }); }
    catch (InvalidDataException) { rejected = true; }
    Check(rejected, "Отклонена неверная строка " + bad);
}

// Доигрываем матч случайными допустимыми ходами, затем проверяем его повтор.
Random random = new Random(43);
game = new Game();
bool chain = false, king = false, separate = false;
while (!game.Finished && game.History.Count < 1500)
{
    var options = game.LegalSteps();
    Step step = options[random.Next(options.Count)];
    int count = game.History.Count;
    if (!game.Play(step.From, step.To)) throw new Exception("Допустимый ход отклонён");
    if (game.ContinuingFrom != null)
    {
        chain = true;
        if (count != game.History.Count || game.LegalSteps().Any(s => s.From != step.To || s.Victim == null))
            throw new Exception("Нарушена серия взятий");
    }
    if (game.At(step.To)!.King) king = true;
    if (!game.Finished && game.Outcome(true) != game.Outcome(false)) separate = true;
}
Check(chain, "Серия прыжков считается одним ходом");
Check(king, "Шашка стала дамкой");
Check(separate, "Партии заканчиваются независимо");
Check(game.Finished && game.LegalSteps().Count == 0, "После конца матча ходить нельзя");
string file = Path.GetTempFileName();
Replay.Save(file, game);
Game replay = Replay.At(File.ReadLines(file));
File.Delete(file);
Check(replay.Outcome(true) == game.Outcome(true) && replay.Outcome(false) == game.Outcome(false),
    "Результаты обеих партий сохранились в файле");
Check(Game.Squares().All(s => game.At(s) == replay.At(s)) && game.History.SequenceEqual(replay.History),
    "Доска и история после повтора совпадают с оригиналом");
Console.WriteLine($"Проверок пройдено: {passed}");
