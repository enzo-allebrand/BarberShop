using App.Domain.Enums;

namespace App.Domain.DTO;

public class RetornoApi
{
    public TipoRetornoApi Tipo { get; set; }
    public string Mensagem { get; set; } = string.Empty;

    public static RetornoApi Sucesso(string mensagem = "")
        => new() { Tipo = TipoRetornoApi.Sucesso, Mensagem = mensagem };

    public static RetornoApi Aviso(string mensagem)
        => new() { Tipo = TipoRetornoApi.Aviso, Mensagem = mensagem };

    public static RetornoApi Erro(string mensagem)
        => new() { Tipo = TipoRetornoApi.Erro, Mensagem = mensagem };
}

public class RetornoApi<T> : RetornoApi
{
    public T? Dados { get; set; }

    public static RetornoApi<T> Sucesso(T dados, string mensagem = "")
        => new() { Tipo = TipoRetornoApi.Sucesso, Mensagem = mensagem, Dados = dados };

    public new static RetornoApi<T> Aviso(string mensagem)
        => new() { Tipo = TipoRetornoApi.Aviso, Mensagem = mensagem };

    public new static RetornoApi<T> Erro(string mensagem)
        => new() { Tipo = TipoRetornoApi.Erro, Mensagem = mensagem };
}
