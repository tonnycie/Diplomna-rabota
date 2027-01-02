using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pero.Application.Common.Interfaces;
using Pero.Domain.Email;
using Pero.Infrastructure.Jobs;
using Pero.Infrastructure.Persistence;
using Pero.IntegrationTests.Infrastructure;

namespace Pero.IntegrationTests;

[Collection(ApiCollection.Ime)]
public class EmailOutboxTests
{
    private const string Vid = "test.pismo";

    private readonly PeroApiFactory _fabrika;

    public EmailOutboxTests(PeroApiFactory fabrika) => _fabrika = fabrika;

    [Fact]
    public async Task Enqueue_slaga_pismo_bez_opiti_i_bez_SentAt()
    {
        var polucatel = Polucatel();

        await SlojiAsync(polucatel, "Проба на опашката");

        var pismo = await NameriAsync(polucatel);

        Assert.NotNull(pismo);
        Assert.Null(pismo!.SentAt);
        Assert.False(pismo.IsSent);
        Assert.Equal(0, pismo.Attempts);
        Assert.Null(pismo.NextAttemptAt);
        Assert.Null(pismo.LastError);
        Assert.Equal(Vid, pismo.Kind);
    }

    [Fact]
    public async Task Zadachata_izprashta_chakashtoto_i_belezhi_SentAt()
    {
        var polucatel = Polucatel();

        await SlojiAsync(polucatel, "Писмо за изпращане");
        await PusniZadachataAsync();

        var pismo = await NameriAsync(polucatel);

        Assert.NotNull(pismo);
        Assert.NotNull(pismo!.SentAt);
        Assert.True(pismo.IsSent);
        Assert.Null(pismo.LastError);

        // Опитите остават нула: броячът се вдига само при провал.
        Assert.Equal(0, pismo.Attempts);
    }

    [Fact]
    public async Task Veche_izpratenoto_ne_se_vzima_vtori_pat()
    {
        var polucatel = Polucatel();

        await SlojiAsync(polucatel, "Само веднъж");
        await PusniZadachataAsync();

        var parvo = await NameriAsync(polucatel);
        var parvoIzprateno = parvo!.SentAt;

        // Втори обход на опашката. Филтърът SentAt == null трябва да го
        // прескочи — иначе получателят получава същото писмо всяка минута.
        await PusniZadachataAsync();

        var vtoro = await NameriAsync(polucatel);

        Assert.Equal(parvoIzprateno, vtoro!.SentAt);
    }

    [Fact]
    public async Task Zapisaniyat_fayl_e_eml_s_chetima_kirilica()
    {
        var polucatel = Polucatel();

        const string zaglavie = "Нулиране на паролата";
        const string tekst = "Здравейте, това е проба на кирилица.";

        await SlojiAsync(polucatel, zaglavie, tekst);
        await PusniZadachataAsync();

        var papka = Path.GetFullPath("logs/emails");

        Assert.True(Directory.Exists(papka), $"Папката {papka} не беше създадена.");

        // Търси се по съдържание, а не по име: имената носят време и Guid.
        var nash = Directory.EnumerateFiles(papka, "*.eml")
            .Select(File.ReadAllText)
            .FirstOrDefault(sadarzhanie => sadarzhanie.Contains(polucatel, StringComparison.Ordinal));

        Assert.NotNull(nash);

        // Заглавката минава през MIME encoded-word, иначе кирилицата
        // пристига като въпросителни знаци.
        Assert.Contains("Subject: =?UTF-8?B?", nash!, StringComparison.Ordinal);
        Assert.Contains("multipart/alternative", nash, StringComparison.Ordinal);
        Assert.Contains("text/plain", nash, StringComparison.Ordinal);
        Assert.Contains("text/html", nash, StringComparison.Ordinal);

        // Заглавието и тялото са base64 — разкодират се и се сверяват, за да
        // се докаже, че кирилицата е цяла, а не нарязана по редовете.
        Assert.Contains(Base64(zaglavie), nash, StringComparison.Ordinal);
        Assert.Contains(tekst, Razkodirano(nash), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Imeylite_ne_vlizat_v_dnevnika_na_deystviyata()
    {
        // OutboxEmail нарочно не е IAuditable. Иначе дневникът на действията
        // се пълни с по един ред на всяко писмо и човешките действия се
        // губят сред пощата.
        await _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var opashka = dostavchik.GetRequiredService<IEmailQueue>();

            var predi = await baza.AuditLogs.CountAsync();

            await opashka.EnqueueAsync(Polucatel(), Vid, "Без следа", "<p>Без следа</p>", "Без следа");
            await baza.SaveChangesAsync();

            var sled = await baza.AuditLogs.CountAsync();

            Assert.Equal(predi, sled);
        });
    }

    [Fact]
    public async Task Zadachata_ne_gurmi_pri_prazna_opashka()
    {
        // Върви на минута. Празна опашка е нормалното ѝ състояние и не бива
        // да дава нито грешка, нито заявка за запис.
        await PusniZadachataAsync();
        await PusniZadachataAsync();
    }

    private static string Polucatel() => $"opashka-{Guid.CreateVersion7():N}@pero.bg";

    private static string Base64(string stoynost) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(stoynost));

    /// <summary>Разкодира всички base64 блокове в писмото и ги слепва.</summary>
    private static string Razkodirano(string pismo)
    {
        var sabrano = new StringBuilder();

        foreach (var red in pismo.Split("\r\n", StringSplitOptions.TrimEntries))
        {
            if (red.Length == 0 || red.Contains(':', StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                sabrano.Append(Encoding.UTF8.GetString(Convert.FromBase64String(red)));
            }
            catch (FormatException)
            {
                // Редът не е base64 — граница между частите или празен ред.
            }
        }

        return sabrano.ToString();
    }

    private Task SlojiAsync(string polucatel, string zaglavie, string tekst = "Проба.") =>
        _fabrika.SObhvatAsync(async dostavchik =>
        {
            var baza = dostavchik.GetRequiredService<PeroDbContext>();
            var opashka = dostavchik.GetRequiredService<IEmailQueue>();

            await opashka.EnqueueAsync(polucatel, Vid, zaglavie, $"<p>{tekst}</p>", tekst);

            await baza.SaveChangesAsync();
        });

    /// <summary>
    /// Пуска задачата, докато опашката се изпразни — не веднъж.
    ///
    /// Партидата е двайсет писма (`Email:BatchSize`), а наборът тестове пълни
    /// опашката: от Етап 9 всяка регистрация праща писмо за потвърждение.
    /// Един пуск вземаше първите двайсет и писмото на този тест оставаше
    /// неизпратено — тест, който минава сам и пада в целия набор, и то без
    /// нищо счупено в кода.
    /// </summary>
    private async Task PusniZadachataAsync()
    {
        // Докато НАМАЛЯВА, не фиксиран брой кръгове: колко чака в опашката
        // зависи от това колко писма са натрупали другите тестове в набора, а
        // твърдата граница се оказа надбягване с тях — задачата „Поръчки“ я
        // прескочи с новите писма при всяка смяна. Спира се и когато нищо не
        // намалява: остават само провалените, чийто следващ опит е в бъдещето.
        var predishni = int.MaxValue;

        while (true)
        {
            var ostanali = await _fabrika.SObhvatAsync(async dostavchik =>
            {
                await dostavchik.GetRequiredService<SendPendingEmailsJob>().RunAsync();

                return await dostavchik.GetRequiredService<PeroDbContext>()
                    .EmailOutbox
                    .AsNoTracking()
                    .CountAsync(pismo => pismo.SentAt == null);
            });

            if (ostanali == 0 || ostanali >= predishni)
            {
                return;
            }

            predishni = ostanali;
        }
    }

    private Task<OutboxEmail?> NameriAsync(string polucatel) =>
        _fabrika.SObhvatAsync(dostavchik =>
            dostavchik.GetRequiredService<PeroDbContext>()
                .EmailOutbox
                .AsNoTracking()
                .FirstOrDefaultAsync(pismo => pismo.To == polucatel));
}
