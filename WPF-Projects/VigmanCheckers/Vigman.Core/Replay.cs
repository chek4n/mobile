namespace Vigman.Core;

// Одна строка — один законченный ход, включая все прыжки при взятии.
public static class Replay
{
    public static void Save(string file, Game game)
    {
        if (game.ContinuingFrom != null) throw new InvalidOperationException("Сначала завершите взятие.");
        string temp = file + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllLines(temp, game.History.Select(move => move.Text));
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static Game At(IEnumerable<string> lines)
    {
        Game game = new Game();
        int number = 0;
        foreach (string line in lines)
        {
            number++;
            if (line.Length < 5 || line.Length > 38 || line.Length % 3 != 2)
                throw BadMove(number);

            Square from = ReadSquare(line, 0);
            for (int i = 3; i < line.Length; i += 3)
            {
                Square to = ReadSquare(line, i);
                if (game.History.Count != number - 1 || !game.Play(from, to))
                    throw BadMove(number);
                from = to;
            }
            if (game.History.Count != number || game.History.Last().Text != line)
                throw BadMove(number);
        }
        return game;
    }

    private static Square ReadSquare(string text, int i) => new Square('8' - text[i + 1], text[i] - 'a');
    private static InvalidDataException BadMove(int n) => new($"Ошибка в записи хода № {n}.");
}
