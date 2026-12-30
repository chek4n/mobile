using Sales.Core;

namespace Sales.MobileStub;

public class MobileScreen
{
    public Journal Data { get; } = new();
    public void ShowDay(DateOnly date) => throw new NotImplementedException("Заглушка экрана дня");
}
