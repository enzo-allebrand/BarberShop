using System.Text.Json.Serialization;
using App.Domain.Exceptions;

namespace App.Domain.DTO;

// Envelope único das respostas da API: { status, data, message, token, codigoErro }.
//  - "success": operação concluída (data/message opcionais; token só no login).
//  - "aviso": RegraNegocioException/validação (o front mostra alerta de atenção).
//  - "error": erro real ou falha de autenticação (codigoErro quando registrado no LogErro).
//  - "acesso_negado": usuário sem permissão para a funcionalidade.
public class RetornoApi
{
    public const string StatusSucesso = "success";
    public const string StatusAviso = "aviso";
    public const string StatusErro = "error";
    public const string StatusAcessoNegado = "acesso_negado";

    [JsonPropertyName("status")]
    public string Status { get; set; } = StatusSucesso;

    [JsonPropertyName("data")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Data { get; set; }

    [JsonPropertyName("message")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; set; }

    [JsonPropertyName("token")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Token { get; set; }

    // Código do registro em LogErro: o usuário informa ao suporte. Só vem em erro real;
    // o requester.js acrescenta "(Código: ...)" à mensagem.
    [JsonPropertyName("codigoErro")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CodigoErro { get; set; }

    public static RetornoApi Sucesso(object? data = null, string? message = null, string? token = null)
        => new() { Status = StatusSucesso, Data = data, Message = message, Token = token };

    public static RetornoApi Aviso(string message)
        => new() { Status = StatusAviso, Message = message };

    public static RetornoApi Erro(string message)
        => new() { Status = StatusErro, Message = message };

    public static RetornoApi AcessoNegado(string message)
        => new() { Status = StatusAcessoNegado, Message = message };

    // Exceções de domínio com mensagem para o usuário. Erro real passa pelo ErroApi (log + código).
    public static RetornoApi Erro(Exception ex)
        => ex switch
        {
            RegraNegocioException => Aviso(ex.Message),
            AcessoNegadoException => AcessoNegado(ex.Message),
            _ => Erro(ex.Message)
        };
}
