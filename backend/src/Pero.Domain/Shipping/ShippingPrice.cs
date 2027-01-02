namespace Pero.Domain.Shipping;

/// <summary>
/// Цената на един метод на доставка при дадена сума в количката.
///
/// <paramref name="Bezplatna"/> казва ЗАЩО цената е нула: метод, който винаги
/// е безплатен, и метод, който е станал безплатен заради прага, се изписват
/// различно („Безплатна“ срещу зачертана цена и „Безплатна“, както в макета).
/// </summary>
public readonly record struct ShippingPriceFacts(
    decimal Cena,
    decimal PalnaCena,
    bool Bezplatna,
    bool BezplatnaZaradiPraga,
    decimal Nadbavka = 0m);

/// <summary>
/// Колко струва доставката.
///
/// Правилото има две нива: своят праг на метода бие общия праг на магазина.
/// Метод със свой праг от 100 € не става безплатен на 50 €, дори магазинът да
/// обещава безплатна доставка над 50 € — защото обещанието на магазина е
/// за ОБИЧАЙНАТА доставка, а не за куриер до врата в събота.
///
/// Празен свой праг значи „ползвай общия“. Нула като свой праг значи „винаги
/// безплатна“ — и двете са различни от „няма праг“, затова полето е nullable.
/// </summary>
public static class ShippingPrice
{
    public static ShippingPriceFacts Smetni(
        decimal palnaCena,
        decimal? svoyPrag,
        decimal obshtPrag,
        decimal sumaVKolichkata,
        decimal nadbavka = 0m)
    {
        // Метод с цена нула остава нула и с клас (Р320): магазинът е обещал
        // безплатна доставка, а надбавката е надбавка към цена, не цена.
        if (palnaCena <= 0m)
        {
            return new ShippingPriceFacts(0m, 0m, Bezplatna: true, BezplatnaZaradiPraga: false);
        }

        // Пълната цена е методът плюс надбавката на класа (Р318, Р319). Тя е и
        // зачертаното число при безплатна доставка — иначе „спестено“ лъже.
        var dobavka = Math.Max(0m, nadbavka);
        palnaCena += dobavka;

        // Нулата значи РАЗЛИЧНИ неща на двете места, и това е нарочно:
        //
        // СВОЙ праг нула е изричен избор на търговеца — „безплатна от нула
        // нагоре“, тоест винаги. Той е попълнил полето.
        //
        // ОБЩ праг нула значи „няма праг“ и изключва лентата в количката
        // (Р101): настройката може да е изтрита или занулена по погрешка, а
        // изтрита настройка не бива да направи доставката безплатна мълчаливо.
        //
        // Затова проверката за „няма праг“ важи само когато прагът идва от
        // общия. Разликата е видима в типа: `svoyPrag` е nullable именно за
        // да се различи „не съм задал“ от „задал съм нула“.
        if (svoyPrag is null && obshtPrag <= 0m)
        {
            return new ShippingPriceFacts(
                palnaCena,
                palnaCena,
                Bezplatna: false,
                BezplatnaZaradiPraga: false,
                dobavka);
        }

        var prag = svoyPrag ?? obshtPrag;

        // Сума ТОЧНО на прага е достигнат праг: при `>` вместо `>=` поръчка за
        // точно 50,00 € плаща доставка. Безплатната доставка е безплатна
        // докрай (Р320): при достигнат праг надбавка няма.
        return sumaVKolichkata >= prag
            ? new ShippingPriceFacts(0m, palnaCena, Bezplatna: true, BezplatnaZaradiPraga: true)
            : new ShippingPriceFacts(
                palnaCena,
                palnaCena,
                Bezplatna: false,
                BezplatnaZaradiPraga: false,
                dobavka);
    }
}
