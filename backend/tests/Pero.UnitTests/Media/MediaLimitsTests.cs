using Pero.Domain.Media;

namespace Pero.UnitTests.Media;

public class MediaLimitsTests
{
    [Fact]
    public void Tavanat_na_piksilite_e_po_strog_ot_kvadrata_na_stranata()
    {
        // Двата тавана трябва да се допълват, не да се дублират: ако таванът
        // на пикселите е по-голям от MaxDimension на квадрат, той никога не
        // се задейства и decompression bomb минава само по страна.
        var pokritoOtStranata = (long)MediaLimits.MaxDimension * MediaLimits.MaxDimension;

        Assert.True(
            MediaLimits.MaxPixels < pokritoOtStranata,
            "Таванът на пикселите е недостижим: проверката по страна го изпреварва винаги.");
    }

    [Fact]
    public void Nay_malkoto_e_pod_nay_golyamoto()
    {
        Assert.True(MediaLimits.MinDimension < MediaLimits.MaxDimension);
    }

    [Fact]
    public void Tavanat_na_fayla_e_v_razumni_granici()
    {
        // Под един мегабайт отрязва обикновена снимка от телефон; над сто
        // значи, че една заявка може да изяде паметта на процеса.
        Assert.InRange(MediaLimits.MaxFileBytes, 1L * 1024 * 1024, 100L * 1024 * 1024);
    }
}
