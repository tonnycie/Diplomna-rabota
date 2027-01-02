using Pero.Domain.Shipping;

namespace Pero.Domain.Orders;

/// <param name="Pole">Кое поле е виновно; празно за грешка извън поле.</param>
/// <param name="Kod">Машинен код.</param>
/// <param name="Prichina">Какво да направи човекът, на български.</param>
public readonly record struct CheckoutIssue(string Pole, string Kod, string Prichina);

/// <summary>Какво е подал клиентът на екрана.</summary>
public readonly record struct CheckoutFacts(
    string Email,
    string Telefon,
    string Ime,
    string ShippingCode,
    string PaymentCode,
    Guid? OfficeId,
    string Grad,
    string Ulica,
    bool IskaFaktura,
    string Firma,
    string Eik,
    bool PrietiUsloviya,
    bool OfisOtKartata = false);

/// <summary>
/// Какво е задължително и кога.
///
/// Чиста функция и ЕДИН източник за двата слоя: екранът рисува същите
/// съобщения, които сървърът връща. Два преписа се разминават при първото
/// ново поле — и тогава екранът пуска заявка, която сървърът отказва, без
/// клиентът да разбира защо.
///
/// Липсите се ИЗБРОЯВАТ, както при публикуването на продукт (Р42): отказ
/// „има грешки“ праща човека да ги търси сам.
///
/// **Тук живее дългът от Етап 11** — `checkout.office_required`. Тогава
/// нямаше заявка, която да ПРИЕМА избор на метод: `/api/checkout/options`
/// само четеше. Отказът няма къде да се случи, докато няма поръчка.
/// </summary>
public static class CheckoutValidation
{
    /// <summary>Девет цифри след нулата — българският мобилен номер.</summary>
    public const int CifriVTelefon = 10;

    public static IReadOnlyList<CheckoutIssue> Proveri(
        CheckoutFacts danni,
        bool metodatIskaOfis)
    {
        var lipsi = new List<CheckoutIssue>();

        // --- Контакт --------------------------------------------------------

        if (string.IsNullOrWhiteSpace(danni.Email))
        {
            Dobavi(lipsi, "email", "checkout.email_required",
                "Имейлът е задължителен — там отиват потвърждението и номерът за проследяване.");
        }
        else if (!LichiNaImeyl(danni.Email))
        {
            // Проверката е нарочно ГРУБА: истинският тест за имейл е писмото,
            // което стига. Строг регулярен израз отхвърля валидни адреси и
            // печели нищо — сървърът пак трябва да прати писмото.
            Dobavi(lipsi, "email", "checkout.email_invalid",
                "Провери адреса — там отива потвърждението.");
        }

        var cifri = danni.Telefon?.Count(char.IsDigit) ?? 0;

        if (string.IsNullOrWhiteSpace(danni.Telefon))
        {
            Dobavi(lipsi, "phone", "checkout.phone_required",
                "Телефонът е задължителен — куриерът се обажда преди доставка.");
        }
        else if (cifri < CifriVTelefon)
        {
            Dobavi(lipsi, "phone", "checkout.phone_invalid",
                "Телефонът е непълен — трябват девет цифри след нулата.");
        }

        // --- Доставка -------------------------------------------------------

        if (string.IsNullOrWhiteSpace(danni.Ime))
        {
            // ЕДНО поле, не две (решение 6 на макета): куриерската разписка
            // изписва името слято, а две полета удвояват работата, без да
            // добавят данни.
            Dobavi(lipsi, "name", "checkout.name_required", "Името е задължително.");
        }

        if (string.IsNullOrWhiteSpace(danni.ShippingCode))
        {
            Dobavi(lipsi, "shipping", "checkout.shipping_required",
                "Избери начин на доставка.");
        }

        if (metodatIskaOfis)
        {
            // Офисът е избран или от списъка (ид), или от картата на куриера
            // (стойности, Р316) — и двете са избор.
            if (danni.OfficeId is null && !danni.OfisOtKartata)
            {
                Dobavi(lipsi, "office", "checkout.office_required",
                    "Избери офис или автомат.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(danni.ShippingCode))
        {
            // Метод, който НЕ иска офис, иска адрес. Градът без улица е
            // безполезен за куриера, а улицата без град — още повече.
            if (string.IsNullOrWhiteSpace(danni.Grad))
            {
                Dobavi(lipsi, "city", "checkout.address_required", "Градът е задължителен.");
            }

            if (string.IsNullOrWhiteSpace(danni.Ulica))
            {
                Dobavi(lipsi, "street", "checkout.address_required",
                    "Улицата, номерът и етажът са задължителни.");
            }
        }

        // --- Плащане --------------------------------------------------------

        if (string.IsNullOrWhiteSpace(danni.PaymentCode))
        {
            Dobavi(lipsi, "payment", "checkout.payment_required",
                "Избери начин на плащане.");
        }
        else if (!string.IsNullOrWhiteSpace(danni.ShippingCode)
            && !PaymentCompatibility.Varvi(danni.PaymentCode, danni.ShippingCode))
        {
            // `Prichina` връща null, когато двойката Е съвместима — тоест
            // никога тук. Подразбирането пази договора на полето „причина“:
            // отказ без причина праща клиента да сменя метода напосоки.
            Dobavi(lipsi, "payment", "checkout.incompatible_payment",
                PaymentCompatibility.Prichina(danni.PaymentCode, danni.ShippingCode)
                    ?? "Този начин на плащане не върви с избраната доставка.");
        }

        // --- Фактура --------------------------------------------------------

        if (danni.IskaFaktura)
        {
            // Отметката е отворена САМО ако човекът я е отворил, значи
            // празните полета под нея са пропуск, не подразбиране.
            if (string.IsNullOrWhiteSpace(danni.Firma))
            {
                Dobavi(lipsi, "company", "checkout.company_required",
                    "Името на фирмата е задължително за фактура.");
            }

            if (string.IsNullOrWhiteSpace(danni.Eik))
            {
                Dobavi(lipsi, "vatNumber", "checkout.vat_number_required",
                    "ЕИК или ДДС номерът е задължителен за фактура.");
            }
        }

        // --- Съгласие -------------------------------------------------------

        if (!danni.PrietiUsloviya)
        {
            // Отметката НЕ е маркирана предварително (решение 17 на макета) и
            // затова липсата ѝ е нормален случай, не изключение.
            Dobavi(lipsi, "terms", "checkout.terms_required",
                "Приеми общите условия и политиката за поверителност.");
        }

        return lipsi;
    }

    /// <summary>
    /// Груба проверка: има ли маймунско „а“ с нещо от двете му страни и точка
    /// след него. Повече от това не казва нищо — валидността на адреса се
    /// доказва от пристигналото писмо.
    /// </summary>
    public static bool LichiNaImeyl(string stoynost)
    {
        var podryazan = stoynost.Trim();
        var kyde = podryazan.IndexOf('@');

        if (kyde <= 0 || kyde == podryazan.Length - 1)
        {
            return false;
        }

        var sled = podryazan[(kyde + 1)..];

        return !sled.Contains('@')
            && sled.Contains('.')
            && !sled.StartsWith('.')
            && !sled.EndsWith('.');
    }

    private static void Dobavi(List<CheckoutIssue> kam, string pole, string kod, string prichina) =>
        kam.Add(new CheckoutIssue(pole, kod, prichina));
}
