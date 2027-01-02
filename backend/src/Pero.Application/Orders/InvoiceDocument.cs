using System.Globalization;
using System.Net;
using System.Text;
using Pero.Domain.Orders;

namespace Pero.Application.Orders;

/// <param name="Ime">Името на магазина — издателят на документа.</param>
/// <param name="Adres">Адресът му, както е в настройките.</param>
public readonly record struct DostavchikDanni(
    string Ime,
    string Adres,
    string Imeyl,
    string Telefon);

/// <summary>
/// Фактурата като печатаема страница (Етап 13).
///
/// **HTML, не PDF.** Браузърът печата HTML в PDF с едно натискане и го прави
/// по-добре от всяка библиотека, която бихме вкарали: с избран от човека
/// принтер, размер на листа и полета. Библиотека за PDF би добавила тежест,
/// шрифтове с кирилица и свой набор от грешки — за документ, който се отваря
/// веднъж.
///
/// Стиловете са вградени, както в писмата, плюс `@media print`: същата
/// страница трябва да изглежда еднакво на екрана и на листа.
///
/// **Това НЕ е данъчна фактура по смисъла на ЗДДС** — за нея трябват
/// регистрация по ДДС, подписи и дневници. Това е документът, който клиентът
/// иска, за да го сложи в счетоводството си или да си докаже покупката.
/// Надписът го казва на самата страница, за да няма недоразумение.
/// </summary>
public static class InvoiceDocument
{
    /// <summary>
    /// Стиловете са в СВОЙ низ, без вмъкване.
    ///
    /// Причината е техническа и струва половин час, ако се пропусне: в сурово
    /// низче с долар всяка къдрава скоба отваря вмъкване, а CSS е направен от
    /// къдрави скоби. Отделен низ ги оставя да са това, което са — и покрай
    /// това прави самия CSS четим, без удвоени скоби навсякъде.
    ///
    /// Цената е, че цветовете са изписани, а не взети от имена. Тук това е
    /// приемливо: документът е един и се печата, а не се пребоядисва.
    /// </summary>
    private const string Stilove = """
        <style>
              /* Печатът е ЦЕЛТА на тази страница, не страничен случай. */
              @page { size: A4; margin: 18mm; }

              body {
                margin: 0;
                padding: 24px;
                background: #FFFFFF;
                color: #141413;
                font-family: -apple-system, 'Segoe UI', Roboto, Arial, sans-serif;
                font-size: 13px;
                line-height: 1.5;
              }

              .list { max-width: 760px; margin: 0 auto; }

              .pechat {
                margin: 0 0 24px;
                padding: 10px 14px;
                border: 1px solid #C9C2B2;
                border-radius: 4px;
                font-size: 12.5px;
                color: #6E675C;
              }

              .pechat button {
                font: inherit;
                padding: 4px 12px;
                border: 1px solid #141413;
                border-radius: 4px;
                background: #141413;
                color: #FFFFFF;
                cursor: pointer;
              }

              /* Лентата с бутона не влиза на листа: тя е за екрана. */
              @media print {
                .pechat { display: none; }
                body { padding: 0; }
              }

              h1 {
                margin: 0 0 4px;
                font-family: Georgia, 'Times New Roman', serif;
                font-size: 26px;
                font-weight: 500;
              }

              .marka {
                margin: 0 0 20px;
                font-family: Georgia, 'Times New Roman', serif;
                font-size: 18px;
                letter-spacing: 0.08em;
                text-transform: uppercase;
                color: #7A5F26;
              }

              .strani { display: flex; gap: 32px; flex-wrap: wrap; margin: 0 0 24px; }
              .strana { flex: 1 1 240px; }

              .etiket {
                margin: 0 0 4px;
                font-size: 11.5px;
                letter-spacing: 0.04em;
                text-transform: uppercase;
                color: #6E675C;
              }

              table { width: 100%; border-collapse: collapse; margin: 0 0 16px; }

              th, td {
                padding: 8px 10px;
                border-bottom: 1px solid #C9C2B2;
                text-align: left;
                vertical-align: top;
              }

              th {
                font-size: 11.5px;
                letter-spacing: 0.04em;
                text-transform: uppercase;
                color: #6E675C;
              }

              .dyasno { text-align: right; }

              .sumi { width: min(320px, 100%); margin-left: auto; }
              .suma { display: flex; justify-content: space-between; padding: 4px 0; }

              .suma--obshto {
                margin-top: 6px;
                padding-top: 8px;
                border-top: 1px solid #C9C2B2;
                font-size: 16px;
                font-weight: 600;
              }

              .drebno { font-size: 11.5px; color: #6E675C; }

              footer {
                margin-top: 28px;
                padding-top: 14px;
                border-top: 1px solid #C9C2B2;
              }
            </style>
        """;

    /// <summary>
    /// Целият документ.
    ///
    /// Номерът на фактурата идва от номера на поръчката (Р149) — тук само се
    /// изписва. Дали изобщо се полага фактура, решава повикващият: отказът е
    /// HTTP отговор, не страница.
    /// </summary>
    public static string Sglobi(OrderView porachka, DostavchikDanni dostavchik)
    {
        var nomer = InvoiceNumber.Ot(porachka.Number);
        var zaglavie = $"Фактура {nomer}";

        return $"""
            <!DOCTYPE html>
            <html lang="bg">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <meta name="robots" content="noindex, nofollow">
              <title>{Escape(zaglavie)}</title>
              {Stilove}
            </head>
            <body>
              <div class="list">
                <div class="pechat">
                  <button type="button" onclick="window.print()">Отпечатай</button>
                  Отпечатай или запази като PDF от прозореца на браузъра.
                </div>

                <p class="marka">Перо</p>

                <h1>{Escape(zaglavie)}</h1>
                <p class="drebno">
                  към поръчка {Escape(porachka.Number)} от {Data(porachka.CreatedAt)}
                </p>

                <div class="strani">
                  <div class="strana">
                    <p class="etiket">Издател</p>
                    <p>
                      <strong>{Escape(dostavchik.Ime)}</strong><br>
                      {Escape(dostavchik.Adres)}<br>
                      {Escape(dostavchik.Telefon)}<br>
                      {Escape(dostavchik.Imeyl)}
                    </p>
                  </div>

                  <div class="strana">
                    <p class="etiket">Получател</p>
                    {Poluchatel(porachka)}
                  </div>
                </div>

                {Redove(porachka)}

                {Sumi(porachka)}

                <footer>
                  <p class="drebno">
                    Доставка: {Escape(porachka.ShippingName)} · Плащане: {Escape(porachka.PaymentName)}
                  </p>
                  <p class="drebno">
                    Документът е съставен по електронен път и е валиден без подпис и
                    печат. Той не е данъчна фактура по смисъла на ЗДДС.
                  </p>
                </footer>
              </div>
            </body>
            </html>
            """;
    }

    /// <summary>
    /// Получателят: фирмата, ако е поискана фактура на фирма; иначе човекът.
    ///
    /// Двата случая не се смесват. Фактура на фирма с име на човек отгоре не
    /// върши работа в счетоводството, а фактура на човек с празно поле за ЕИК
    /// изглежда като недовършена.
    /// </summary>
    private static string Poluchatel(OrderView porachka)
    {
        var redove = new StringBuilder();

        if (porachka.WantsInvoice && !string.IsNullOrWhiteSpace(porachka.CompanyName))
        {
            redove.Append($"<strong>{Escape(porachka.CompanyName)}</strong><br>");

            if (!string.IsNullOrWhiteSpace(porachka.VatNumber))
            {
                redove.Append($"ЕИК/ДДС: {Escape(porachka.VatNumber)}<br>");
            }

            if (!string.IsNullOrWhiteSpace(porachka.CompanyDetails))
            {
                redove.Append($"{Escape(porachka.CompanyDetails)}<br>");
            }

            redove.Append(Escape(porachka.Email));

            return $"<p>{redove}</p>";
        }

        redove.Append($"<strong>{Escape(porachka.CustomerName)}</strong><br>");

        if (!string.IsNullOrWhiteSpace(porachka.OfficeLabel))
        {
            redove.Append($"{Escape(porachka.OfficeLabel)}<br>");
        }
        else if (!string.IsNullOrWhiteSpace(porachka.Street))
        {
            redove.Append($"{Escape(porachka.Street)}<br>");
            redove.Append(
                $"{Escape(porachka.PostalCode ?? string.Empty)} {Escape(porachka.City ?? string.Empty)}<br>");
        }

        redove.Append($"{Escape(porachka.Phone)}<br>");
        redove.Append(Escape(porachka.Email));

        return $"<p>{redove}</p>";
    }

    private static string Redove(OrderView porachka)
    {
        var redove = new StringBuilder();

        foreach (var red in porachka.Items)
        {
            var podred = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(red.VariantLabel))
            {
                podred.Append($"<div class=\"drebno\">{Escape(red.VariantLabel)}</div>");
            }

            if (!string.IsNullOrWhiteSpace(red.Sku))
            {
                podred.Append($"<div class=\"drebno\">№ {Escape(red.Sku)}</div>");
            }

            if (!string.IsNullOrWhiteSpace(red.EngravingText))
            {
                podred.Append($"<div class=\"drebno\">гравиране: „{Escape(red.EngravingText)}“</div>");
            }

            redove.Append($"""
                <tr>
                  <td>{Escape(red.ProductName)}{podred}</td>
                  <td class="dyasno">{red.Quantity}</td>
                  <td class="dyasno">{Pari(red.UnitPrice)}</td>
                  <td class="dyasno">{Pari(red.LineTotal)}</td>
                </tr>
                """);
        }

        return $"""
            <table>
              <thead>
                <tr>
                  <th>Описание</th>
                  <th class="dyasno">Количество</th>
                  <th class="dyasno">Ед. цена</th>
                  <th class="dyasno">Стойност</th>
                </tr>
              </thead>
              <tbody>{redove}</tbody>
            </table>
            """;
    }

    private static string Sumi(OrderView porachka)
    {
        var kupon = porachka.CouponCode is null
            ? string.Empty
            : $" ({Escape(porachka.CouponCode)})";

        var otstapka = porachka.Discount <= 0
            ? string.Empty
            : $"""
               <div class="suma">
                 <span>Отстъпка{kupon}</span>
                 <span>&minus;{Pari(porachka.Discount)}</span>
               </div>
               """;

        var dostavka = porachka.ShippingCost == 0 ? "безплатна" : Pari(porachka.ShippingCost);

        return $"""
            <div class="sumi">
              <div class="suma">
                <span>Междинна сума</span>
                <span>{Pari(porachka.Subtotal)}</span>
              </div>

              {otstapka}

              <div class="suma">
                <span>Доставка</span>
                <span>{dostavka}</span>
              </div>

              {RedoveZaDds(porachka)}

              <div class="suma suma--obshto">
                <span>Общо</span>
                <span>{Pari(porachka.Total)}</span>
              </div>

              <div class="suma drebno">
                <span>в лева</span>
                <span>{Leva(porachka.TotalLeva)}</span>
              </div>
            </div>
            """;
    }

    private static string Data(DateTime koga) =>
        koga.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private static string Pari(decimal suma) =>
        suma.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " €";

    private static string Leva(decimal suma) =>
        suma.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " лв.";

    private static string Procent(decimal stavka) =>
        Math.Round(stavka * 100m, 0).ToString("0", CultureInfo.InvariantCulture) + "%";

    private static string Escape(string stoynost) => WebUtility.HtmlEncode(stoynost);

    /// <summary>
    /// Основата и данъкът — или, без регистрация по ДДС (ставка 0, Р321), изречението
    /// за освобождаването: редове с нула биха изглеждали като забравен данък.
    /// </summary>
    private static string RedoveZaDds(OrderView porachka) =>
        porachka.VatRate > 0m
            ? $"""
              <div class="suma">
                <span>Данъчна основа</span>
                <span>{Pari(porachka.NetAmount)}</span>
              </div>

              <div class="suma">
                <span>ДДС {Procent(porachka.VatRate)}</span>
                <span>{Pari(porachka.TaxAmount)}</span>
              </div>
              """
            : """
              <div class="suma drebno">
                <span>ДДС не е начислен (чл. 113, ал. 9 от ЗДДС)</span>
              </div>
              """;
}
