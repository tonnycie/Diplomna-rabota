namespace Pero.Domain.Catalog;

/// <summary>
/// Пресмятанията върху дървото — път, дълбочина, роднинство. Чисти функции,
/// без база и без състояние: това е частта, която трябва да е безспорно
/// вярна, защото грешка в нея прави дърво, което обхождането не може да
/// напусне.
///
/// Решение Р19: материализиран път. „Всички наследници на X“ е
/// `WHERE Path LIKE '<пътят на X>%'` — един индекс, нула рекурсия. Цената е,
/// че преместването на възел обновява пътищата на цялото му поддърво;
/// категориите се местят рядко, а се четат при всяка заявка към каталога.
/// </summary>
public static class CategoryTree
{
    /// <summary>
    /// Таван на дълбочината. Не е технически лимит, а предпазител: дърво от
    /// повече от шест нива значи, че някой прави атрибути като категории —
    /// точно грешката, която Baymard описва при 75% от магазините. Шест нива
    /// стигат за „Писалки → Перодръжки → Parker → Sonnet → Лимитирани“.
    /// </summary>
    public const int MaxDepth = 6;

    private const char Razdelitel = '/';

    /// <summary>
    /// Пътят на възел, при даден път на родителя. Коренът получава
    /// `/<ид>/`; дете на него — `/<ид на родителя>/<ид>/`.
    ///
    /// Ид-та, не slug-ове: slug се променя, ид не. Иначе всяко преименуване
    /// би обновявало пътищата на цялото поддърво — тоест най-честата
    /// операция би станала най-скъпата.
    /// </summary>
    public static string BuildPath(string? parentPath, Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Ид-то на категорията е празно.", nameof(id));
        }

        var osnova = string.IsNullOrEmpty(parentPath)
            ? Razdelitel.ToString()
            : parentPath;

        if (osnova[0] != Razdelitel || osnova[^1] != Razdelitel)
        {
            throw new ArgumentException(
                $"Пътят на родителя трябва да започва и да свършва с „{Razdelitel}“: „{parentPath}“.",
                nameof(parentPath));
        }

        return $"{osnova}{id:N}{Razdelitel}";
    }

    /// <summary>
    /// Дълбочината, която пътят описва. Коренът е 0.
    ///
    /// Пази се като колона, а не се смята при четене: подредбата на дървото
    /// и отстъпът в панела я искат за всеки ред, а броенето на наклонени
    /// черти в SQL не може да ползва индекс.
    /// </summary>
    public static int DepthOf(string path)
    {
        ProveriPat(path);

        var broy = 0;

        foreach (var znak in path)
        {
            if (znak == Razdelitel)
            {
                broy++;
            }
        }

        // `/a/` има две черти и е дълбочина 0; `/a/b/` — три черти, дълбочина 1.
        return broy - 2;
    }

    /// <summary>
    /// Ид-тата по пътя, от корена надолу, включително самия възел. Оттук се
    /// строят трохите, без да се обхожда дървото нагоре ред по ред.
    /// </summary>
    public static IReadOnlyList<Guid> IdsInPath(string path)
    {
        ProveriPat(path);

        var parcheta = path.Split(Razdelitel, StringSplitOptions.RemoveEmptyEntries);
        var spisak = new List<Guid>(parcheta.Length);

        foreach (var parche in parcheta)
        {
            if (!Guid.TryParseExact(parche, "N", out var id))
            {
                throw new ArgumentException(
                    $"Пътят съдържа нещо, което не е ид: „{parche}“.", nameof(path));
            }

            spisak.Add(id);
        }

        return spisak;
    }

    /// <summary>
    /// Дали `path` е в поддървото на `ancestorPath` — включително самият той.
    ///
    /// Това е проверката, която спира цикъла при преместване. Без нея
    /// родител, преместен под собственото си дете, прави пръстен: обхождането
    /// на дървото влиза в него и не излиза, а `Path` на двата възела сочат
    /// един към друг.
    /// </summary>
    public static bool IsInSubtree(string path, string ancestorPath)
    {
        ProveriPat(path);
        ProveriPat(ancestorPath);

        // StartsWith върху ПЪЛНИЯ път на предшественика, който свършва с
        // черта. Без чертата `/ab/` би изглеждал като предшественик на
        // `/abc/` — различен възел, чието ид просто започва със същите знаци.
        return path.StartsWith(ancestorPath, StringComparison.Ordinal);
    }

    /// <summary>
    /// Новият път на възел от поддърво, когато то се мести. Взима стария път
    /// на възела, стария и новия път на корена на поддървото.
    /// </summary>
    public static string Rebase(string path, string oldRoot, string newRoot)
    {
        if (!IsInSubtree(path, oldRoot))
        {
            throw new ArgumentException(
                $"Пътят „{path}“ не е в поддървото „{oldRoot}“.", nameof(path));
        }

        ProveriPat(newRoot);

        return string.Concat(newRoot, path.AsSpan(oldRoot.Length));
    }

    private static void ProveriPat(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            throw new ArgumentException("Пътят е празен.", nameof(path));
        }

        if (path[0] != Razdelitel || path[^1] != Razdelitel)
        {
            throw new ArgumentException(
                $"Пътят трябва да започва и да свършва с „{Razdelitel}“: „{path}“.",
                nameof(path));
        }
    }
}
