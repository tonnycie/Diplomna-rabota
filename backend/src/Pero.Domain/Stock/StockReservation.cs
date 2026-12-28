using Pero.Domain.Orders;

namespace Pero.Domain.Stock;

/// <summary>
/// Кои поръчки пазят бройки (Р205).
///
/// Поръчката сваля от „за продажба“ веднага, а стоката напуска рафта чак при
/// изпращане. Дотогава бройките са запазени: на рафта са, но не се продават.
///
/// Сборът се взима от движенията на тези поръчки, не от редовете им: поръчка на
/// вариант без следене не е свалила нищо, значи и не е запазила нищо.
/// </summary>
public static class StockReservation
{
    public static readonly string[] Sastoyaniya = [OrderStatus.Nova, OrderStatus.Prieta];
}
