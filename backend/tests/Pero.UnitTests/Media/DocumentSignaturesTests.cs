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
    public void Office_i_zip_ne_minavat()
    {
        // `.docx` и `.xlsx` са ZIP архиви, старите `.doc` и `.xls` са OLE.
        Assert.Null(DocumentSignatures.DetectContentType([0x50, 0x4B, 0x03, 0x04, 0x14, 0x00]));
        Assert.Null(DocumentSignatures.DetectContentType([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1]));
    }

    [Fact]
    public void Dokumentat_ima_razshirenie_i_ne_e_snimka()
    {
        Assert.Equal(".pdf", DocumentSignatures.ExtensionFor("application/pdf"));
        Assert.Null(DocumentSignatures.ExtensionFor("image/png"));

        // Документът не минава през обработката на снимки.
        Assert.False(ImageSignatures.IsSupported("application/pdf"));
    }
}
