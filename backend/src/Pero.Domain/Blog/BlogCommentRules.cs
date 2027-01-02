using System.Linq.Expressions;

namespace Pero.Domain.Blog;

/// <summary>
/// Преходите на коментара (1.1). Спамът и кошчето се връщат само в „Чака“:
/// коментар, върнат направо като одобрен, би се появил, без някой да го е чел
/// наново.
/// </summary>
public static class BlogCommentRules
{
    public static bool Mozhe(BlogCommentStatus ot, BlogCommentStatus kam) => (ot, kam) switch
    {
        (BlogCommentStatus.Pending, BlogCommentStatus.Approved
            or BlogCommentStatus.Spam
            or BlogCommentStatus.Trashed) => true,
        (BlogCommentStatus.Approved, BlogCommentStatus.Pending
            or BlogCommentStatus.Spam
            or BlogCommentStatus.Trashed) => true,
        (BlogCommentStatus.Spam, BlogCommentStatus.Pending) => true,
        (BlogCommentStatus.Trashed, BlogCommentStatus.Pending) => true,
        _ => false,
    };

    /// <summary>
    /// Вижда ли се в магазина (5.1, 6): одобреният, а отговорът — само ако и
    /// горният му се вижда. Отговор под скрит коментар би висял без въпроса си.
    /// `CommentsCount` брои точно тези.
    /// </summary>
    public static bool Vidim(BlogCommentStatus sastoyanie, BlogCommentStatus? roditel) =>
        sastoyanie == BlogCommentStatus.Approved
        && roditel is null or BlogCommentStatus.Approved;

    /// <summary>
    /// <see cref="Vidim"/> като израз за SQL: броят в списъка и в статията се
    /// смята в базата, с едно и също условие на двете места.
    /// </summary>
    public static readonly Expression<Func<BlogComment, bool>> VidimIzraz = komentar =>
        komentar.Status == BlogCommentStatus.Approved
        && (komentar.ParentId == null || komentar.Parent!.Status == BlogCommentStatus.Approved);

    /// <summary>
    /// Завинаги се трие само изхвърленото (6.1): спамът и кошчето. Одобреният
    /// и чакащият минават първо през кошчето — една грешка да не изтрие думите
    /// на клиент.
    /// </summary>
    public static bool MozheDaSeIztrie(BlogCommentStatus sastoyanie) =>
        sastoyanie is BlogCommentStatus.Spam or BlogCommentStatus.Trashed;

    /// <summary>
    /// Причината за пропуснат ред в отчета на масовото действие. Непозволените
    /// преходи са два вида: към същото състояние, и от спама или кошчето към
    /// друго освен „Чакащ“.
    /// </summary>
    public static string Otkaz(BlogCommentStatus ot, BlogCommentStatus kam) =>
        ot == kam
            ? $"Коментарът вече е {ot switch
            {
                BlogCommentStatus.Pending => "чакащ",
                BlogCommentStatus.Approved => "одобрен",
                BlogCommentStatus.Spam => "в спама",
                _ => "в кошчето",
            }}."
            : $"От „{Ime(ot)}“ коментарът се връща само в „{Ime(BlogCommentStatus.Pending)}“.";

    /// <summary>Името за причината в отчета: „Коментарът вече е одобрен.“</summary>
    public static string Ime(BlogCommentStatus sastoyanie) => sastoyanie switch
    {
        BlogCommentStatus.Pending => "Чакащ",
        BlogCommentStatus.Approved => "Одобрен",
        BlogCommentStatus.Spam => "Спам",
        _ => "В кошчето",
    };
}
