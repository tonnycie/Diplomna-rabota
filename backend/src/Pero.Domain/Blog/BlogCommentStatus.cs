namespace Pero.Domain.Blog;

/// <summary>
/// Състоянието на коментара. Всеки тръгва от „Чака“ (решение 12): и на служител,
/// влязъл в магазина. Пази се като низ.
/// </summary>
public enum BlogCommentStatus
{
    Pending,
    Approved,
    Spam,
    Trashed,
}
