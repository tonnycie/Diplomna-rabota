using System.IO.Compression;
using System.Text;

using Pero.Domain.Media;

namespace Pero.UnitTests.Media;

public class DocumentSignaturesTests
{
    [Fact]
    public void Razpoznava_pdf()
    {
        Assert.Equal(
            "application/pdf",
            DocumentSignatures.DetectContentType("%PDF-1.7\n%\u00e2"u8));
    }

    [Fact]
    public void Pdf_ponavatre_vav_fayla_ne_minava()
    {
        // Част от четците приемат подписа до 1024-ия байт. Тук не: файл, който
        // започва с нещо друго, е нещо друго, дори да носи PDF в себе си.
        Assert.Null(DocumentSignatures.DetectContentType(" %PDF-1.7"u8));
        Assert.Null(DocumentSignatures.DetectContentType("<html><!-- %PDF-1.7 -->"u8));
    }

    [Theory]
    [InlineData("")]
    [InlineData("%")]
    [InlineData("%PDF")]
    [InlineData("%pdf-1.7")]
    [InlineData("<svg xmlns=\"http")]
    public void Kratko_ili_chuzhdo_nachalo_ne_minava(string nachalo)
    {
        Assert.Null(DocumentSignatures.DetectContentType(
            System.Text.Encoding.ASCII.GetBytes(nachalo)));
    }

    [Fact]
    public void Nachaloto_na_zip_ili_ole_ne_stiga()
    {
        // ZIP подписът сам по себе си не е документ (Р226): дали вътре има
        // Word, казва само целият файл. Старите OLE формати (`.doc`, `.xls`)
        // не се приемат изобщо.
        Assert.Null(DocumentSignatures.DetectContentType([0x50, 0x4B, 0x03, 0x04, 0x14, 0x00]));
        Assert.Null(DocumentSignatures.DetectContentType([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1]));
    }

    [Fact]
    public void Dokumentat_ima_razshirenie_i_ne_e_snimka()
    {
        Assert.Equal(".pdf", DocumentSignatures.ExtensionFor("application/pdf"));
        Assert.Equal(".docx", DocumentSignatures.ExtensionFor(DocumentSignatures.Docx));
        Assert.Null(DocumentSignatures.ExtensionFor("image/png"));

        // Документът не минава през обработката на снимки.
        Assert.False(ImageSignatures.IsSupported("application/pdf"));
        Assert.False(ImageSignatures.IsSupported(DocumentSignatures.Docx));
    }

    // --- DOCX по целия файл (Р226) ----------------------------------------

    /// <summary>Истински минимален DOCX: ZIP с `word/document.xml` вътре.</summary>
    private static byte[] MinimalenDocx()
    {
        using var pamet = new MemoryStream();

        using (var arhiv = new ZipArchive(pamet, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var zapis = new StreamWriter(
                arhiv.CreateEntry("word/document.xml").Open(), Encoding.UTF8);

            zapis.Write("<?xml version=\"1.0\"?><w:document/>");
        }

        return pamet.ToArray();
    }

    private static byte[] ZipS(string imeNaZapisa)
    {
        using var pamet = new MemoryStream();

        using (var arhiv = new ZipArchive(pamet, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var zapis = new StreamWriter(
                arhiv.CreateEntry(imeNaZapisa).Open(), Encoding.UTF8);

            zapis.Write("съдържание");
        }

        return pamet.ToArray();
    }

    [Fact]
    public void Razpoznava_docx_po_arhiva()
    {
        Assert.Equal(DocumentSignatures.Docx, DocumentSignatures.DetectContentType(MinimalenDocx()));
    }

    [Fact]
    public void Zip_bez_word_document_ne_e_dokument()
    {
        Assert.Null(DocumentSignatures.DetectContentType(ZipS("tekst.txt")));

        // И близкото не стига: търси се точно `word/document.xml`.
        Assert.Null(DocumentSignatures.DetectContentType(ZipS("word/other.xml")));
    }

    [Fact]
    public void Otryazan_zip_ne_e_dokument()
    {
        var tsyal = MinimalenDocx();

        // Централната директория е в края; без нея архивът не се чете.
        Assert.Null(DocumentSignatures.DetectContentType(tsyal[..(tsyal.Length / 2)]));
    }

    [Fact]
    public void Preimenuvan_exe_ne_e_dokument()
    {
        // „MZ…“ — начало на изпълним файл, все едно как се казва файлът.
        var exe = new byte[64];

        exe[0] = 0x4D;
        exe[1] = 0x5A;

        Assert.Null(DocumentSignatures.DetectContentType(exe));
    }

    [Fact]
    public void Pdf_minava_i_prez_tseliya_fayl()
    {
        // Качването вика варианта с целия файл: PDF трябва да минава и оттам.
        Assert.Equal(
            "application/pdf",
            DocumentSignatures.DetectContentType(Encoding.ASCII.GetBytes("%PDF-1.7\n%%EOF")));
    }
}
