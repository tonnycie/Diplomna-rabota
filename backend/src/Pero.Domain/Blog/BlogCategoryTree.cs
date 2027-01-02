using System.Globalization;

namespace Pero.Domain.Blog;

/// <summary>Възел от дървото на блоговите категории: толкова, колкото сметките искат.</summary>
public readonly record struct BlogTermNode(Guid Id, Guid? ParentId, string Name);

/// <summary>Ред от подредбата: възелът и нивото му (най-горното е 0).</summary>
public readonly record struct BlogTermRow(BlogTermNode Node, int Depth);

/// <summary>
/// Дървото на блоговите категории (решение 11). Сметките са в паметта, без
/// колона `Path` като при продуктовите: категориите на блога са десетки, а
/// пътят би трябвало да се пренаписва при всяко изтриване, което качва
/// подкатегориите.
///
/// Нищо тук не зацикля и при повреден ред в базата (кръг в `ParentId`): всяко
/// обхождане помни видяното.
/// </summary>
public static class BlogCategoryTree
{
    private static readonly StringComparer PoIme =
        StringComparer.Create(CultureInfo.GetCultureInfo("bg-BG"), ignoreCase: true);

    /// <summary>
    /// Редът на дървото: всяко дете под родителя си, братята по име. Възел с
    /// родител извън списъка е корен; недостижимите (кръг) са най-отзад.
    /// </summary>
    public static IReadOnlyList<BlogTermRow> Podredi(IEnumerable<BlogTermNode> vsichki)
    {
        var spisak = vsichki.ToList();
        var idta = spisak.Select(vazel => vazel.Id).ToHashSet();

        var poRoditel = spisak
            .GroupBy(vazel => vazel.ParentId is { } roditel && idta.Contains(roditel) ? roditel : Guid.Empty)
            .ToDictionary(
                grupa => grupa.Key,
                grupa => grupa.OrderBy(vazel => vazel.Name, PoIme).ThenBy(vazel => vazel.Id).ToList());

        var izhod = new List<BlogTermRow>(spisak.Count);
        var videni = new HashSet<Guid>();
        var stek = new Stack<BlogTermRow>();

        void Slozhi(Guid roditel, int dalbochina)
        {
            if (!poRoditel.TryGetValue(roditel, out var deca))
            {
                return;
            }

            for (var nomer = deca.Count - 1; nomer >= 0; nomer--)
            {
                stek.Push(new BlogTermRow(deca[nomer], dalbochina));
            }
        }

        Slozhi(Guid.Empty, 0);

        while (stek.Count > 0)
        {
            var red = stek.Pop();

            if (!videni.Add(red.Node.Id))
            {
                continue;
            }

            izhod.Add(red);
            Slozhi(red.Node.Id, red.Depth + 1);
        }

        izhod.AddRange(spisak
            .Where(vazel => !videni.Contains(vazel.Id))
            .OrderBy(vazel => vazel.Name, PoIme)
            .Select(vazel => new BlogTermRow(vazel, 0)));

        return izhod;
    }

    /// <summary>Всички под категорията, на всяко ниво, без самата нея.</summary>
    public static IReadOnlySet<Guid> Naslednici(IReadOnlyCollection<BlogTermNode> vsichki, Guid id)
    {
        var poRoditel = vsichki
            .Where(vazel => vazel.ParentId is not null)
            .ToLookup(vazel => vazel.ParentId!.Value);

        var naslednici = new HashSet<Guid>();
        var opashka = new Queue<Guid>([id]);

        while (opashka.Count > 0)
        {
            foreach (var dete in poRoditel[opashka.Dequeue()])
            {
                if (dete.Id != id && naslednici.Add(dete.Id))
                {
                    opashka.Enqueue(dete.Id);
                }
            }
        }

        return naslednici;
    }

    /// <summary>Категорията и всички под нея: филтърът на `/blog` хваща и подкатегориите (5.1).</summary>
    public static IReadOnlySet<Guid> SNaslednicite(IReadOnlyCollection<BlogTermNode> vsichki, Guid id)
    {
        var izhod = new HashSet<Guid>(Naslednici(vsichki, id)) { id };

        return izhod;
    }

    /// <summary>
    /// Колко статии има във всяка категория заедно с подкатегориите ѝ, всяка
    /// статия веднъж (5.1): числото в лентата е равно на броя след цъкане.
    /// Категория без статии я няма в отговора. Връзка към непозната
    /// категория не се брои.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> BroyVDarvoto(
        IReadOnlyCollection<BlogTermNode> vsichki,
        IEnumerable<(Guid PostId, Guid CategoryId)> vrazki)
    {
        var roditel = vsichki.ToDictionary(vazel => vazel.Id, vazel => vazel.ParentId);
        var statii = new Dictionary<Guid, HashSet<Guid>>();

        foreach (var (statiya, kategoriya) in vrazki)
        {
            // Нагоре по веригата: статията е и във всеки от родителите.
            var videni = new HashSet<Guid>();

            for (Guid? tuk = kategoriya; tuk is { } id && roditel.ContainsKey(id) && videni.Add(id); tuk = roditel[id])
            {
                if (!statii.TryGetValue(id, out var nabor))
                {
                    statii[id] = nabor = [];
                }

                nabor.Add(statiya);
            }
        }

        return statii.ToDictionary(dvoyka => dvoyka.Key, dvoyka => dvoyka.Value.Count);
    }

    /// <summary>
    /// Първата от дадените категории по реда на дървото (5.1): тя е на картата,
    /// над заглавието и в трохите. `null` — няма (или никоя не е в дървото).
    /// </summary>
    public static Guid? Parva(IReadOnlyList<BlogTermRow> podredeni, IReadOnlyCollection<Guid> idta)
    {
        foreach (var red in podredeni)
        {
            if (idta.Contains(red.Node.Id))
            {
                return red.Node.Id;
            }
        }

        return null;
    }

    /// <summary>
    /// Прави ли кръг новият родител: самата категория или някое от децата ѝ
    /// не може да ѝ стане родител.
    /// </summary>
    public static bool EKrag(IReadOnlyCollection<BlogTermNode> vsichki, Guid id, Guid? novRoditel) =>
        novRoditel is { } roditel && (roditel == id || Naslednici(vsichki, id).Contains(roditel));

    /// <summary>Нивото на ново дете под този родител; без родител е 0.</summary>
    public static int Dalbochina(IReadOnlyCollection<BlogTermNode> vsichki, Guid? roditel)
    {
        var poId = vsichki.ToDictionary(vazel => vazel.Id);
        var dalbochina = 0;
        var videni = new HashSet<Guid>();
        var sega = roditel;

        while (sega is { } id && poId.TryGetValue(id, out var vazel) && videni.Add(id))
        {
            dalbochina++;
            sega = vazel.ParentId;
        }

        return dalbochina;
    }

    /// <summary>
    /// Минава ли таванът (<see cref="BlogLimits.CategoryDepth"/>), ако
    /// категорията `id` (нова — `null`) застане под `novRoditel`. Преместването
    /// носи и поддървото: стига се до нивото на най-дълбокото ѝ дете.
    /// </summary>
    public static bool PrevishavaDalbochinata(
        IReadOnlyCollection<BlogTermNode> vsichki,
        Guid? id,
        Guid? novRoditel)
    {
        var nivo = Dalbochina(vsichki, novRoditel);
        var visochina = id is { } sashtestvuvashta ? Visochina(vsichki, sashtestvuvashta) : 0;

        return nivo + visochina >= BlogLimits.CategoryDepth;
    }

    /// <summary>
    /// Къде отива дете на изтрита категория (решение 11): едно ниво нагоре — до
    /// първия предшественик, който не се трие в същия избор.
    /// </summary>
    public static Guid? RoditelSledIztrivane(
        IReadOnlyCollection<BlogTermNode> vsichki,
        Guid id,
        IReadOnlySet<Guid> iztriti)
    {
        var poId = vsichki.ToDictionary(vazel => vazel.Id);
        var videni = new HashSet<Guid>();
        var roditel = poId.TryGetValue(id, out var vazel) ? vazel.ParentId : null;

        while (roditel is { } sega && iztriti.Contains(sega) && videni.Add(sega))
        {
            roditel = poId.TryGetValue(sega, out var nagore) ? nagore.ParentId : null;
        }

        return roditel is { } kraen && iztriti.Contains(kraen) ? null : roditel;
    }

    /// <summary>Колко нива има под категорията: без деца е 0.</summary>
    private static int Visochina(IReadOnlyCollection<BlogTermNode> vsichki, Guid id)
    {
        var poRoditel = vsichki
            .Where(vazel => vazel.ParentId is not null)
            .ToLookup(vazel => vazel.ParentId!.Value);

        var nay = 0;
        var videni = new HashSet<Guid> { id };
        var opashka = new Queue<(Guid Id, int Nivo)>([(id, 0)]);

        while (opashka.Count > 0)
        {
            var (sega, nivo) = opashka.Dequeue();

            nay = Math.Max(nay, nivo);

            foreach (var dete in poRoditel[sega])
            {
                if (videni.Add(dete.Id))
                {
                    opashka.Enqueue((dete.Id, nivo + 1));
                }
            }
        }

        return nay;
    }
}
