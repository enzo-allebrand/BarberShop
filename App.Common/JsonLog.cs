using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace App.Common;

// Serialização para os logs (LogErro.Parametros, LogOperacoes.Antes/Depois). Nunca serialize entidade
// direto com JsonSerializer para log:
//  - campo com nome sigiloso (senha, token, secret...) vira "***";
//  - propriedade com [NaoLogar] é omitida;
//  - texto longo (ex.: foto em base64) vira "[N caracteres]";
//  - referência circular de navegação do EF é ignorada.
public static class JsonLog
{
    public const string Mascara = "***";
    public const int TamanhoMaximoTexto = 500;

    private static readonly string[] NomesSigilosos = ["senha", "password", "token", "secret", "authorization"];

    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        MaxDepth = 16,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { OmitirNaoLogar }
        }
    };

    public static string? Serializar(object? valor)
    {
        if (valor is null)
        {
            return null;
        }

        try
        {
            var no = JsonSerializer.SerializeToNode(valor, valor.GetType(), Opcoes);

            // Valor no topo não tem pai: ReplaceWith não funcionaria, então trunca aqui.
            if (no is JsonValue topo && topo.TryGetValue<string>(out var textoTopo) && textoTopo.Length > TamanhoMaximoTexto)
            {
                return JsonValue.Create($"[{textoTopo.Length} caracteres]").ToJsonString();
            }

            Sanitizar(no, nomePropriedade: null);
            return no?.ToJsonString() ?? "null";
        }
        catch (Exception ex)
        {
            // O log nunca pode derrubar a operação: devolve só o tipo.
            return $"{{\"naoSerializado\":\"{valor.GetType().Name}\",\"motivo\":\"{ex.GetType().Name}\"}}";
        }
    }

    public static bool EhNomeSigiloso(string? nome)
        => !string.IsNullOrEmpty(nome)
           && NomesSigilosos.Any(x => nome.Contains(x, StringComparison.OrdinalIgnoreCase));

    private static void OmitirNaoLogar(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        foreach (var propriedade in typeInfo.Properties)
        {
            if (propriedade.AttributeProvider is MemberInfo membro && membro.IsDefined(typeof(NaoLogarAttribute), inherit: true))
            {
                propriedade.ShouldSerialize = (_, _) => false;
            }
        }
    }

    private static void Sanitizar(JsonNode? no, string? nomePropriedade)
    {
        switch (no)
        {
            case JsonObject objeto:
                foreach (var (chave, filho) in objeto.ToList())
                {
                    if (EhNomeSigiloso(chave) && filho is not null)
                    {
                        objeto[chave] = Mascara;
                        continue;
                    }

                    Sanitizar(filho, chave);
                }
                break;

            case JsonArray lista:
                foreach (var item in lista.ToList())
                {
                    Sanitizar(item, nomePropriedade);
                }
                break;

            case JsonValue valor when valor.TryGetValue<string>(out var texto) && texto.Length > TamanhoMaximoTexto:
                valor.ReplaceWith(JsonValue.Create($"[{texto.Length} caracteres]"));
                break;
        }
    }
}
