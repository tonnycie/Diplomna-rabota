using Microsoft.EntityFrameworkCore;
using Pero.Domain.Shipping;

namespace Pero.Infrastructure.Persistence.Seed;

/// <summary>
/// Методите на доставка, начините на плащане и демо офисите (Етап 11).
///
/// Методите и плащанията се засяват само в ПРАЗНА таблица (Р249): нова база
/// тръгва с трите метода и трите плащания, а изтрит метод остава изтрит.
/// Сеедът по код, какъвто беше, връщаше всеки изтрит вграден метод при
/// следващото пускане, а след преименуван `locker` добавяше втори. Съществуващ
/// ред никога не се пипа: търговец, сменил цената на „до адрес“, не я получава
/// обратно. Офисите влизат само в Development — те са демо данни (Р107), а в
/// продукция остават празни: офисът се избира от картата на куриера (Р314), а
/// таблицата е резервният списък, когато картата не отговаря.
/// </summary>
public static class ShippingSeeder
{
    public static async Task SeedAsync(
        PeroDbContext context,
        bool includeDemoOffices,
        CancellationToken cancellationToken = default)
    {
        await MetodiAsync(context, cancellationToken);
        await PlashtaniyaAsync(context, cancellationToken);

        if (includeDemoOffices)
        {
            await OfisiAsync(context, cancellationToken);
        }
    }

    private static async Task MetodiAsync(PeroDbContext context, CancellationToken cancellationToken)
    {
        if (await context.ShippingMethods.AnyAsync(cancellationToken))
        {
            return;
        }

        // Трите метода от checkout макета, с неговите цени и срокове.
        // „До офис“ е пръв и е подразбирането: най-евтин, а офисът се избира от
        // картата на куриера (Р314). Автоматът е за двата куриера (Р317) — затова
        // без превозвач: куриерът се избира от клиента, не от метода.
        var metodi = new List<ShippingMethod>
        {
            new()
            {
                Code = ShippingCodes.DoOfis,
                Name = "До офис на Еконт или Спиди",
                Description = "избираш го от картата на куриера",
                Price = 1.99m,
                LeadTimeDaysMin = 1,
                LeadTimeDaysMax = 1,
                RequiresOffice = true,
                SortOrder = 0,
            },
            new()
            {
                Code = ShippingCodes.DoAdres,
                Name = "До адрес",
                Description = "куриерът звъни преди доставката",
                Price = 2.50m,
                LeadTimeDaysMin = 1,
                LeadTimeDaysMax = 2,
                RequiresOffice = false,
                SortOrder = 1,
            },
            new()
            {
                Code = ShippingCodes.DoAvtomat,
                Name = "До автомат на Еконт или Спиди",
                Description = "24/7, без чакане на опашка",
                Price = 1.49m,
                LeadTimeDaysMin = 1,
                LeadTimeDaysMax = 1,
                RequiresOffice = true,
                SortOrder = 2,
            },
        };

        context.ShippingMethods.AddRange(metodi);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task PlashtaniyaAsync(
        PeroDbContext context,
        CancellationToken cancellationToken)
    {
        if (await context.PaymentMethods.AnyAsync(cancellationToken))
        {
            return;
        }

        var plashtaniya = new List<PaymentMethod>
        {
            new()
            {
                Code = PaymentCodes.NalozhenPlatezh,
                Name = "Наложен платеж",
                // Макетът обещава „без такси след този екран“ (Р119) — и
                // текстът го казва, за да не се чуди клиентът дали има.
                Description = "Плащаш при получаване, без надценка.",
                Surcharge = 0m,
                SortOrder = 0,
            },
            new()
            {
                Code = PaymentCodes.BankovPrevod,
                Name = "Банков превод",
                // Р118: поръчката се приема веднага, но тръгва след
                // постъпване — и това се казва ПРЕДИ натискането.
                Description = "Данните за превод идват с писмото. "
                    + "Поръчката тръгва след постъпване на сумата.",
                Surcharge = 0m,
                SortOrder = 1,
            },
            new()
            {
                Code = PaymentCodes.Karta,
                Name = "Карта онлайн",
                Description = "Плащането минава по защитена връзка.",
                Surcharge = 0m,
                SortOrder = 2,
            },
        };

        context.PaymentMethods.AddRange(plashtaniya);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task OfisiAsync(PeroDbContext context, CancellationToken cancellationToken)
    {
        if (await context.CourierOffices.AnyAsync(cancellationToken))
        {
            return;
        }

        // Демо офиси за резервния списък (Р314) в трите най-големи града,
        // включително двата от макета („Еконт „Руски““ и „Спиди „Капана““ в
        // Пловдив). Работното време е
        // РАЗЛИЧНО за всеки — то е истинската причина за избора и еднакви
        // часове биха направили екрана безсмислен.
        var ofisi = new List<CourierOffice>
        {
            Ofis("Еконт", "e-sof-1", "Еконт „Витоша“", "София", "бул. Витоша 102", "08:30–18:30, събота до 13:00", false, 42.6836, 23.3186),
            Ofis("Еконт", "e-sof-2", "Еконт „Младост“", "София", "бул. Александър Малинов 51", "09:00–19:00", false, 42.6471, 23.3745),
            Ofis("Спиди", "s-sof-1", "Спиди „Лозенец“", "София", "ул. Кръстьо Сарафов 24", "08:30–19:00, събота до 14:00", false, 42.6761, 23.3185),
            Ofis("Еконт", "e-sof-a1", "Автомат Еконт · Mall of Sofia", "София", "бул. Александър Стамболийски 101", "24/7", true, 42.6996, 23.3121),

            Ofis("Еконт", "e-plo-1", "Еконт „Руски“", "Пловдив", "бул. Руски 15", "08:30–18:30, събота до 13:00", false, 42.1467, 24.7453),
            Ofis("Спиди", "s-plo-1", "Спиди „Капана“", "Пловдив", "ул. Райко Даскалов 3", "09:00–19:00", false, 42.1507, 24.7497),
            Ofis("Еконт", "e-plo-a1", "Автомат Еконт · Mall Plovdiv", "Пловдив", "бул. България 55", "24/7", true, 42.1621, 24.7300),

            Ofis("Еконт", "e-var-1", "Еконт „Чаталджа“", "Варна", "ул. Чаталджа 20", "08:30–18:00, събота до 13:00", false, 43.2141, 27.9147),
            Ofis("Спиди", "s-var-1", "Спиди „Център“", "Варна", "бул. Владислав Варненчик 5", "09:00–18:30", false, 43.2056, 27.9152),
            Ofis("Еконт", "e-bur-1", "Еконт „Славейков“", "Бургас", "ж.к. Славейков, бл. 55", "08:30–18:00", false, 42.5340, 27.4626),
        };

        context.CourierOffices.AddRange(ofisi);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static CourierOffice Ofis(
        string prevozvach,
        string vanshenId,
        string ime,
        string grad,
        string adres,
        string rabotnoVreme,
        bool avtomat,
        double shirina,
        double dalzhina) =>
        new()
        {
            Carrier = prevozvach,
            ExternalId = vanshenId,
            Name = ime,
            City = grad,
            Address = adres,
            OpeningHours = rabotnoVreme,
            IsAutomat = avtomat,
            Latitude = shirina,
            Longitude = dalzhina,
        };
}
