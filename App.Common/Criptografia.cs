using System.Security.Cryptography;
using System.Text;

namespace App.Common;

public static class Criptografia
{
    private const string PrefixoPbkdf2 = "pbkdf2-sha256";
    private const int TamanhoSalt = 16;
    private const int TamanhoHash = 32;
    private const int IteracoesPadrao = 100_000;

    public static string GeraHash(string valor)
    {
        var salt = RandomNumberGenerator.GetBytes(TamanhoSalt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(valor),
            salt,
            IteracoesPadrao,
            HashAlgorithmName.SHA256,
            TamanhoHash);

        return $"{PrefixoPbkdf2}${IteracoesPadrao}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool VerificarHash(string valorPlano, string hashArmazenado, out bool precisaAtualizar)
    {
        precisaAtualizar = false;

        if (string.IsNullOrEmpty(valorPlano) || string.IsNullOrEmpty(hashArmazenado))
        {
            return false;
        }

        if (hashArmazenado.StartsWith(PrefixoPbkdf2 + "$", StringComparison.Ordinal))
        {
            var partes = hashArmazenado.Split('$');
            if (partes.Length != 4
                || !int.TryParse(partes[1], out var iteracoes)
                || iteracoes <= 0)
            {
                return false;
            }

            try
            {
                var salt = Convert.FromBase64String(partes[2]);
                var hashEsperado = Convert.FromBase64String(partes[3]);
                var hashCalculado = Rfc2898DeriveBytes.Pbkdf2(
                    Encoding.UTF8.GetBytes(valorPlano),
                    salt,
                    iteracoes,
                    HashAlgorithmName.SHA256,
                    hashEsperado.Length);

                var valido = CryptographicOperations.FixedTimeEquals(hashCalculado, hashEsperado);
                if (valido && iteracoes < IteracoesPadrao)
                {
                    precisaAtualizar = true;
                }

                return valido;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // Compatibilidade com hashes legados SHA-512 sem salt: valida em tempo constante e solicita migração automática
        var hashLegado = GeraHashLegadoSha512(valorPlano);
        var bytesCalculados = Encoding.UTF8.GetBytes(hashLegado);
        var bytesArmazenados = Encoding.UTF8.GetBytes(hashArmazenado.ToLowerInvariant());

        if (bytesCalculados.Length != bytesArmazenados.Length)
        {
            return false;
        }

        var legadoValido = CryptographicOperations.FixedTimeEquals(bytesCalculados, bytesArmazenados);
        if (legadoValido)
        {
            precisaAtualizar = true;
        }

        return legadoValido;
    }

    private static string GeraHashLegadoSha512(string valor)
    {
        var arrayHash = SHA512.HashData(Encoding.UTF8.GetBytes(valor));
        return Convert.ToHexString(arrayHash).ToLowerInvariant();
    }
}
