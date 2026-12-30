using Vigman.Core;

namespace Vigman.MobileStub;

// Точка подключения мобильного экрана. Логика ходов уже есть в Core.
public class MobileGame
{
    public Game Current { get; } = new Game();
    public void ShowBoard() => throw new NotImplementedException("Мобильный экран пока не реализован.");
}
