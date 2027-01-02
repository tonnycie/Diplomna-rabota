using Pero.Domain.Blog;

namespace Pero.UnitTests.Blog;

/// <summary>
/// Дървото на блоговите категории (решение 11): в паметта, без колона `Path` —
/// категориите са десетки.
/// </summary>
public class BlogCategoryTreeTests
{
    private static readonly Guid Rakovodstva = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid Izbor = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid Grizha = Guid.Parse("00000000-0000-0000-0000-00000000000c");
    private static readonly Guid Pera = Guid.Parse("00000000-0000-0000-0000-00000000000d");
    private static readonly Guid Novini = Guid.Parse("00000000-0000-0000-0000-00000000000e");

    /// <summary>
    /// Ръководства → Избор → Пера; Ръководства → Грижа; Новини. Подадени
    /// разбъркано: редът е от дървото, не от входа.
    /// </summary>
    private static readonly BlogTermNode[] Darvo =
    [
        new(Pera, Izbor, "Пера"),
        new(Novini, null, "Новини"),
        new(Izbor, Rakovodstva, "Избор"),
        new(Grizha, Rakovodstva, "Грижа"),
        new(Rakovodstva, null, "Ръководства"),
    ];

    [Fact]
    public void Podredba_kato_darvo_po_ime_s_dalbochina()
    {
        var redove = BlogCategoryTree.Podredi(Darvo);

        Assert.Equal(
            [("Новини", 0), ("Ръководства", 0), ("Грижа", 1), ("Избор", 1), ("Пера", 2)],
            redove.Select(red => (red.Node.Name, red.Depth)));
    }

    [Fact]
    public void Rod_bez_roditel_v_spisaka_e_koren()
    {
        var sirak = new BlogTermNode(Guid.NewGuid(), Guid.NewGuid(), "Сирак");

        var redove = BlogCategoryTree.Podredi([.. Darvo, sirak]);

        Assert.Contains(redove, red => red.Node.Id == sirak.Id && red.Depth == 0);
        Assert.Equal(6, redove.Count);
    }

    /// <summary>Повреден ред в базата (кръг) не изчезва и не зацикля подредбата.</summary>
    [Fact]
    public void Krag_v_bazata_ne_zatsiklya()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var redove = BlogCategoryTree.Podredi([new(a, b, "А"), new(b, a, "Б")]);

        Assert.Equal(2, redove.Count);
    }

    [Fact]
    public void Naslednitsite_sa_tsyaloto_poddarvo_bez_samata_nea()
    {
        Assert.Equal(
            new HashSet<Guid> { Izbor, Grizha, Pera },
            BlogCategoryTree.Naslednici(Darvo, Rakovodstva));
        Assert.Empty(BlogCategoryTree.Naslednici(Darvo, Pera));
    }

    [Theory]
    [MemberData(nameof(Krugove))]
    public void Kragat_se_hvashta(Guid id, Guid? novRoditel, bool krag) =>
        Assert.Equal(krag, BlogCategoryTree.EKrag(Darvo, id, novRoditel));

    public static TheoryData<Guid, Guid?, bool> Krugove => new()
    {
        // Сама на себе си и под собственото си дете/внуче.
        { Rakovodstva, Rakovodstva, true },
        { Rakovodstva, Izbor, true },
        { Rakovodstva, Pera, true },

        // Под брат, под друг корен, без родител — няма кръг.
        { Izbor, Grizha, false },
        { Rakovodstva, Novini, false },
        { Pera, null, false },
    };

    [Fact]
    public void Dalbochinata_na_novo_dete()
    {
        Assert.Equal(0, BlogCategoryTree.Dalbochina(Darvo, null));
        Assert.Equal(1, BlogCategoryTree.Dalbochina(Darvo, Rakovodstva));
        Assert.Equal(3, BlogCategoryTree.Dalbochina(Darvo, Pera));
    }

    /// <summary>Три нива (0, 1, 2): дете под „Пера“ е четвърто.</summary>
    [Fact]
    public void Tavanat_na_dalbochinata()
    {
        Assert.Equal(3, BlogLimits.CategoryDepth);

        Assert.True(BlogCategoryTree.PrevishavaDalbochinata(Darvo, null, Pera));
        Assert.False(BlogCategoryTree.PrevishavaDalbochinata(Darvo, null, Izbor));

        // Преместването носи и поддървото: „Избор“ с „Пера“ под „Грижа“ прави
        // „Пера“ трето ниво под „Ръководства“ — четвърто общо.
        Assert.True(BlogCategoryTree.PrevishavaDalbochinata(Darvo, Izbor, Grizha));
        Assert.False(BlogCategoryTree.PrevishavaDalbochinata(Darvo, Izbor, null));
        Assert.False(BlogCategoryTree.PrevishavaDalbochinata(Darvo, Grizha, Novini));
    }

    /// <summary>
    /// Изтриването качва подкатегориите едно ниво нагоре (решение 11) — и когато
    /// в избора са и родителят, и дядото.
    /// </summary>
    [Fact]
    public void Roditelyat_sled_iztrivane()
    {
        Assert.Equal(Rakovodstva, BlogCategoryTree.RoditelSledIztrivane(Darvo, Pera, new HashSet<Guid> { Izbor }));
        Assert.Null(BlogCategoryTree.RoditelSledIztrivane(Darvo, Pera, new HashSet<Guid> { Izbor, Rakovodstva }));
        Assert.Null(BlogCategoryTree.RoditelSledIztrivane(Darvo, Izbor, new HashSet<Guid> { Rakovodstva }));
        Assert.Equal(Izbor, BlogCategoryTree.RoditelSledIztrivane(Darvo, Pera, new HashSet<Guid> { Novini }));
    }

    // --- Лентата в магазина (Етап 5) ----------------------------------------

    private static readonly Guid Edno = Guid.Parse("00000000-0000-0000-0000-0000000000f1");
    private static readonly Guid Dve = Guid.Parse("00000000-0000-0000-0000-0000000000f2");
    private static readonly Guid Tri = Guid.Parse("00000000-0000-0000-0000-0000000000f3");

    /// <summary>
    /// Броят брои и подкатегориите, всяка статия веднъж: статия в „Избор“ и в
    /// „Пера“ е една за „Ръководства“.
    /// </summary>
    [Fact]
    public void Broyat_v_darvoto_broi_i_naslednicite_vsyaka_statiya_vednazh()
    {
        var broy = BlogCategoryTree.BroyVDarvoto(
            Darvo,
            [(Edno, Izbor), (Edno, Pera), (Dve, Pera), (Tri, Novini)]);

        Assert.Equal(2, broy[Rakovodstva]);
        Assert.Equal(2, broy[Izbor]);
        Assert.Equal(2, broy[Pera]);
        Assert.Equal(1, broy[Novini]);
        Assert.False(broy.ContainsKey(Grizha));
    }

    [Fact]
    public void Broyat_ne_broi_vrazka_kam_nepoznata_kategoriya()
    {
        var broy = BlogCategoryTree.BroyVDarvoto(Darvo, [(Edno, Guid.NewGuid())]);

        Assert.Empty(broy);
    }

    [Fact]
    public void Parvata_e_po_reda_na_darvoto_ne_po_vhoda()
    {
        var podredeni = BlogCategoryTree.Podredi(Darvo);

        // „Новини“ е преди „Ръководства“ по име; „Грижа“ е преди „Избор“.
        Assert.Equal(Novini, BlogCategoryTree.Parva(podredeni, [Pera, Novini]));
        Assert.Equal(Grizha, BlogCategoryTree.Parva(podredeni, [Izbor, Grizha]));
        Assert.Null(BlogCategoryTree.Parva(podredeni, []));
        Assert.Null(BlogCategoryTree.Parva(podredeni, [Guid.NewGuid()]));
    }

    [Fact]
    public void S_naslednicite_vklyuchva_i_samata()
    {
        Assert.Equal(
            new HashSet<Guid> { Rakovodstva, Izbor, Grizha, Pera },
            BlogCategoryTree.SNaslednicite(Darvo, Rakovodstva));
        Assert.Equal(new HashSet<Guid> { Novini }, BlogCategoryTree.SNaslednicite(Darvo, Novini));
    }
}
