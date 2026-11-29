using System.Text;
using App.Common;
using App.Tests.Helpers;
using Xunit;

namespace App.Tests.Common;

public class ImagemHelperTests
{
    [Fact]
    public void ValidarAssinaturaImagem_DeveAceitarJpegPngEWebp()
    {
        Assert.True(ImagemHelper.ValidarAssinaturaImagem(MockHelper.CriarBytesJpegValidos()));
        Assert.True(ImagemHelper.ValidarAssinaturaImagem(MockHelper.CriarBytesPngValidos()));
        Assert.True(ImagemHelper.ValidarAssinaturaImagem(MockHelper.CriarBytesWebpValidos()));
    }

    [Fact]
    public void ValidarAssinaturaImagem_DeveRejeitarSvgOuHtmlDisfarcadoDeImagem()
    {
        var payloadXss = Encoding.UTF8.GetBytes("<svg onload=\"alert(1)\"></svg>");
        var payloadHtml = Encoding.UTF8.GetBytes("<html><script>alert('xss')</script></html>");

        Assert.False(ImagemHelper.ValidarAssinaturaImagem(payloadXss));
        Assert.False(ImagemHelper.ValidarAssinaturaImagem(payloadHtml));
    }

    [Fact]
    public void ValidarAssinaturaImagem_DeveRejeitarNuloVazioOuAcimaDoLimite()
    {
        Assert.False(ImagemHelper.ValidarAssinaturaImagem(null));
        Assert.False(ImagemHelper.ValidarAssinaturaImagem([]));
        Assert.False(ImagemHelper.ValidarAssinaturaImagem([0xFF, 0xD8, 0xFF]));

        var acimaDoLimite = new byte[ImagemHelper.TamanhoMaximoBytes + 1];
        acimaDoLimite[0] = 0xFF;
        acimaDoLimite[1] = 0xD8;
        acimaDoLimite[2] = 0xFF;
        Assert.False(ImagemHelper.ValidarAssinaturaImagem(acimaDoLimite));
    }
}
