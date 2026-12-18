namespace Pero.Domain.Customers;

/// <summary>
/// Фактите за един адрес, от които зависи за какво става той. Записани като
/// факти, а не като проверка върху ентитито, за да са покрити с единични
/// тестове без база.
/// </summary>
public readonly record struct AddressFacts(
    bool HasRecipient,
    bool HasPhone,
    bool HasCountry,
    bool HasCity,
    bool HasPostalCode,
    bool HasLine1,
    bool IsCompany,
    bool HasCompanyName,
    bool HasRegistrationNumber,
    bool HasResponsiblePerson);

/// <summary>
/// Пълнотата на адреса — две различни пълноти, не една.
///
/// **Доставката** иска получател, телефон, държава, град, пощенски код и
/// първи ред: това е каквото куриерът носи в товарителницата.
///
/// **Фактурирането** иска същото плюс данните на лицето, когато то е
/// юридическо: фирма, ЕИК и материално отговорно лице. ДДС номерът НЕ е сред
/// тях — не всяка фирма е регистрирана по ДДС, а поле, което иска нещо
/// несъществуващо, спира поръчката на правилно попълнен адрес.
///
/// Разделянето е нужно, защото клиент с непълни фирмени данни пак може да
/// получи пратката: единна проверка „адресът е валиден“ би му отказала
/// доставката заради липсващ ЕИК.
/// </summary>
public static class AddressRules
{
    /// <summary>
    /// Готов ли е адресът за доставка. Пощенският код е задължителен: куриерът
    /// сортира по него, а адрес без код се връчва с ден закъснение.
    /// </summary>
    public static bool ZaDostavka(AddressFacts fakti) =>
        fakti.HasRecipient
        && fakti.HasPhone
        && fakti.HasCountry
        && fakti.HasCity
        && fakti.HasPostalCode
        && fakti.HasLine1;

    /// <summary>
    /// Готов ли е адресът за фактуриране. Физическото лице иска същото като
    /// доставката; юридическото — и фирмените данни.
    /// </summary>
    public static bool ZaFakturirane(AddressFacts fakti)
    {
        if (!ZaDostavka(fakti))
        {
            return false;
        }

        return !fakti.IsCompany
            || (fakti.HasCompanyName && fakti.HasRegistrationNumber && fakti.HasResponsiblePerson);
    }

    /// <summary>
    /// Кое липсва за фактуриране — в реда, в който стоят полетата във формата.
    /// Изброяване, не „невалиден адрес“: същото правило като при публикуването
    /// на продукт (Р42), по същата причина — човекът трябва да знае какво да
    /// допише, а не че нещо не е наред.
    /// </summary>
    public static IReadOnlyList<string> LipsvashtiZaFakturirane(AddressFacts fakti)
    {
        var lipsi = new List<string>();

        if (!fakti.HasRecipient) { lipsi.Add(nameof(AddressFacts.HasRecipient)); }
        if (!fakti.HasPhone) { lipsi.Add(nameof(AddressFacts.HasPhone)); }
        if (!fakti.HasCountry) { lipsi.Add(nameof(AddressFacts.HasCountry)); }
        if (!fakti.HasCity) { lipsi.Add(nameof(AddressFacts.HasCity)); }
        if (!fakti.HasPostalCode) { lipsi.Add(nameof(AddressFacts.HasPostalCode)); }
        if (!fakti.HasLine1) { lipsi.Add(nameof(AddressFacts.HasLine1)); }

        if (fakti.IsCompany)
        {
            if (!fakti.HasCompanyName) { lipsi.Add(nameof(AddressFacts.HasCompanyName)); }
            if (!fakti.HasRegistrationNumber) { lipsi.Add(nameof(AddressFacts.HasRegistrationNumber)); }
            if (!fakti.HasResponsiblePerson) { lipsi.Add(nameof(AddressFacts.HasResponsiblePerson)); }
        }

        return lipsi;
    }
}
