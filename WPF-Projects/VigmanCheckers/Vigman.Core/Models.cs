namespace Vigman.Core;

public enum Side { White, Black }
public enum Result { Playing, WhiteWon, BlackWon, Draw }

// Строка 0 находится сверху. Например, (5, 2) — это c3.
public readonly record struct Square(int Row, int Col)
{
    public bool Valid => Row >= 0 && Row < 8 && Col >= 0 && Col < 8;
    public bool Dark => (Row + Col) % 2 == 1;
    public Square Offset(int dr, int dc) => new Square(Row + dr, Col + dc);
    public override string ToString() => $"{(char)('a' + Col)}{8 - Row}";
}

public record Piece(Side Color, bool King = false);
public record Step(Square From, Square To, Square? Victim = null);
public record Move(Side Player, bool Dark, string Text);
