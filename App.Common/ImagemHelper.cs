namespace App.Common;

public static class ImagemHelper
{
    public const int TamanhoMaximoBytes = 2 * 1024 * 1024; // 2 MB

    public static bool ValidarAssinaturaImagem(byte[]? conteudo)
    {
        if (conteudo is null || conteudo.Length < 12 || conteudo.Length > TamanhoMaximoBytes)
        {
            return false;
        }

        // JPEG: FF D8 FF
        if (conteudo[0] == 0xFF && conteudo[1] == 0xD8 && conteudo[2] == 0xFF)
        {
            return true;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (conteudo[0] == 0x89 && conteudo[1] == 0x50 && conteudo[2] == 0x4E && conteudo[3] == 0x47
            && conteudo[4] == 0x0D && conteudo[5] == 0x0A && conteudo[6] == 0x1A && conteudo[7] == 0x0A)
        {
            return true;
        }

        // WebP: RIFF....WEBP
        if (conteudo[0] == 0x52 && conteudo[1] == 0x49 && conteudo[2] == 0x46 && conteudo[3] == 0x46
            && conteudo[8] == 0x57 && conteudo[9] == 0x45 && conteudo[10] == 0x42 && conteudo[11] == 0x50)
        {
            return true;
        }

        return false;
    }
}
