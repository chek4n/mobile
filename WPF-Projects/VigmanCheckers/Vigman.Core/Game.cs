namespace Vigman.Core;

public class Game
{
    private readonly Piece?[,] board = new Piece?[8, 8];
    private readonly List<Move> history = new();
    private readonly List<Square> taken = new();
    private readonly Result[] results = new Result[2];
    private readonly int[] quietKings = new int[2];
    private string path = "";
    private bool mustTake;
    private List<Step> before = new();

    public Side Player { get; private set; } = Side.White;
    public int MoveNumber { get; private set; } = 1;
    public Square? ContinuingFrom { get; private set; }
    public IReadOnlyList<Move> History => history;
    public bool Finished => results[0] != Result.Playing && results[1] != Result.Playing;
    public Result Outcome(bool dark) => results[dark ? 1 : 0];
    public Piece? At(Square s) => s.Valid ? board[s.Row, s.Col] : null;
    public bool IsTaken(Square s) => taken.Contains(s);

    public Game()
    {
        foreach (Square s in Squares())
        {
            if (s.Row < 3) board[s.Row, s.Col] = new Piece(Side.Black);
            if (s.Row > 4) board[s.Row, s.Col] = new Piece(Side.White);
        }
    }

    public static IEnumerable<Square> Squares()
    {
        for (int row = 0; row < 8; row++)
            for (int col = 0; col < 8; col++)
                yield return new Square(row, col);
    }

    // Все четыре диагонали. Дамка может пройти несколько пустых клеток.
    private IEnumerable<Step> StepsFrom(Square from)
    {
        Piece piece = At(from)!;
        int forward = piece.Color == Side.White ? -1 : 1;
        foreach (int dr in new[] { -1, 1 })
        foreach (int dc in new[] { -1, 1 })
        {
            Square next = from.Offset(dr, dc);
            while (next.Valid && At(next) == null)
            {
                if (piece.King || dr == forward) yield return new Step(from, next);
                if (!piece.King) break;
                next = next.Offset(dr, dc);
            }

            // Простая шашка тоже бьёт назад. Уже побитые фигуры пока перекрывают путь.
            Piece? target = At(next);
            if (target == null || target.Color == piece.Color || taken.Contains(next)) continue;
            Square landing = next.Offset(dr, dc);
            while (landing.Valid && At(landing) == null)
            {
                yield return new Step(from, landing, next);
                if (!piece.King) break;
                landing = landing.Offset(dr, dc);
            }
        }
    }

    private IEnumerable<Step> AllSteps()
    {
        foreach (Square s in Squares())
            if (At(s)?.Color == Player && Outcome(s.Dark) == Result.Playing)
                foreach (Step step in StepsFrom(s)) yield return step;
    }

    public List<Step> LegalSteps()
    {
        if (ContinuingFrom is Square from)
            return StepsFrom(from).Where(step => step.Victim != null).ToList();
        return AllSteps().Where(step => !mustTake || step.Victim != null).ToList();
    }

    public bool Play(Square from, Square to)
    {
        List<Step> options = LegalSteps();
        Step? step = options.Find(s => s.From == from && s.To == to);
        if (step == null) return false;

        Piece piece = At(from)!;
        bool quietKing = piece.King && step.Victim == null;
        if (ContinuingFrom == null)
        {
            before = options;
            path = from.ToString();
        }
        path += (step.Victim == null ? "-" : ":") + to;
        board[from.Row, from.Col] = null;
        if (to.Row == (Player == Side.White ? 0 : 7)) piece = new Piece(Player, true);
        board[to.Row, to.Col] = piece;

        if (step.Victim is Square victim)
        {
            taken.Add(victim);
            if (StepsFrom(to).Any(s => s.Victim != null))
            {
                ContinuingFrom = to;
                return true; // Серия ещё идёт, ход не потрачен.
            }
        }

        foreach (Square s in taken) board[s.Row, s.Col] = null;
        taken.Clear();
        ContinuingFrom = null;
        history.Add(new Move(Player, from.Dark, path));
        FinishMove(from.Dark, quietKing);
        return true;
    }

    private void FinishMove(bool dark, bool quietKing)
    {
        int index = dark ? 1 : 0;
        Side opponent = Player == Side.White ? Side.Black : Side.White;
        quietKings[index] = quietKing ? quietKings[index] + 1 : 0;
        if (!Squares().Any(s => s.Dark == dark && At(s)?.Color == opponent))
            results[index] = Player == Side.White ? Result.WhiteWon : Result.BlackWon;
        else if (quietKings[index] >= 30)
            results[index] = Result.Draw;

        if (MoveNumber == 1 && AllSteps().Any())
        {
            MoveNumber = 2;
            // Первым ходом создали новое нападение — вторым нужно бить.
            mustTake = AllSteps().Any(s => s.Victim != null && !before.Contains(s));
            return;
        }

        Player = opponent;
        MoveNumber = 1;
        mustTake = false;
        // При передаче очереди проверяем запирание отдельно на каждом цвете.
        foreach (bool field in new[] { false, true })
            if (Outcome(field) == Result.Playing && !AllSteps().Any(s => s.From.Dark == field))
                results[field ? 1 : 0] = Player == Side.White ? Result.BlackWon : Result.WhiteWon;
    }
}
